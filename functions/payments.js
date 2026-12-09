// ==========================================
// תשלומים - מעקב אחרי מי שילם ועל מה הוצאה קבלה (מורה בלבד)
// ==========================================
// כל שיעור שהתקיים (רגיל או מופע של שיעור קבוע) הוא שורת תשלום.
// מצב התשלום נשמר ב-/Payments/{date}_{kind}_{id}: { Paid, PaidDate, Receipt, Price? }.
// האפליקציה של המורה כותבת לשם ישירות (חוקי המסד: מורה בלבד); הפונקציה כאן רק מרכיבה את הרשימה.
//
// מחירים ב-/Settings/Payments: { price60, price90, price120, startDate, StudentPrices: { uid: מחיר לשעה } }.
// startDate - מאיזה תאריך מתחילים לעקוב (כדי ששיעורים מלפני שהמעקב התחיל לא ייחשבו כחוב).

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const scheduling = require("./scheduling");

const { HttpsError } = functions.https;

const MAX_RANGE_DAYS = 800; // בערך שנתיים - מספיק גם לחישוב חובות מתחילת המעקב

const lower = s => String(s || "").toLowerCase();

/** המפתח של שורת התשלום של שיעור בתאריך מסוים. */
function paymentKey(date, item) {
    return `${date}_${item.kind}_${item.id}`;
}

/** המחיר של שיעור: מחיר מיוחד לתלמיד (לשעה) אם הוגדר, אחרת המחיר הכללי לפי משך השיעור. */
function defaultPrice(durationMinutes, settings, specialPerHour) {
    const price60 = Number(settings.price60) || 0;
    if (specialPerHour > 0) return Math.round(specialPerHour * durationMinutes / 60);
    if (durationMinutes === 90 && Number(settings.price90) > 0) return Number(settings.price90);
    if (durationMinutes === 120 && Number(settings.price120) > 0) return Number(settings.price120);
    return Math.round(price60 * durationMinutes / 60);
}

/**
 * כל השיעורים בטווח (בלי חסימות), כל אחד עם המחיר ומצב התשלום והקבלה.
 * students = מפה מאימייל (באותיות קטנות) ל-{ uid, ...פרופיל }.
 */
function buildPaymentRows(from, to, scheduleData, payments, settings, students) {
    const special = (settings && settings.StudentPrices) || {};
    const rows = [];
    for (let date = from; date <= to; date = scheduling.addDays(date, 1)) {
        for (const item of scheduling.buildDay(date, scheduleData)) {
            if (item.kind !== "lesson" && item.kind !== "recurring") continue;

            const key = paymentKey(date, item);
            const saved = payments[key] || {};
            const student = students[lower(item.email)] || null;
            const kid = item.kidId && student && student.Kids ? student.Kids[item.kidId] : null;
            const name = (kid && kid.FullName) || (!item.kidId && student && student.FullName) || item.name || item.email || "";
            const savedPrice = Number(saved.Price);
            const hasCustomPrice = saved.Price !== undefined && saved.Price !== null && Number.isFinite(savedPrice);

            rows.push({
                Key: key,
                Date: date,
                Start: item.start,
                DurationMinutes: item.durationMinutes,
                Kind: item.kind,
                Subject: item.subject || "",
                StudentEmail: item.email || "",
                StudentName: name,
                ParentName: item.kidId && student ? (student.FullName || "") : null,
                StudentUid: student ? student.uid : null,
                Price: hasCustomPrice
                    ? savedPrice
                    : defaultPrice(item.durationMinutes, settings || {}, Number(student && special[student.uid]) || 0),
                CustomPrice: hasCustomPrice,
                Paid: saved.Paid === true,
                PaidDate: saved.PaidDate || null,
                Receipt: saved.Receipt === true
            });
        }
    }
    return rows;
}

async function loadStudentsWithUid() {
    const snap = await admin.database().ref("Students").once("value");
    const byEmail = {};
    Object.entries(snap.val() || {}).forEach(([uid, s]) => {
        if (s && s.Email) byEmail[lower(s.Email)] = { uid, ...s };
    });
    return byEmail;
}

// ==========================================
// adminPayments - רשימת השיעורים ומצב התשלום בטווח תאריכים
// ==========================================
// קלט: { from: "YYYY-MM-DD", to: "YYYY-MM-DD" } (to לא יותר מהיום - שיעור עתידי עוד לא צריך תשלום)
// פלט: { today, settings: { price60, price90, price120, startDate }, rows: [...], archive: [חודשים מהארכיון בטווח] }
exports.adminPayments = regional.https.onCall(async (data, context) => {
    requireTeacher(context);

    const today = scheduling.israelNow().date;
    const from = data && data.from;
    let to = data && data.to;
    if (!scheduling.DATE_RE.test(from || "") || !scheduling.DATE_RE.test(to || "")) {
        throw new HttpsError("invalid-argument", "טווח תאריכים לא תקין.");
    }
    if (to > today) to = today;

    const db = admin.database();
    const settings = (await db.ref("Settings/Payments").once("value")).val() || {};
    const publicSettings = {
        price60: Number(settings.price60) || 0,
        price90: Number(settings.price90) || 0,
        price120: Number(settings.price120) || 0,
        startDate: settings.startDate || null
    };

    const archive = await loadArchive(from.slice(0, 7), (data.to || to).slice(0, 7));
    if (from > to) return { today, settings: publicSettings, rows: [], archive };
    if (scheduling.daysBetween(from, to) > MAX_RANGE_DAYS) {
        throw new HttpsError("invalid-argument", "טווח תאריכים ארוך מדי.");
    }

    const [scheduleData, paymentsSnap, students] = await Promise.all([
        scheduling.loadScheduleData(from, to),
        db.ref("Payments").orderByKey().startAt(from).endAt(`${to}`).once("value"),
        loadStudentsWithUid()
    ]);

    const rows = buildPaymentRows(from, to, scheduleData, paymentsSnap.val() || {}, settings, students);
    return { today, settings: publicSettings, rows, archive };
});


// ==========================================
// ארכיון הכנסות - מה שנשאר משיעורים שנמחקו בניקוי (אחרי 3 חודשים)
// ==========================================
// /Earnings/{YYYY-MM}: { Received, Lessons, Minutes, ByStudent: { key: { Name, Received, Lessons, Minutes } } }
// החודש הוא חודש השיעור (כמו בדף התשלומים). שיעור נכנס לארכיון רק כשהוא נמחק, אז אין ספירה כפולה
// עם השורות שעוד קיימות.

const safeKey = s => String(s || "?").toLowerCase().replace(/[.#$\[\]\/]/g, "_");

/** מקבץ שורות תשלום (של שיעורים שנמחקים) לפי חודש ותלמיד. */
function buildEarningsArchive(rows) {
    const months = {};
    for (const r of rows) {
        const month = r.Date.slice(0, 7);
        const m = months[month] || (months[month] = { Received: 0, Lessons: 0, Minutes: 0, ByStudent: {} });
        const received = r.Paid ? Number(r.Price) || 0 : 0;
        const kidPart = r.ParentName !== null && r.ParentName !== undefined ? `|${r.StudentName}` : "";
        const key = safeKey(`${r.StudentEmail}${kidPart}`);
        const st = m.ByStudent[key] || (m.ByStudent[key] = { Name: r.StudentName, Received: 0, Lessons: 0, Minutes: 0 });
        m.Received += received; m.Lessons += 1; m.Minutes += Number(r.DurationMinutes) || 0;
        st.Received += received; st.Lessons += 1; st.Minutes += Number(r.DurationMinutes) || 0;
    }
    return months;
}

/** העדכון (נתיבים מרובים) שמוסיף את הארכיון למה שכבר שמור, בלי לדרוס. */
function earningsUpdatePaths(months) {
    const inc = n => admin.database.ServerValue.increment(n);
    const update = {};
    for (const [month, m] of Object.entries(months)) {
        update[`Earnings/${month}/Received`] = inc(m.Received);
        update[`Earnings/${month}/Lessons`] = inc(m.Lessons);
        update[`Earnings/${month}/Minutes`] = inc(m.Minutes);
        for (const [key, st] of Object.entries(m.ByStudent)) {
            update[`Earnings/${month}/ByStudent/${key}/Name`] = st.Name;
            update[`Earnings/${month}/ByStudent/${key}/Received`] = inc(st.Received);
            update[`Earnings/${month}/ByStudent/${key}/Lessons`] = inc(st.Lessons);
            update[`Earnings/${month}/ByStudent/${key}/Minutes`] = inc(st.Minutes);
        }
    }
    return update;
}

/** חודש מהארכיון בצורה שהאפליקציה מקבלת. */
function toArchiveMonth(month, m) {
    m = m || {};
    return {
        Month: month,
        Received: Number(m.Received) || 0,
        Lessons: Number(m.Lessons) || 0,
        Minutes: Number(m.Minutes) || 0,
        Students: Object.values(m.ByStudent || {})
            .map(s => ({ Name: s.Name || "", Received: Number(s.Received) || 0, Lessons: Number(s.Lessons) || 0 }))
            .sort((a, b) => b.Received - a.Received || b.Lessons - a.Lessons)
    };
}

async function loadArchive(fromMonth, toMonth) {
    const snap = await admin.database().ref("Earnings").orderByKey().startAt(fromMonth).endAt(toMonth).once("value");
    return Object.entries(snap.val() || {}).map(([month, m]) => toArchiveMonth(month, m));
}

/**
 * סיכום שנה: לכל חודש כמה התקבל, כמה לא שולם, כמה שיעורים - מהארכיון ומהשורות שעוד קיימות.
 */
function buildYearSummary(year, rows, archive) {
    const months = Array.from({ length: 12 }, (_, i) => ({
        Month: i + 1, Received: 0, Unpaid: 0, Lessons: 0, Minutes: 0, Archived: false
    }));
    const students = {};
    const addStudent = (name, received, lessons) => {
        const s = students[name] || (students[name] = { Name: name, Received: 0, Lessons: 0 });
        s.Received += received; s.Lessons += lessons;
    };
    for (const a of archive) {
        if (a.Month.slice(0, 4) !== String(year)) continue;
        const m = months[Number(a.Month.slice(5, 7)) - 1];
        m.Received += a.Received; m.Lessons += a.Lessons; m.Minutes += a.Minutes; m.Archived = true;
        a.Students.forEach(s => addStudent(s.Name, s.Received, s.Lessons));
    }
    for (const r of rows) {
        const m = months[Number(r.Date.slice(5, 7)) - 1];
        const price = Number(r.Price) || 0;
        m.Lessons += 1; m.Minutes += Number(r.DurationMinutes) || 0;
        if (r.Paid) m.Received += price; else m.Unpaid += price;
        addStudent(r.StudentName, r.Paid ? price : 0, 1);
    }
    const sum = k => months.reduce((t, m) => t + m[k], 0);
    const active = months.filter(m => m.Lessons > 0).length;
    return {
        Year: year,
        Received: sum("Received"),
        Unpaid: sum("Unpaid"),
        Lessons: sum("Lessons"),
        Minutes: sum("Minutes"),
        MonthlyAverage: active ? Math.round(sum("Received") / active) : 0,
        Months: months,
        Students: Object.values(students).filter(s => s.Received > 0 || s.Lessons > 0)
            .sort((a, b) => b.Received - a.Received || b.Lessons - a.Lessons)
    };
}

function requireTeacher(context) {
    const { email } = scheduling.requireAuth(context);
    if (!scheduling.isAdminEmail(email)) {
        throw new HttpsError("permission-denied", "רק המורה יכול לראות תשלומים.");
    }
}

// ==========================================
// adminEarnings - סיכום הכנסות לשנה
// ==========================================
// קלט: { year }. פלט: buildYearSummary + today.
exports.adminEarnings = regional.https.onCall(async (data, context) => {
    requireTeacher(context);
    const today = scheduling.israelNow().date;
    const year = Number(data && data.year);
    if (!Number.isInteger(year) || year < 2020 || year > Number(today.slice(0, 4))) {
        throw new HttpsError("invalid-argument", "שנה לא תקינה.");
    }
    const from = `${year}-01-01`;
    const to = `${year}-12-31` < today ? `${year}-12-31` : today;

    const db = admin.database();
    const [settingsSnap, scheduleData, paymentsSnap, students, archive] = await Promise.all([
        db.ref("Settings/Payments").once("value"),
        scheduling.loadScheduleData(from, to),
        db.ref("Payments").orderByKey().startAt(from).endAt(`${to}~`).once("value"),
        loadStudentsWithUid(),
        loadArchive(`${year}-01`, `${year}-12`)
    ]);
    const rows = buildPaymentRows(from, to, scheduleData, paymentsSnap.val() || {}, settingsSnap.val() || {}, students);
    return { today, ...buildYearSummary(year, rows, archive) };
});

exports.buildPaymentRows = buildPaymentRows;
exports.buildEarningsArchive = buildEarningsArchive;
exports.earningsUpdatePaths = earningsUpdatePaths;
exports.loadStudentsWithUid = loadStudentsWithUid;
exports.loadArchive = loadArchive;
exports._internal = { paymentKey, defaultPrice, buildPaymentRows, buildEarningsArchive, buildYearSummary, toArchiveMonth };

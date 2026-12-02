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
// פלט: { today, settings: { price60, price90, price120, startDate }, rows: [...] }
exports.adminPayments = regional.https.onCall(async (data, context) => {
    const { email } = scheduling.requireAuth(context);
    if (!scheduling.isAdminEmail(email)) {
        throw new HttpsError("permission-denied", "רק המורה יכול לראות תשלומים.");
    }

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

    if (from > to) return { today, settings: publicSettings, rows: [] };
    if (scheduling.daysBetween(from, to) > MAX_RANGE_DAYS) {
        throw new HttpsError("invalid-argument", "טווח תאריכים ארוך מדי.");
    }

    const [scheduleData, paymentsSnap, students] = await Promise.all([
        scheduling.loadScheduleData(from, to),
        db.ref("Payments").orderByKey().startAt(from).endAt(`${to}`).once("value"),
        loadStudentsWithUid()
    ]);

    const rows = buildPaymentRows(from, to, scheduleData, paymentsSnap.val() || {}, settings, students);
    return { today, settings: publicSettings, rows };
});

exports._internal = { paymentKey, defaultPrice, buildPaymentRows };

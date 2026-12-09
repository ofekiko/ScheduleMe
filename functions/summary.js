// ==========================================
// סיכום חודשי למורה: שיעורים, שעות, הכנסה, מה לא שולם, ביטולים ותלמידים - בהשוואה לחודש הקודם.
// ==========================================
// adminMonthSummary({ month: "YYYY-MM" }) - לכרטיס "החודש" בבית ולמסך הסיכום (עד היום, בחודש הנוכחי).
// monthlyReport - ב-1 לכל חודש ב-08:00: סיכום החודש שהסתיים, בהתראה ובמייל למורה.
// ההכנסה = המחיר של כל השיעורים שהתקיימו בחודש (שולמו + לא שולמו). חודש ישן (אחרי הניקוי של 3 חודשים)
// נלקח מהארכיון - שם יש רק מה שהתקבל.
// ביטולים נרשמים ב-/CancelLog מאז שהתחלנו לרשום (cancelLesson). "מאוחר" = פחות מ-6 שעות לפני השיעור.

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const scheduling = require("./scheduling");
const payments = require("./payments");
const notify = require("./notify");

const { HttpsError } = functions.https;
const MONTH_RE = /^\d{4}-(0[1-9]|1[0-2])$/;
const HEB_MONTHS = ["ינואר", "פברואר", "מרץ", "אפריל", "מאי", "יוני", "יולי", "אוגוסט", "ספטמבר", "אוקטובר", "נובמבר", "דצמבר"];

const monthName = m => `${HEB_MONTHS[Number(m.slice(5, 7)) - 1]} ${m.slice(0, 4)}`;
const prevMonth = m => { const y = Number(m.slice(0, 4)), mo = Number(m.slice(5, 7)); return mo === 1 ? `${y - 1}-12` : `${y}-${String(mo - 1).padStart(2, "0")}`; };
const monthEnd = m => { const y = Number(m.slice(0, 4)), mo = Number(m.slice(5, 7)); return `${m}-${String(new Date(Date.UTC(y, mo, 0)).getUTCDate()).padStart(2, "0")}`; };

/** דמי ביטול לפי התקנון: פחות משעתיים - 100 ₪, פחות מ-6 שעות - 50 ₪. */
function lateFee(minutesBefore) {
    if (minutesBefore < 120) return 100;
    if (minutesBefore < 360) return 50;
    return 0;
}

/**
 * הסיכום של חודש אחד מתוך: שורות התשלום (buildPaymentRows), הארכיון של החודש (או null), הביטולים והרשמות חדשות.
 * פונקציה טהורה (בלי מסד) - נבדקת בטסטים.
 */
// trackFrom: מאיזה תאריך עוקבים אחרי תשלומים (startDate בהגדרות) - לפניו שיעור שלא סומן כשולם לא נחשב חוב,
// כמו בכרטיס "לגבייה".
function summarizeMonth(month, rows, archive, cancels, signups, trackFrom = null) {
    const byStudent = {}, bySubject = {};
    let lessons = 0, minutes = 0, received = 0, unpaid = 0, untracked = 0;
    const unpaidStudents = new Set();
    const add = (name, n, amount) => {
        const s = byStudent[name] || (byStudent[name] = { Name: name, Lessons: 0, Amount: 0 });
        s.Lessons += n; s.Amount += amount;
    };
    for (const r of rows) {
        const price = Number(r.Price) || 0;
        lessons++; minutes += Number(r.DurationMinutes) || 0;
        if (r.Paid) received += price;
        else if (!trackFrom || !r.Date || r.Date >= trackFrom) { unpaid += price; if (price > 0) unpaidStudents.add(r.StudentName); }
        else untracked += price;
        add(r.StudentName, 1, price);
        const subject = r.Subject || "אחר";
        bySubject[subject] = (bySubject[subject] || 0) + 1;
    }
    if (archive) {
        lessons += archive.Lessons; minutes += archive.Minutes; received += archive.Received;
        archive.Students.forEach(s => add(s.Name, s.Lessons, s.Received));
    }
    const late = cancels.filter(c => Number(c.MinutesBefore) < 360);
    return {
        Month: month,
        Title: monthName(month),
        Lessons: lessons,
        Minutes: minutes,
        Income: received + unpaid + untracked,
        Received: received,
        Unpaid: unpaid,
        UnpaidStudents: [...unpaidStudents].sort(),
        ActiveStudents: Object.keys(byStudent).filter(n => n).length,
        NewStudents: signups,
        Cancellations: cancels.length,
        LateCancellations: late.length,
        LateFees: late.reduce((t, c) => t + lateFee(Number(c.MinutesBefore)), 0),
        TeacherCancellations: cancels.filter(c => c.ByTeacher).length,
        ByStudent: Object.values(byStudent).sort((a, b) => b.Amount - a.Amount || b.Lessons - a.Lessons),
        BySubject: Object.entries(bySubject).map(([Subject, Lessons]) => ({ Subject, Lessons })).sort((a, b) => b.Lessons - a.Lessons),
        Partial: !!archive // חלק מהשיעורים מהארכיון (בלי פירוט לפי מקצוע)
    };
}

/** טוען וסוכם חודש (עד היום, אם זה החודש הנוכחי; עם cutoffDay - רק עד היום הזה בחודש, להשוואה הוגנת). */
async function loadMonth(month, today, shared, cutoffDay = 31) {
    const from = `${month}-01`;
    const fullEnd = monthEnd(month);
    const cut = `${month}-${String(cutoffDay).padStart(2, "0")}`;
    const end = cut < fullEnd ? cut : fullEnd;
    const to = end < today ? end : today;
    const db = admin.database();
    const [scheduleData, paySnap, cancelSnap, archiveList] = await Promise.all([
        from <= to ? scheduling.loadScheduleData(from, to) : Promise.resolve(null),
        db.ref("Payments").orderByKey().startAt(from).endAt(`${to}~`).once("value"),
        db.ref("CancelLog").orderByChild("Date").startAt(from).endAt(end).once("value"),
        payments.loadArchive(month, month)
    ]);
    const rows = scheduleData ? payments.buildPaymentRows(from, to, scheduleData, paySnap.val() || {}, shared.settings, shared.students) : [];
    const cancels = Object.values(cancelSnap.val() || {});
    const startMs = Date.parse(`${from}T00:00:00+02:00`), endMs = Date.parse(`${end}T23:59:59+02:00`);
    const signups = Object.values(shared.signups).filter(t => Number(t) >= startMs && Number(t) <= endMs).length;
    return summarizeMonth(month, rows, archiveList[0] || null, cancels, signups, shared.settings.startDate || null);
}

async function buildSummary(month) {
    await scheduling.loadRules();
    const today = scheduling.israelNow().date;
    const db = admin.database();
    const [settingsSnap, students, signupsSnap] = await Promise.all([
        db.ref("Settings/Payments").once("value"),
        payments.loadStudentsWithUid(),
        db.ref("Signups").once("value")
    ]);
    const shared = { settings: settingsSnap.val() || {}, students, signups: signupsSnap.val() || {} };
    // החודש הנוכחי עוד לא נגמר: משווים לאותה תקופה בחודש הקודם (1 עד אותו יום)
    const ongoing = month === today.slice(0, 7);
    const cutoff = ongoing ? Number(today.slice(8, 10)) : 31;
    const [current, previous] = await Promise.all([loadMonth(month, today, shared), loadMonth(prevMonth(month), today, shared, cutoff)]);
    return { today, ongoing, current, previous };
}

exports.adminMonthSummary = regional.https.onCall(async (data, context) => {
    const { email } = scheduling.requireAuth(context);
    if (!scheduling.isAdminEmail(email)) throw new HttpsError("permission-denied", "רק המורה יכול לראות את הסיכום.");
    const today = scheduling.israelNow().date;
    const month = (data && data.month) || today.slice(0, 7);
    if (!MONTH_RE.test(month) || month > today.slice(0, 7)) throw new HttpsError("invalid-argument", "חודש לא תקין.");
    return buildSummary(month);
});

/** שורות הסיכום להתראה ולמייל. */
function reportText(s) {
    const hours = Math.round(s.Minutes / 6) / 10;
    const money = n => `${Math.round(n).toLocaleString("en-US")} ₪`;
    const short = `${s.Lessons} שיעורים · ${money(s.Income)}${s.Unpaid > 0 ? ` · ${money(s.Unpaid)} עוד לא שולם` : ""}`;
    const lines = [
        `שיעורים: ${s.Lessons} (${hours} שעות)`,
        `הכנסה: ${money(s.Income)}`,
        s.Unpaid > 0 ? `עוד לא שולם: ${money(s.Unpaid)} (${s.UnpaidStudents.join(", ")})` : "הכל שולם",
        `ביטולים: ${s.Cancellations}${s.LateCancellations ? `, מתוכם ${s.LateCancellations} מאוחרים` : ""}`,
        `תלמידים פעילים: ${s.ActiveStudents}${s.NewStudents ? ` (${s.NewStudents} חדשים)` : ""}`,
        "",
        "הפירוט המלא באפליקציה, במסך הסיכום."
    ];
    return { short, lines };
}

exports.monthlyReport = regional.pubsub.schedule("0 8 1 * *").timeZone("Asia/Jerusalem").onRun(async () => {
    const month = prevMonth(scheduling.israelNow().date.slice(0, 7));
    const { current } = await buildSummary(month);
    const { short, lines } = reportText(current);
    await notify.notifyTeacher({ title: `סיכום ${current.Title}`, body: short, emailBody: `סיכום ${current.Title}\n\n${lines.join("\n")}` });
});

exports._internal = { summarizeMonth, lateFee, prevMonth, monthEnd, reportText };

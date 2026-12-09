// ==========================================
// בקשה לשיעור קבוע: תלמיד מבקש להפוך שיעור שלו לשיעור קבוע כל שבוע, והמורה מאשר או דוחה.
// ==========================================
// /RecurringRequests/{lessonId} = { StudentEmail, StudentName, KidId?, DayOfWeek, StartTime, DurationMinutes,
//                                  Subject, FromDate, LessonDate, CreatedAt }
// אישור יוצר /RecurringLessons מהשבוע שאחרי השיעור (FromDate). שבועות שבהם השעה כבר תפוסה
// (שיעור רגיל או חסימה חד פעמית) מדולגים - נרשמים כביטול של אותו שבוע, כמו ביטול רגיל של שיעור קבוע.
// אם השעה תפוסה כל שבוע (שיעור קבוע אחר או חסימה קבועה) - אי אפשר לאשר.

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const scheduling = require("./scheduling");
const notify = require("./notify");

const { HttpsError } = functions.https;
const { addDays, dayOfWeek, toMinutes } = scheduling._internal;
const WEEKS_AHEAD = 26; // עד כמה שבועות קדימה בודקים התנגשויות
const ID_RE = /^[A-Za-z0-9_-]{1,64}$/;

/**
 * התנגשויות של שיעור קבוע חדש: { every: תיאור אם תפוס כל שבוע (או null), dates: [תאריכים לדלג] }.
 * req: { dayOfWeek, start, duration, fromDate }. data: loadScheduleData של כל הטווח.
 */
function recurringConflicts(req, data, rules = scheduling._internal.RULES) {
    const startMin = toMinutes(req.start);
    const endMin = startMin + req.duration + rules.breakMinutes;
    const dates = [];
    for (let w = 0; w < WEEKS_AHEAD; w++) {
        const date = addDays(req.fromDate, w * 7);
        if (rules.vacations && scheduling.vacationOn(date, rules.vacations)) continue; // חופשה - ממילא אין שיעורים
        const conflict = scheduling.findConflict(startMin, endMin, scheduling.buildDay(date, data));
        if (!conflict) continue;
        if (conflict.kind === "recurring" || conflict.kind === "recurringBlock") {
            return { every: conflict.kind === "recurring" ? "יש בשעה הזו שיעור קבוע אחר" : "השעה הזו חסומה כל שבוע", dates: [] };
        }
        dates.push(date);
    }
    return { every: null, dates };
}

function requestFromLesson(id, l, today) {
    return {
        StudentEmail: String(l.StudentEmail).toLowerCase(),
        StudentName: l.StudentName || "",
        ...(l.KidId ? { KidId: l.KidId } : {}),
        DayOfWeek: dayOfWeek(l.DateString),
        StartTime: l.StartTimeString,
        DurationMinutes: Number(l.DurationMinutes) || 60,
        Subject: l.Subject || "",
        LessonDate: l.DateString,
        FromDate: addDays(l.DateString > today ? l.DateString : today, 7),
        CreatedAt: Date.now()
    };
}

// requestRecurring - התלמיד מבקש (או מבטל בקשה) להפוך שיעור רגיל שלו לשיעור קבוע
// קלט: { lessonId, cancel? }
exports.requestRecurring = regional.https.onCall(async (data, context) => {
    const { email } = scheduling.requireAuth(context);
    const id = data && data.lessonId;
    if (typeof id !== "string" || !ID_RE.test(id)) throw new HttpsError("invalid-argument", "בקשה לא תקינה.");
    const db = admin.database();
    const reqRef = db.ref(`RecurringRequests/${id}`);

    if (data.cancel) {
        const existing = (await reqRef.once("value")).val();
        if (existing && scheduling.sameEmail(existing.StudentEmail, email)) await reqRef.remove();
        return { ok: true };
    }

    const l = (await db.ref(`Lessons/${id}`).once("value")).val();
    if (!l || !scheduling.sameEmail(l.StudentEmail, email)) throw new HttpsError("not-found", "השיעור לא נמצא. ייתכן שהוא בוטל.");
    if (l.Pending) throw new HttpsError("failed-precondition", "אפשר לבקש שיעור קבוע אחרי שהשיעור הזה יאושר.");
    const today = scheduling.israelNow().date;
    if (l.DateString < today) throw new HttpsError("failed-precondition", "השיעור הזה כבר עבר.");
    if ((await reqRef.once("value")).exists()) return { ok: true, already: true };

    const req = requestFromLesson(id, l, today);
    await reqRef.set(req);

    const day = notify.HEBREW_DAYS[req.DayOfWeek];
    await notify.notifyTeacher({
        title: "בקשה לשיעור קבוע",
        body: `${req.StudentName} מבקש/ת שיעור קבוע בכל יום ${day} בשעה ${req.StartTime}. אפשר לאשר במסך הבית.`
    });
    return { ok: true };
});

/** הבקשות עם ההתנגשויות של כל אחת (לכרטיס בבית של המורה). */
async function listRequests() {
    const db = admin.database();
    const all = (await db.ref("RecurringRequests").once("value")).val() || {};
    const entries = Object.entries(all);
    if (!entries.length) return [];
    await scheduling.loadRules();
    const from = entries.map(([, r]) => r.FromDate).sort()[0];
    const data = await scheduling.loadScheduleData(from, addDays(from, WEEKS_AHEAD * 7 + 7));
    const rules = scheduling._internal.RULES;
    return entries
        .sort((a, b) => (a[1].CreatedAt || 0) - (b[1].CreatedAt || 0))
        .map(([id, r]) => {
            const c = recurringConflicts({ dayOfWeek: r.DayOfWeek, start: r.StartTime, duration: Number(r.DurationMinutes) || 60, fromDate: r.FromDate }, data, rules);
            return {
                Id: id, StudentName: r.StudentName, DayOfWeek: r.DayOfWeek, StartTime: r.StartTime,
                DurationMinutes: Number(r.DurationMinutes) || 60, Subject: r.Subject || "", FromDate: r.FromDate,
                Blocked: c.every, SkipDates: c.dates
            };
        });
}

// adminRecurringRequests - כל הבקשות שמחכות (מורה בלבד)
exports.adminRecurringRequests = regional.https.onCall(async (data, context) => {
    const { email } = scheduling.requireAuth(context);
    if (!scheduling.isAdminEmail(email)) throw new HttpsError("permission-denied", "רק המורה יכול לראות בקשות.");
    return { requests: await listRequests() };
});

// adminRespondRecurring - אישור / דחייה של בקשה. קלט: { id, approve }
exports.adminRespondRecurring = regional.https.onCall(async (data, context) => {
    const { email } = scheduling.requireAuth(context);
    if (!scheduling.isAdminEmail(email)) throw new HttpsError("permission-denied", "רק המורה יכול לאשר בקשות.");
    const id = data && data.id;
    if (typeof id !== "string" || !ID_RE.test(id)) throw new HttpsError("invalid-argument", "בקשה לא תקינה.");
    const db = admin.database();
    const reqRef = db.ref(`RecurringRequests/${id}`);
    const r = (await reqRef.once("value")).val();
    if (!r) throw new HttpsError("not-found", "הבקשה כבר לא קיימת. ייתכן שהתלמיד ביטל אותה.");

    const day = notify.HEBREW_DAYS[r.DayOfWeek];
    const kidName = r.KidId ? r.StudentName : null;
    const what = `${notify.whose(kidName, true)} בכל יום ${day} בשעה ${r.StartTime}`;

    if (!data.approve) {
        await reqRef.remove();
        await notify.notifyStudent(r.StudentEmail, {
            pushTitle: "הבקשה לשיעור קבוע לא אושרה",
            pushBody: name => `היי ${name}, אופק לא יכול לקבוע את ${what}. השיעור שכבר קבעת נשאר כרגיל.`,
            emailSubject: "הבקשה לשיעור קבוע לא אושרה",
            emailBody: name => notify.studentEmail(name, [`אופק לא יכול לקבוע את ${what}.`, "השיעור שכבר קבעת נשאר כרגיל, ואפשר לקבוע שיעורים נוספים באפליקציה."])
        });
        return { ok: true };
    }

    await scheduling.loadRules();
    const rules = scheduling._internal.RULES;
    const duration = Number(r.DurationMinutes) || 60;
    const conflicts = await scheduling.withDayLock(r.FromDate, async () => {
        const data2 = await scheduling.loadScheduleData(r.FromDate, addDays(r.FromDate, WEEKS_AHEAD * 7 + 7));
        const c = recurringConflicts({ dayOfWeek: r.DayOfWeek, start: r.StartTime, duration, fromDate: r.FromDate }, data2, rules);
        if (c.every) throw new HttpsError("failed-precondition", `אי אפשר לאשר: ${c.every}.`);
        const update = {};
        const recKey = db.ref("RecurringLessons").push().key;
        update[`RecurringLessons/${recKey}`] = {
            DayOfWeek: r.DayOfWeek, StartTime: r.StartTime,
            StudentName: r.StudentName, StudentEmail: r.StudentEmail,
            ...(r.KidId ? { KidId: r.KidId } : {}),
            Subject: r.Subject, DurationMinutes: duration,
            ValidFromDateString: r.FromDate, StudentNotes: "",
            ...(c.dates.length ? { SkipDates: c.dates } : {})
        };
        // שבועות שהשעה כבר תפוסה בהם: השיעור הקבוע לא מתקיים בהם
        for (const date of c.dates) {
            update[`CancelledRecurringLessons/${db.ref("CancelledRecurringLessons").push().key}`] =
                { DateString: date, StartTime: r.StartTime, StudentEmail: r.StudentEmail, Skipped: true };
        }
        update[`RecurringRequests/${id}`] = null;
        await db.ref().update(update);
        return c.dates;
    });

    const skipped = conflicts.length ? ` (חוץ מ-${conflicts.map(d => notify.formatDateHe(d)).join(", ")}, שהשעה כבר תפוסה בהם)` : "";
    await notify.notifyStudent(r.StudentEmail, {
        pushTitle: "השיעור הקבוע אושר",
        pushBody: name => `היי ${name}, אופק אישר את ${what}, החל מ${notify.formatDateHe(r.FromDate)}.`,
        emailSubject: `השיעור הקבוע אושר: כל יום ${day} בשעה ${r.StartTime}`,
        emailBody: name => notify.studentEmail(name, [`אופק אישר את ${what} (${duration} דקות), החל מ${notify.formatDateHe(r.FromDate, true)}${skipped}.`, "נתראה!"])
    });
    return { ok: true, skipped: conflicts };
});

exports._internal = { recurringConflicts, requestFromLesson, WEEKS_AHEAD };

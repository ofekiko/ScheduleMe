// ==========================================
// חופשות של המורה - /Vacations/{id}: { From, To, Note }
// ==========================================
// בימי חופשה היומן סגור: תלמיד לא יכול לקבוע או להעביר שיעור לתאריך כזה (הבדיקה ב-validateBooking),
// ולא להירשם לרשימת ההמתנה. התלמידים רואים "אופק בחופשה" (getSchedule מחזיר את החופשות בטווח).
// כשמוסיפים חופשה ויש כבר שיעורים בתקופה - המורה בוחר: לבטל אותם (התלמידים מקבלים הודעה) או להשאיר.
// חופשה שנגמרה נמחקת בניקוי היומי (cleanupOldLessonFiles).

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const scheduling = require("./scheduling");
const notify = require("./notify");

const { HttpsError } = functions.https;

/** חופשה ארוכה מזה כנראה טעות בתאריך. */
const MAX_VACATION_DAYS = 120;

function requireTeacher(context) {
    const { email } = scheduling.requireAuth(context);
    if (!scheduling.isAdminEmail(email)) throw new HttpsError("permission-denied", "רק המורה יכול לנהל חופשות.");
}

/** בודק טווח של חופשה חדשה. זורק HttpsError עם הסבר. */
function validateVacation(from, to, note, today) {
    if (!scheduling.DATE_RE.test(from || "") || !scheduling.DATE_RE.test(to || "")) {
        throw new HttpsError("invalid-argument", "תאריך לא תקין.");
    }
    if (to < from) throw new HttpsError("invalid-argument", "תאריך הסיום לפני תאריך ההתחלה.");
    if (to < today) throw new HttpsError("failed-precondition", "התקופה הזו כבר עברה.");
    if (scheduling.daysBetween(from, to) >= MAX_VACATION_DAYS) {
        throw new HttpsError("invalid-argument", `חופשה יכולה להיות עד ${MAX_VACATION_DAYS} ימים.`);
    }
    if (note && String(note).length > 100) throw new HttpsError("invalid-argument", "ההערה ארוכה מדי.");
}

/**
 * השיעורים (רגילים וקבועים, לא חסימות) בתקופה שעוד לא התחילו - מה שהמורה צריך להחליט עליו.
 * data = loadScheduleData(from, to). מחזיר [{ date, item }] לפי הסדר.
 */
function lessonsInRange(from, to, data, now) {
    const out = [];
    for (let d = from; d <= to; d = scheduling.addDays(d, 1)) {
        for (const item of scheduling.buildDay(d, data)) {
            if (item.kind !== "lesson" && item.kind !== "recurring") continue;
            if (scheduling.minutesUntilLesson(d, item.start, now) <= 0) continue;
            out.push({ date: d, item });
        }
    }
    return out;
}

/** מה שהמורה רואה ברשימה. */
const toPreview = ({ date, item }) => ({
    DateString: date, StartTimeString: item.start, DurationMinutes: item.durationMinutes,
    StudentName: item.name || item.email || "", IsRecurring: item.kind === "recurring"
});

/** מבטל שיעור אחד בגלל החופשה: מוחק את מה שקשור אליו ושולח לתלמיד הודעה. */
async function cancelForVacation(date, item, vacation) {
    const db = admin.database();
    const key = scheduling.lessonNoteKey(date, item.kind, item.id);
    await Promise.all([
        scheduling.removeAttachments(key),
        scheduling.deleteNoteFiles(key),
        db.ref().update({ [`LessonNotes/${key}`]: null, [`Payments/${key}`]: null })
    ]);
    if (item.kind === "lesson") {
        await db.ref(`Lessons/${item.id}`).remove();
    } else {
        await db.ref("CancelledRecurringLessons").push({ DateString: date, StartTime: item.start, StudentEmail: item.email });
    }

    const when = notify.formatDateHe(date, true);
    const subject = item.subject || "שיעור";
    const kidName = item.kidId ? item.name : null;
    const reason = vacation.Note ? ` (${vacation.Note})` : "";
    await notify.notifyStudent(item.email, {
        pushTitle: "השיעור בוטל - אופק בחופשה 🏖️",
        pushBody: name => `היי ${name}, השיעור${kidName ? ` של ${kidName}` : ""} ב${notify.formatDateHe(date)} בשעה ${item.start} בוטל כי אופק בחופשה${reason}.`,
        emailSubject: `השיעור בוטל: ${when} בשעה ${item.start}`,
        emailBody: name => notify.studentEmail(name, [
            `${notify.whose(kidName)} ב${subject} שנקבע ל${when} בשעה ${item.start} בוטל, כי אופק בחופשה${reason}.`,
            ...(item.kind === "recurring" ? [`${notify.whose(kidName, true)} ממשיך כרגיל אחרי החופשה.`] : []),
            "",
            "אפשר לקבוע שיעור אחר דרך האפליקציה. אם יש שאלות, אפשר פשוט להשיב למייל הזה."
        ])
    });
}

/** כל החופשות (מהיום והלאה). */
exports.adminVacations = regional.https.onCall(async (data, context) => {
    requireTeacher(context);
    await scheduling.loadRules(true);
    const today = scheduling.israelNow().date;
    return { vacations: (scheduling._internal.RULES.vacations || []).filter(v => v.To >= today) };
});

/** קלט: { from, to }. מחזיר את השיעורים שכבר קבועים בתקופה, כדי שהמורה יחליט מה לעשות איתם. */
exports.adminVacationPreview = regional.https.onCall(async (data, context) => {
    requireTeacher(context);
    await scheduling.loadRules(true);
    const now = scheduling.israelNow();
    const from = data && data.from, to = data && data.to;
    validateVacation(from, to, "", now.date);
    const start = from < now.date ? now.date : from;
    return { lessons: lessonsInRange(start, to, await scheduling.loadScheduleData(start, to), now).map(toPreview) };
});

/** קלט: { from, to, note, cancelLessons }. שומר את החופשה, ואם ביקשו - מבטל את השיעורים בה. */
exports.adminAddVacation = regional.https.onCall(async (data, context) => {
    requireTeacher(context);
    await scheduling.loadRules(true);
    const now = scheduling.israelNow();
    const from = data && data.from, to = data && data.to;
    const note = String((data && data.note) || "").trim();
    validateVacation(from, to, note, now.date);

    const db = admin.database();
    const vacation = { From: from, To: to, Note: note };
    const ref = db.ref("Vacations").push();
    // רשימות ההמתנה לימי החופשה נמחקות (אין מה לחכות להם) - לפני הביטולים, כדי שלא יישלח "התפנה מקום"
    const update = { [`Vacations/${ref.key}`]: vacation };
    for (let d = from; d <= to; d = scheduling.addDays(d, 1)) update[`Waitlist/${d}`] = null;
    await db.ref().update(update);
    scheduling.invalidateRules();

    let cancelled = 0;
    if (data && data.cancelLessons) {
        const start = from < now.date ? now.date : from;
        const lessons = lessonsInRange(start, to, await scheduling.loadScheduleData(start, to), now);
        for (const { date, item } of lessons) {
            try { await cancelForVacation(date, item, vacation); cancelled++; }
            catch (e) { console.error("cancelForVacation", date, item.id, e); }
        }
    }
    console.log(`Vacation ${from}..${to} added, cancelled ${cancelled}`);
    return { ok: true, id: ref.key, cancelled };
});

/** קלט: { id }. מוחק חופשה (היומן נפתח שוב לימים האלה). שיעורים שבוטלו לא חוזרים. */
exports.adminDeleteVacation = regional.https.onCall(async (data, context) => {
    requireTeacher(context);
    const id = data && data.id;
    if (typeof id !== "string" || !id || /[.#$\[\]\/]/.test(id)) throw new HttpsError("invalid-argument", "חופשה לא תקינה.");
    await admin.database().ref(`Vacations/${id}`).remove();
    scheduling.invalidateRules();
    return { ok: true };
});

exports._internal = { validateVacation, lessonsInRange, toPreview };

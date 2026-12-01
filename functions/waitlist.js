// ==========================================
// רשימת המתנה - "הודע לי אם יתפנה מקום ביום הזה"
// ==========================================
// תלמיד נרשם ליום מסוים (/Waitlist/{date}/{uid}). כשמשהו מתפנה באותו יום (שיעור נמחק / הועבר /
// שיעור קבוע בוטל לשבוע / חסימה שוחררה), כל מי שברשימה לאותו יום מקבל פוש + מייל, ונמחק מהרשימה
// (מי שמגיע ראשון לאפליקציה - קובע). כך לא נשלחות הודעות חוזרות על אותה הרשמה.

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const scheduling = require("./scheduling");
const notify = require("./notify");

const { HttpsError } = functions.https;

/** כמה ימים לכל היותר תלמיד יכול לחכות להם במקביל. */
const MAX_WAITLIST_DAYS = 7;

/** בודק שאפשר להירשם לתאריך: לא עבר, לא שבת, ובתוך התקופה שאפשר לקבוע בה. */
function validateWaitlistDate(date, now, rules) {
    if (!scheduling.DATE_RE.test(date || "")) throw new HttpsError("invalid-argument", "תאריך לא תקין.");
    const daysAhead = scheduling.daysBetween(now.date, date);
    if (daysAhead < 0) throw new HttpsError("failed-precondition", "התאריך הזה כבר עבר.");
    if (daysAhead > rules.maxDaysAhead) throw new HttpsError("failed-precondition", "אי אפשר להירשם לתאריך רחוק כל כך.");
    if (scheduling.dayOfWeek(date) === 6) throw new HttpsError("failed-precondition", "בשבת אין שיעורים.");
}

/** הימים (מהיום והלאה) שהתלמיד כבר רשום אליהם. waitlist = כל /Waitlist. */
function activeDaysFor(uid, waitlist, today) {
    return Object.entries(waitlist || {})
        .filter(([date, entries]) => date >= today && entries && entries[uid])
        .map(([date]) => date);
}

/**
 * האם מקום שהתפנה רלוונטי להודעה: היום עוד לא נגמר, והשעה שהתפנתה עוד לא עברה
 * (אם היום - לפחות minMinutesAhead מעכשיו, כמו בקביעה רגילה).
 */
function shouldNotify(date, start, now, rules) {
    if (!date || date < now.date) return false;
    if (date > now.date) return true;
    return !start || scheduling.toMinutes(start) >= now.minutes + rules.minMinutesAhead;
}

/** שולח לכל הרשומים ליום date הודעה שהתפנה מקום, ומוחק אותם מהרשימה. exceptEmail = מי שפינה. */
async function notifyWaitlist(date, start, exceptEmail) {
    await scheduling.loadRules();
    const rules = scheduling._internal.RULES;
    if (!shouldNotify(date, start, scheduling.israelNow(), rules)) return 0;

    const ref = admin.database().ref(`Waitlist/${date}`);
    const entries = (await ref.once("value")).val() || {};
    const targets = Object.entries(entries).filter(([, w]) => w && w.Email && !scheduling.sameEmail(w.Email, exceptEmail));
    if (!targets.length) return 0;

    const day = notify.formatDateHe(date);
    const around = start ? ` (בסביבות ${start})` : "";
    await Promise.all(targets.map(([, w]) => notify.notifyStudent(w.Email, {
        pushTitle: "התפנה מקום! 🔔",
        pushBody: name => `היי ${name}, התפנה מקום ב${day}${around}. מי שקובע ראשון - מקבל אותו.`,
        emailSubject: `התפנה מקום ב${day}`,
        emailBody: name => notify.studentEmail(name, [
            `נרשמת לרשימת ההמתנה ל${notify.formatDateHe(date, true)} - והתפנה מקום${around}.`,
            "אפשר לקבוע דרך האפליקציה. מי שקובע ראשון - מקבל את המקום.",
            "",
            "(ההרשמה לרשימת ההמתנה ליום הזה הסתיימה. אם לא הספקת, אפשר להירשם שוב.)"
        ])
    })));

    const remove = {};
    targets.forEach(([uid]) => { remove[uid] = null; });
    await ref.update(remove);
    console.log(`Waitlist ${date}: notified ${targets.length}`);
    return targets.length;
}

exports.joinWaitlist = regional.https.onCall(async (data, context) => {
    const { uid, email } = scheduling.requireAuth(context);
    if (scheduling.isAdminEmail(email)) throw new HttpsError("permission-denied", "רשימת ההמתנה היא לתלמידים.");
    const rules = await scheduling.loadRules();
    const now = scheduling.israelNow();
    const date = data && data.date;
    validateWaitlistDate(date, now, rules);

    const db = admin.database();
    const [waitlistSnap, studentSnap] = await Promise.all([
        db.ref("Waitlist").orderByKey().startAt(now.date).once("value"),
        db.ref(`Students/${uid}`).once("value")
    ]);
    const active = activeDaysFor(uid, waitlistSnap.val(), now.date);
    if (active.includes(date)) return { ok: true, already: true };
    if (active.length >= MAX_WAITLIST_DAYS) {
        throw new HttpsError("failed-precondition", `אפשר להירשם לרשימת ההמתנה לעד ${MAX_WAITLIST_DAYS} ימים בבת אחת.`);
    }

    const student = studentSnap.val() || {};
    await db.ref(`Waitlist/${date}/${uid}`).set({
        Email: email,
        Name: student.FullName || email,
        CreatedAt: admin.database.ServerValue.TIMESTAMP
    });
    return { ok: true };
});

exports.leaveWaitlist = regional.https.onCall(async (data, context) => {
    const { uid } = scheduling.requireAuth(context);
    const date = data && data.date;
    if (!scheduling.DATE_RE.test(date || "")) throw new HttpsError("invalid-argument", "תאריך לא תקין.");
    await admin.database().ref(`Waitlist/${date}/${uid}`).remove();
    return { ok: true };
});

// ---------------- מתי מתפנה מקום ----------------

/** שיעור או חסימה נמחקו (ביטול, מחיקת חשבון, שחרור חסימה). */
exports.waitlistOnLessonDeleted = regional.database.ref("/Lessons/{lessonId}").onDelete(async snapshot => {
    const l = snapshot.val() || {};
    await notifyWaitlist(l.DateString, l.StartTimeString, l.StudentEmail === "Blocked" ? null : l.StudentEmail);
});

/** שיעור הועבר - הזמן הישן התפנה. */
exports.waitlistOnLessonMoved = regional.database.ref("/Lessons/{lessonId}").onUpdate(async change => {
    const before = change.before.val() || {};
    const after = change.after.val() || {};
    if (before.DateString === after.DateString && before.StartTimeString === after.StartTimeString) return;
    await notifyWaitlist(before.DateString, before.StartTimeString, null);
});

/** שיעור קבוע בוטל לשבוע אחד (או הועבר). */
exports.waitlistOnRecurringCancelled = regional.database.ref("/CancelledRecurringLessons/{cancelId}").onCreate(async snapshot => {
    const c = snapshot.val() || {};
    await notifyWaitlist(c.DateString, c.StartTime, c.StudentEmail);
});

exports.notifyWaitlist = notifyWaitlist;
exports._internal = { validateWaitlistDate, activeDaysFor, shouldNotify };

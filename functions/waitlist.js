// ==========================================
// רשימת המתנה - "הודע לי כשהשעה הזאת תתפנה"
// ==========================================
// תלמיד נרשם לשעה ולאורך שיעור ביום מסוים (/Waitlist/{date}/{uid}: Start, Duration).
// כשמשהו מתפנה באותו יום (שיעור נמחק / הועבר / שיעור קבוע בוטל לשבוע / חסימה שוחררה), בודקים לכל מי
// שברשימה אם השעה שביקש פנויה עכשיו לאורך שביקש. מי שכן - מקבל פוש + מייל ונמחק מהרשימה
// (מי שמגיע ראשון לאפליקציה - קובע). כך לא נשלחות הודעות חוזרות על אותה הרשמה.
// הרשמות ישנות בלי שעה (ליום שלם) מקבלות הודעה על כל מקום שמתפנה ביום, כמו קודם.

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
    if (scheduling.vacationOn(date, rules.vacations)) throw new HttpsError("failed-precondition", "לא ניתן לקבוע שיעורים בתאריך הזה.");
}

/** בודק שעה ואורך שתלמיד מבקש לחכות להם. זורק HttpsError אם לא תקינים. */
function validateWaitTime(start, duration, date, now, rules) {
    if (!/^\d{2}:\d{2}$/.test(start || "")) throw new HttpsError("invalid-argument", "שעה לא תקינה.");
    const startMin = scheduling.toMinutes(start);
    if (startMin % rules.slotMinutes !== 0 || startMin < rules.dayStart || startMin > rules.lastStart) {
        throw new HttpsError("failed-precondition", "השעה שנבחרה מחוץ לשעות הפעילות.");
    }
    if (!(rules.durations || [60, 90, 120]).includes(duration)) throw new HttpsError("invalid-argument", "אורך שיעור לא תקין.");
    if (scheduling.dayOfWeek(date) === 5 && startMin + duration + rules.breakMinutes > rules.fridayEnd) {
        throw new HttpsError("failed-precondition", "בשישי לא ניתן לסיים אחרי 14:00.");
    }
    if (date === now.date && startMin < now.minutes + rules.minMinutesAhead) {
        throw new HttpsError("failed-precondition", "השעה הזאת כבר קרובה מדי.");
    }
}

/** האם השעה (והאורך) שביקשו פנויים עכשיו, לפי השיעורים והחסימות של היום (dayItems). */
function waitSlotFree(w, dayItems, rules) {
    const startMin = scheduling.toMinutes(w.Start);
    const duration = Number(w.Duration) || 60;
    return !scheduling.findConflict(startMin, startMin + duration + rules.breakMinutes, dayItems);
}

/** הימים (מהיום והלאה) שהתלמיד כבר רשום אליהם. waitlist = כל /Waitlist. */
function activeDaysFor(uid, waitlist, today) {
    return Object.entries(waitlist || {})
        .filter(([date, entries]) => date >= today && entries && entries[uid])
        .map(([date]) => date);
}

/**
 * האם מקום שהתפנה רלוונטי להודעה: היום עוד לא נגמר, והשעה עוד לא עברה
 * (אם היום - לפחות minMinutesAhead מעכשיו, כמו בקביעה רגילה).
 */
function shouldNotify(date, start, now, rules) {
    if (!date || date < now.date) return false;
    if (date > now.date) return true;
    return !start || scheduling.toMinutes(start) >= now.minutes + rules.minMinutesAhead;
}

/**
 * מי מהרשומים ליום צריך לקבל הודעה עכשיו. freedStart = השעה שהתפנתה (להרשמות ישנות ליום שלם).
 * הרשמה עם שעה - רק אם השעה שלה פנויה עכשיו לאורך שביקשו, ועוד לא עברה.
 */
function entriesToNotify(entries, date, freedStart, dayItems, now, rules, exceptEmail) {
    return Object.entries(entries || {}).filter(([, w]) => {
        if (!w || !w.Email || scheduling.sameEmail(w.Email, exceptEmail)) return false;
        if (!w.Start) return shouldNotify(date, freedStart, now, rules);
        return shouldNotify(date, w.Start, now, rules) && waitSlotFree(w, dayItems, rules);
    });
}

/** שולח הודעה לכל מי שהשעה שלו התפנתה ביום date, ומוחק אותם מהרשימה. exceptEmail = מי שפינה. */
async function notifyWaitlist(date, start, exceptEmail) {
    await scheduling.loadRules();
    const rules = scheduling._internal.RULES;
    const now = scheduling.israelNow();
    if (!date || date < now.date) return 0;
    if (scheduling.vacationOn(date, rules.vacations)) return 0; // שיעור שבוטל בגלל חופשה - לא "התפנה מקום"

    const ref = admin.database().ref(`Waitlist/${date}`);
    const entries = (await ref.once("value")).val() || {};
    if (!Object.keys(entries).length) return 0;

    const dayItems = scheduling.buildDay(date, await scheduling.loadScheduleData(date, date));
    const targets = entriesToNotify(entries, date, start, dayItems, now, rules, exceptEmail);
    if (!targets.length) return 0;

    const day = notify.formatDateHe(date);
    await Promise.all(targets.map(([, w]) => {
        const what = w.Start ? `השעה ${w.Start} (${scheduling.durationText(w.Duration)})` : "מקום";
        const around = !w.Start && start ? ` (בסביבות ${start})` : "";
        return notify.notifyStudent(w.Email, {
            pushTitle: w.Start ? "השעה שחיכית לה התפנתה! 🔔" : "התפנה מקום! 🔔",
            pushBody: name => `היי ${name}, התפנתה ${what} ב${day}${around}. מי שקובע ראשון - מקבל אותה.`,
            emailSubject: `התפנתה ${what} ב${day}`,
            emailBody: name => notify.studentEmail(name, [
                `נרשמת לרשימת ההמתנה ל${notify.formatDateHe(date, true)} - והתפנתה ${what}${around}.`,
                "אפשר לקבוע דרך האפליקציה. מי שקובע ראשון - מקבל את המקום.",
                "",
                "(ההרשמה לרשימת ההמתנה ליום הזה הסתיימה. אם לא הספקת, אפשר להירשם שוב.)"
            ])
        });
    }));

    const remove = {};
    targets.forEach(([uid]) => { remove[uid] = null; });
    await ref.update(remove);
    console.log(`Waitlist ${date}: notified ${targets.length}`);
    return targets.length;
}

// קלט: { date, start, duration }. הרשמה חוזרת לאותו יום מחליפה את השעה הקודמת.
exports.joinWaitlist = regional.https.onCall(async (data, context) => {
    const { uid, email } = scheduling.requireAuth(context);
    if (scheduling.isAdminEmail(email)) throw new HttpsError("permission-denied", "רשימת ההמתנה היא לתלמידים.");
    const rules = await scheduling.loadRules();
    const now = scheduling.israelNow();
    const date = data && data.date;
    validateWaitlistDate(date, now, rules);
    const start = data && data.start;
    const duration = Number(data && data.duration) || 60;
    if (start) validateWaitTime(start, duration, date, now, rules);

    const db = admin.database();
    const [waitlistSnap, studentSnap, scheduleData] = await Promise.all([
        db.ref("Waitlist").orderByKey().startAt(now.date).once("value"),
        db.ref(`Students/${uid}`).once("value"),
        start ? scheduling.loadScheduleData(date, date) : Promise.resolve(null)
    ]);
    if (start && waitSlotFree({ Start: start, Duration: duration }, scheduling.buildDay(date, scheduleData), rules)) {
        throw new HttpsError("failed-precondition", "השעה הזאת פנויה עכשיו - אפשר פשוט לקבוע אותה.");
    }
    const active = activeDaysFor(uid, waitlistSnap.val(), now.date);
    if (!active.includes(date) && active.length >= MAX_WAITLIST_DAYS) {
        throw new HttpsError("failed-precondition", `אפשר להירשם לרשימת ההמתנה לעד ${MAX_WAITLIST_DAYS} ימים בבת אחת.`);
    }

    const student = studentSnap.val() || {};
    const entry = { Email: email, Name: student.FullName || email, CreatedAt: admin.database.ServerValue.TIMESTAMP };
    if (start) { entry.Start = start; entry.Duration = duration; }
    await db.ref(`Waitlist/${date}/${uid}`).set(entry);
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
exports._internal = { validateWaitlistDate, validateWaitTime, activeDaysFor, shouldNotify, waitSlotFree, entriesToNotify };

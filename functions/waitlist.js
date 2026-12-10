// ==========================================
// רשימת המתנה - "הודע לי כשהשעה הזאת תתפנה"
// ==========================================
// תלמיד נרשם לשעה ולאורך שיעור ביום מסוים (/Waitlist/{date}/{uid}: Start, Duration, CreatedAt).
// הרשימה היא תור לפי סדר ההרשמה. כשמשהו מתפנה באותו יום (שיעור נמחק / הועבר / שיעור קבוע בוטל לשבוע /
// חסימה שוחררה / שמירה נגמרה), עוברים על הרשומים לפי הסדר: הראשון שהשעה שלו פנויה מקבל פוש + מייל,
// והשעה נשמרת רק בשבילו לשעה (/WaitlistHolds/{date}/{uid}: Start, Duration, Until). לכל השאר היא תפוסה.
// אם לא קבע עד אז - השמירה נמחקת (releaseExpiredHolds) והבא בתור מקבל הודעה.
// לשעה שהמורה חסם אי אפשר להירשם: היא לא תתפנה.
// הרשמות ישנות בלי שעה (ליום שלם) מקבלות הודעה על כל מקום שמתפנה ביום, בלי שמירה.

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const scheduling = require("./scheduling");
const notify = require("./notify");

const { HttpsError } = functions.https;

/** כמה ימים לכל היותר תלמיד יכול לחכות להם במקביל. */
const MAX_WAITLIST_DAYS = 7;

/** כמה זמן השעה שמורה למי שקיבל הודעה, לפני שהבא בתור מקבל אותה. */
const HOLD_MINUTES = 60;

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
    if (date === now.date && startMin <= now.minutes) {
        throw new HttpsError("failed-precondition", "השעה הזאת כבר עברה.");
    }
}

/** האם השעה (והאורך) שביקשו פנויים עכשיו, לפי השיעורים והחסימות של היום (dayItems). */
function waitSlotFree(w, dayItems, rules) {
    const startMin = scheduling.toMinutes(w.Start);
    const duration = Number(w.Duration) || 60;
    return !scheduling.findConflict(startMin, startMin + duration + rules.breakMinutes, dayItems);
}

/** זמן שהמורה חסם ונופל על השעה המבוקשת (חסימה לא מתפנה), או undefined. */
function blockedConflict(w, dayItems, rules) {
    const startMin = scheduling.toMinutes(w.Start);
    const duration = Number(w.Duration) || 60;
    return scheduling.findConflict(startMin, startMin + duration + rules.breakMinutes,
        dayItems.filter(i => i.kind === "block" || i.kind === "recurringBlock"));
}

/** בלילה (22:00-08:00) השעה נספרת רק מ-08:00, כדי שמי שישן לא יפספס. */
const NIGHT_FROM = 22 * 60, NIGHT_UNTIL = 8 * 60;

/** כמה דקות מעכשיו עד שהשמירה מתחילה להיספר (0 ביום, עד 08:00 בלילה). */
function minutesUntilMorning(nowMinutes) {
    if (nowMinutes >= NIGHT_FROM) return 24 * 60 - nowMinutes + NIGHT_UNTIL;
    if (nowMinutes < NIGHT_UNTIL) return NIGHT_UNTIL - nowMinutes;
    return 0;
}

/** עד מתי השעה שמורה (מילישניות): שעה (מ-08:00 אם עכשיו לילה), ולא אחרי שהשיעור אמור להתחיל. */
function holdUntil(date, start, now, nowMs = Date.now()) {
    const toStart = scheduling.daysBetween(now.date, date) * 24 * 60 + scheduling.toMinutes(start) - now.minutes;
    const minutes = Math.min(minutesUntilMorning(now.minutes) + HOLD_MINUTES, toStart);
    return nowMs + Math.max(1, minutes) * 60000;
}

/** "17:05" / "מחר ב-09:00" - עד מתי השעה שמורה. */
function holdUntilText(until, now, nowMs = Date.now()) {
    const minutes = Math.round((until - nowMs) / 60000);
    return (now.minutes + minutes >= 24 * 60 ? "מחר ב-" : "") + scheduling.israelClock(until);
}

/** הימים (מהיום והלאה) שהתלמיד כבר רשום אליהם. waitlist = כל /Waitlist. */
function activeDaysFor(uid, waitlist, today) {
    return Object.entries(waitlist || {})
        .filter(([date, entries]) => date >= today && entries && entries[uid])
        .map(([date]) => date);
}

/** האם מקום שהתפנה רלוונטי להודעה: היום עוד לא נגמר, והשעה עוד לא עברה. */
function shouldNotify(date, start, now) {
    if (!date || date < now.date) return false;
    if (date > now.date) return true;
    return !start || scheduling.toMinutes(start) > now.minutes;
}

/**
 * מי מהרשומים ליום מקבל הודעה עכשיו, לפי סדר ההרשמה. freedStart = השעה שהתפנתה (להרשמות ישנות ליום שלם).
 * הרשמה עם שעה - רק אם השעה שלה פנויה עכשיו לאורך שביקשו, ועוד לא עברה, וגם לא נשמרה כבר
 * למישהו שנרשם לפניו באותו סבב (dayItems כולל את השמירות הקיימות, ומתעדכן כאן).
 * מחזיר [uid, entry, hold] - hold = מה לשמור (או null להרשמה ישנה ליום שלם).
 */
function entriesToNotify(entries, date, freedStart, dayItems, now, rules, exceptEmail, nowMs = Date.now()) {
    const items = [...dayItems];
    const ordered = Object.entries(entries || {})
        .sort(([, a], [, b]) => ((a && Number(a.CreatedAt)) || 0) - ((b && Number(b.CreatedAt)) || 0));
    const out = [];
    for (const [uid, w] of ordered) {
        if (!w || !w.Email || scheduling.sameEmail(w.Email, exceptEmail)) continue;
        if (!w.Start) {
            if (shouldNotify(date, freedStart, now)) out.push([uid, w, null]);
            continue;
        }
        if (!shouldNotify(date, w.Start, now) || !waitSlotFree(w, items, rules)) continue;
        const duration = Number(w.Duration) || 60;
        const hold = { Email: w.Email, Name: w.Name || w.Email, Start: w.Start, Duration: duration, Until: holdUntil(date, w.Start, now, nowMs) };
        items.push({ kind: "hold", start: w.Start, durationMinutes: duration });
        out.push([uid, w, hold]);
    }
    return out;
}

/** שולח הודעה לכל מי שהשעה שלו התפנתה ביום date, ומוחק אותם מהרשימה. exceptEmail = מי שפינה. */
async function notifyWaitlist(date, start, exceptEmail) {
    await scheduling.loadRules();
    const rules = scheduling._internal.RULES;
    const now = scheduling.israelNow();
    if (!date || date < now.date) return 0;
    if (scheduling.vacationOn(date, rules.vacations)) return 0; // שיעור שבוטל בגלל חופשה - לא "התפנה מקום"

    const db = admin.database();
    // נעילת היום: שני אירועים במקביל לא ישמרו את אותה שעה לשני אנשים
    const targets = await scheduling.withDayLock(date, async () => {
        const entries = (await db.ref(`Waitlist/${date}`).once("value")).val() || {};
        if (!Object.keys(entries).length) return [];
        const dayItems = scheduling.buildDay(date, await scheduling.loadScheduleData(date, date, { withHolds: true }));
        const found = entriesToNotify(entries, date, start, dayItems, now, rules, exceptEmail);
        const update = {};
        for (const [uid, , hold] of found) {
            update[`Waitlist/${date}/${uid}`] = null;
            if (hold) update[`WaitlistHolds/${date}/${uid}`] = hold;
        }
        if (found.length) await db.ref().update(update);
        return found;
    });
    if (!targets.length) return 0;

    const day = notify.formatDateHe(date);
    await Promise.all(targets.map(([, w, hold]) => {
        if (hold) {
            const what = `השעה ${w.Start} (${scheduling.durationText(w.Duration)})`;
            const until = holdUntilText(hold.Until, now);
            return notify.notifyStudent(w.Email, {
                pushTitle: "השעה שחיכית לה התפנתה",
                pushBody: name => `היי ${name}, התפנתה ${what} ב${day}. היא שמורה לך עד ${until}, ואחרי זה עוברת לבא בתור.`,
                emailSubject: `התפנתה ${what} ב${day}`,
                emailBody: name => notify.studentEmail(name, [
                    `נרשמת לרשימת ההמתנה ל${notify.formatDateHe(date, true)} - והתפנתה ${what}.`,
                    `השעה שמורה לך עד ${until}. אפשר לקבוע אותה דרך האפליקציה. אם לא תקבע/י עד אז, היא עוברת לבא בתור.`,
                    ...(date === now.date ? ["", "שיעור באותו יום צריך גם אישור של אופק."] : [])
                ])
            });
        }
        const around = start ? ` (בסביבות ${start})` : "";
        return notify.notifyStudent(w.Email, {
            pushTitle: "התפנה מקום",
            pushBody: name => `היי ${name}, התפנה מקום ב${day}${around}. מי שקובע ראשון - מקבל אותו.`,
            emailSubject: `התפנה מקום ב${day}`,
            emailBody: name => notify.studentEmail(name, [
                `נרשמת לרשימת ההמתנה ל${notify.formatDateHe(date, true)} - והתפנה מקום${around}.`,
                "אפשר לקבוע דרך האפליקציה. מי שקובע ראשון - מקבל את המקום.",
                "",
                "(ההרשמה לרשימת ההמתנה ליום הזה הסתיימה. אם לא הספקת, אפשר להירשם שוב.)"
            ])
        });
    }));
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
        start ? scheduling.loadScheduleData(date, date, { withHolds: true }) : Promise.resolve(null)
    ]);
    if (start) {
        const block = blockedConflict({ Start: start, Duration: duration }, scheduling.buildDay(date, scheduleData), rules);
        if (block) throw new HttpsError("failed-precondition", "השעה הזאת חסומה אצל אופק ולא תתפנה.");
    }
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

/** שמירה מרשימת ההמתנה נגמרה (קבע, או שעברה השעה) - הבא בתור מקבל את מה שפנוי. */
exports.waitlistOnHoldReleased = regional.database.ref("/WaitlistHolds/{date}/{uid}").onDelete(async (snapshot, context) => {
    await notifyWaitlist(context.params.date, null, null);
});

/** כל 5 דקות: מוחק שמירות שהזמן שלהן נגמר (המחיקה מפעילה את waitlistOnHoldReleased). */
exports.releaseExpiredHolds = regional.pubsub.schedule("every 5 minutes").onRun(async () => {
    const today = scheduling.israelNow().date;
    const all = (await admin.database().ref("WaitlistHolds").once("value")).val() || {};
    const update = {};
    for (const [date, holds] of Object.entries(all)) {
        if (date < today) { update[date] = null; continue; }
        for (const [uid, h] of Object.entries(holds || {})) {
            if (!h || !(Number(h.Until) > Date.now())) update[`${date}/${uid}`] = null;
        }
    }
    if (Object.keys(update).length) await admin.database().ref("WaitlistHolds").update(update);

    // הרשמות של היום ששעתן כבר עברה - נמחקות (ימים שעברו נמחקים בניקוי הלילי)
    const now = scheduling.israelNow();
    const todays = (await admin.database().ref(`Waitlist/${today}`).once("value")).val() || {};
    const passed = {};
    for (const [uid, w] of Object.entries(todays)) if (scheduling.waitPassed(today, w, now)) passed[uid] = null;
    if (Object.keys(passed).length) {
        await admin.database().ref(`Waitlist/${today}`).update(passed);
        console.log(`Waitlist ${today}: removed ${Object.keys(passed).length} passed`);
    }
    return null;
});

/** שיעור קבוע בוטל לשבוע אחד (או הועבר). */
exports.waitlistOnRecurringCancelled = regional.database.ref("/CancelledRecurringLessons/{cancelId}").onCreate(async snapshot => {
    const c = snapshot.val() || {};
    await notifyWaitlist(c.DateString, c.StartTime, c.StudentEmail);
});

exports.notifyWaitlist = notifyWaitlist;
exports._internal = { validateWaitlistDate, validateWaitTime, activeDaysFor, shouldNotify, waitSlotFree, entriesToNotify, blockedConflict, holdUntil, holdUntilText };

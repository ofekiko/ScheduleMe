// ==========================================
// מחיקת חשבון ע"י התלמיד (דרישה של Google Play לאפליקציות שיש בהן הרשמה)
// ==========================================
// נמחקים: הפרופיל (/Students/{uid}), השיעורים העתידיים, סיכומי השיעורים (וקבצים מצורפים), והחשבון עצמו ב-Firebase Auth.
// שיעורים קבועים מופסקים מהיום (או נמחקים אם עוד לא התחילו).
// שיעורים שכבר התקיימו נשארים אצל המורה (לרישום התשלומים והקבלות), כפי שכתוב במדיניות הפרטיות.

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const scheduling = require("./scheduling");
const notify = require("./notify");

const { HttpsError } = functions.https;

/**
 * מה צריך לשנות במסד כדי למחוק את התלמיד (בלי לגעת בשיעורים שכבר עברו).
 * מחזיר אובייקט עדכון רב-נתיבי ל-db.ref().update(), ומספרים לסיכום.
 */
function planAccountDeletion(uid, email, now, lessons, recurring, notes = {}, attachments = {}, waitlist = {}) {
    const updates = { [`Students/${uid}`]: null, [`Inbox/${uid}`]: null, [`Signups/${uid}`]: null };
    let futureLessons = 0;
    let recurringStopped = 0;
    const yesterday = scheduling.addDays(now.date, -1);

    for (const [id, l] of Object.entries(lessons || {})) {
        if (!scheduling.sameEmail(l.StudentEmail, email)) continue;
        const upcoming = l.DateString > now.date ||
            (l.DateString === now.date && scheduling.toMinutes(l.StartTimeString) > now.minutes);
        if (!upcoming) continue;
        updates[`Lessons/${id}`] = null;
        futureLessons++;
    }

    for (const [id, r] of Object.entries(recurring || {})) {
        if (!scheduling.sameEmail(r.StudentEmail, email)) continue;
        if (r.ValidUntilDateString && r.ValidUntilDateString < now.date) continue; // כבר הסתיים
        if (r.ValidFromDateString && r.ValidFromDateString >= now.date) {
            updates[`RecurringLessons/${id}`] = null; // עוד לא התחיל - אין היסטוריה לשמור
        } else {
            updates[`RecurringLessons/${id}/ValidUntilDateString`] = yesterday;
        }
        recurringStopped++;
    }

    // סיכומי שיעור ושיעורי בית - תוכן לימודי של התלמיד, לא נדרש לרישום ההכנסות
    for (const [key, n] of Object.entries(notes || {})) {
        if (n && scheduling.sameEmail(n.StudentEmail, email)) updates[`LessonNotes/${key}`] = null;
    }

    // הקבצים שהתלמיד צירף לשיעורים
    for (const [key, a] of Object.entries(attachments || {})) {
        if (a && scheduling.sameEmail(a.StudentEmail, email)) updates[`LessonAttachments/${key}`] = null;
    }

    // רשימות המתנה
    for (const [date, entries] of Object.entries(waitlist || {})) {
        if (entries && entries[uid]) updates[`Waitlist/${date}/${uid}`] = null;
    }

    return { updates, futureLessons, recurringStopped };
}

exports.deleteMyAccount = regional.https.onCall(async (data, context) => {
    const { uid, email } = scheduling.requireAuth(context);
    if (scheduling.isAdminEmail(email)) {
        throw new HttpsError("permission-denied", "אי אפשר למחוק את חשבון המורה מהאפליקציה.");
    }

    const db = admin.database();
    const now = scheduling.israelNow();
    const [studentSnap, lessonsSnap, recurringSnap, notesSnap, attachSnap, waitlistSnap] = await Promise.all([
        db.ref(`Students/${uid}`).once("value"),
        db.ref("Lessons").orderByChild("DateString").startAt(now.date).once("value"),
        db.ref("RecurringLessons").once("value"),
        db.ref("LessonNotes").orderByChild("StudentEmail").equalTo(email).once("value"),
        db.ref("LessonAttachments").orderByChild("StudentEmail").equalTo(email).once("value"),
        db.ref("Waitlist").orderByKey().startAt(now.date).once("value")
    ]);
    const student = studentSnap.val() || {};

    const plan = planAccountDeletion(uid, email, now, lessonsSnap.val(), recurringSnap.val(), notesSnap.val(), attachSnap.val(), waitlistSnap.val());
    await db.ref().update(plan.updates);
    // הקבצים שצורפו לסיכומים שנמחקו
    await Promise.all(Object.keys(plan.updates)
        .filter(p => p.startsWith("LessonNotes/"))
        .map(p => scheduling.deleteNoteFiles(p.slice("LessonNotes/".length))));
    // כל הקבצים שהתלמיד העלה
    await scheduling.bucket().deleteFiles({ prefix: scheduling.studentFilesPrefix(uid) }).catch(e => console.error("deleteFiles", e.message));
    await admin.auth().deleteUser(uid);

    const name = student.FullName || email;
    await notify.queueEmail({
        subject: `חשבון נמחק: ${name}`,
        body: `${name} (${email}) מחק/ה את החשבון שלו/ה באפליקציה.\n` +
            `שיעורים עתידיים שבוטלו: ${plan.futureLessons}\n` +
            `שיעורים קבועים שהופסקו: ${plan.recurringStopped}\n\n` +
            "שיעורים שכבר התקיימו נשארו ברשימת התשלומים."
    });

    return { ok: true, futureLessons: plan.futureLessons, recurringStopped: plan.recurringStopped };
});

// ==========================================
// הרשמה חדשה: מייל למורה עם השם, הטלפון והאימייל (ובחשבון הורה - שמות הילדים), כדי שיידע שמישהו הצטרף
// ==========================================

const clean = v => String(v == null ? "" : v).trim();

/** נושא ותוכן המייל על תלמיד/הורה שנרשם. */
function signupEmail(p) {
    p = p || {};
    const name = clean(p.FullName) || "(בלי שם)";
    const kids = Object.values(p.Kids || {}).map(k => clean(k && k.FullName)).filter(Boolean);
    const isParent = p.IsParent === true || kids.length > 0;
    const lines = [
        `הרשמה חדשה ל-ScheduleMe (${isParent ? "חשבון הורה" : "תלמיד/ה"}):`,
        "",
        `שם: ${name}`,
        `טלפון: ${clean(p.Phone) || "לא צוין"}`,
        `אימייל: ${clean(p.Email) || "לא צוין"}`
    ];
    if (clean(p.Address)) lines.push(`כתובת: ${clean(p.Address)}`);
    if (isParent) {
        lines.push(kids.length ? `ילדים: ${kids.join(", ")}` : "ילדים: עוד לא נוספו");
        for (const k of Object.values(p.Kids || {})) {
            const kn = clean(k && k.FullName);
            const extra = [clean(k && k.Grade) && `כיתה ${clean(k.Grade)}`, clean(k && k.Units) && `${clean(k.Units)} יח"ל`].filter(Boolean).join(", ");
            if (kn && extra) lines.push(`  ${kn}: ${extra}`);
        }
    } else {
        const extra = [clean(p.Grade) && `כיתה ${clean(p.Grade)}`, clean(p.Units) && `${clean(p.Units)} יח"ל`].filter(Boolean).join(", ");
        if (extra) lines.push(`כיתה ויחידות: ${extra}`);
    }
    return { subject: `הרשמה חדשה: ${name}${isParent ? " (הורה)" : ""}`, body: lines.join("\n") };
}

exports.onStudentCreated = regional.database.ref("/Students/{uid}").onCreate(async snap => {
    try {
        const p = snap.val() || {};
        if (scheduling.isAdminEmail(p.Email)) return; // לא על המורה עצמו
        // זמן ההרשמה - ל"נרשמו לאחרונה" במסך הבית של המורה
        await admin.database().ref(`Signups/${snap.key}`).set(admin.database.ServerValue.TIMESTAMP);
        await notify.queueEmail(signupEmail(p)); // בלי "to" = למורה
    } catch (e) {
        console.error("onStudentCreated", e);
    }
});

exports._internal = { planAccountDeletion, signupEmail };

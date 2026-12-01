// ==========================================
// מחיקת חשבון ע"י התלמיד (דרישה של Google Play לאפליקציות שיש בהן הרשמה)
// ==========================================
// נמחקים: הפרופיל (/Students/{uid}), השיעורים העתידיים, והחשבון עצמו ב-Firebase Auth.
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
function planAccountDeletion(uid, email, now, lessons, recurring) {
    const updates = { [`Students/${uid}`]: null };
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

    return { updates, futureLessons, recurringStopped };
}

exports.deleteMyAccount = regional.https.onCall(async (data, context) => {
    const { uid, email } = scheduling.requireAuth(context);
    if (scheduling.isAdminEmail(email)) {
        throw new HttpsError("permission-denied", "אי אפשר למחוק את חשבון המורה מהאפליקציה.");
    }

    const db = admin.database();
    const now = scheduling.israelNow();
    const [studentSnap, lessonsSnap, recurringSnap] = await Promise.all([
        db.ref(`Students/${uid}`).once("value"),
        db.ref("Lessons").orderByChild("DateString").startAt(now.date).once("value"),
        db.ref("RecurringLessons").once("value")
    ]);
    const student = studentSnap.val() || {};

    const plan = planAccountDeletion(uid, email, now, lessonsSnap.val(), recurringSnap.val());
    await db.ref().update(plan.updates);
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

exports._internal = { planAccountDeletion };

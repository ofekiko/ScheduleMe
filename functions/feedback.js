// ==========================================
// משוב: תלמיד/הורה כותב מה אפשר לשפר (מהתפריט, באפליקציה ובאתר).
// נשמר ב-/Feedback (רק המורה קורא, ברשימה "משוב" בתפריט של המורה) ונשלח גם במייל למורה.
// ==========================================

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const scheduling = require("./scheduling");
const notify = require("./notify");

const { HttpsError } = functions.https;

const MAX_LENGTH = 2000;
const PER_DAY = 5;
const DAY_MS = 24 * 60 * 60 * 1000;

const clean = v => String(v == null ? "" : v).trim();

/** הטקסט אחרי ניקוי, או שגיאה עם הסבר. */
function checkText(raw) {
    const text = clean(raw).replace(/\r\n/g, "\n");
    if (!text) throw new HttpsError("invalid-argument", "כתבו משהו לפני השליחה.");
    if (text.length > MAX_LENGTH) throw new HttpsError("invalid-argument", `המשוב ארוך מדי (עד ${MAX_LENGTH} תווים).`);
    return text;
}

/** כמה משובים המשתמש שלח ב-24 השעות האחרונות. */
function sentToday(existing, now) {
    return Object.values(existing || {}).filter(f => f && typeof f.At === "number" && now - f.At < DAY_MS).length;
}

/** "תלמיד/ה" / "הורה", לפי הפרופיל. */
function roleOf(profile) {
    const p = profile || {};
    return p.IsParent === true || Object.keys(p.Kids || {}).length > 0 ? "הורה" : "תלמיד/ה";
}

/** נושא ותוכן המייל למורה. */
function feedbackEmail({ name, role, email, text }) {
    const who = clean(name) || "(בלי שם)";
    return {
        subject: `משוב חדש: ${who}`,
        body: [`משוב חדש ב-ScheduleMe (${role}):`, "", `שם: ${who}`, `אימייל: ${clean(email) || "לא צוין"}`, "", text].join("\n")
    };
}

exports.submitFeedback = regional.https.onCall(async (data, context) => {
    const { uid, email } = scheduling.requireAuth(context);
    const text = checkText(data && data.text);
    const db = admin.database();

    const now = Date.now();
    const mine = (await db.ref("Feedback").orderByChild("Uid").equalTo(uid).once("value")).val();
    if (sentToday(mine, now) >= PER_DAY) {
        throw new HttpsError("resource-exhausted", "אפשר לשלוח עד 5 משובים ביום. נסו שוב מחר.");
    }

    const profile = (await db.ref(`Students/${uid}`).once("value")).val() || {};
    const name = clean(profile.FullName);
    const role = roleOf(profile);

    await db.ref("Feedback").push({ Uid: uid, Email: email, Name: name, Role: role, Text: text, At: admin.database.ServerValue.TIMESTAMP });
    try {
        await notify.queueEmail(feedbackEmail({ name, role, email, text })); // בלי "to" = למורה
    } catch (e) {
        console.error("submitFeedback email", e.message); // המשוב כבר נשמר ויופיע ברשימה
    }
    return { ok: true };
});

exports._internal = { checkText, sentToday, roleOf, feedbackEmail, MAX_LENGTH, PER_DAY };

// ==========================================
// הרשמה: אחרי שהחשבון נוצר (באפליקציה או באתר), השרת שומר את פרטי התלמיד ב-/Students/{uid}.
// למה בשרת: מיד אחרי יצירת החשבון לטלפון עוד אין הרשאה לכתוב למסד (בעיקר ב-Chrome באייפון),
// והכתיבה נדחתה. כאן אין תלות בזה. הבדיקות כמו בחוקי המסד (database.rules.json, Students).
// ==========================================

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");

const { HttpsError } = functions.https;

const MAX_KIDS = 10;

const str = v => (v == null ? "" : String(v)).trim();

/** טקסט עד max תווים. required - לא ריק. */
function text(v, max, what, required = false) {
    if (v != null && typeof v !== "string") throw new HttpsError("invalid-argument", `${what} לא תקין.`);
    const s = str(v);
    if (required && !s) throw new HttpsError("invalid-argument", `חסר ${what}.`);
    if (s.length > max) throw new HttpsError("invalid-argument", `${what} ארוך מדי.`);
    return s;
}

const flag = (v, fallback) => (typeof v === "boolean" ? v : fallback);

/** "yyyy-MM-dd HH:mm:ss" ב-UTC - כמו שהאפליקציה והאתר שמרו עד עכשיו. */
const utcStamp = ms => new Date(ms).toISOString().replace("T", " ").slice(0, 19);

/**
 * הפרופיל שנשמר, מתוך מה שהטופס שלח. האימייל - מהחשבון עצמו (לא מהטופס). זורק HttpsError עם הסבר.
 * פונקציה טהורה - נבדקת בטסט.
 */
function buildProfile(p, tokenEmail, nowMs) {
    if (!p || typeof p !== "object") throw new HttpsError("invalid-argument", "חסרים פרטים.");
    if (!tokenEmail) throw new HttpsError("failed-precondition", "לחשבון אין אימייל.");
    const phone = str(p.Phone).replace(/[-\s]/g, "");
    if (!/^05\d{8}$/.test(phone)) throw new HttpsError("invalid-argument", "מספר הטלפון לא תקין.");

    const data = {
        FullName: text(p.FullName, 100, "שם", true),
        Phone: phone,
        Email: String(tokenEmail).toLowerCase(),
        Address: text(p.Address, 200, "כתובת"),
        WantsNotifications: flag(p.WantsNotifications, true),
        WantsEmails: flag(p.WantsEmails, true),
        RegistrationDate: utcStamp(nowMs),
        TermsAccepted: text(p.TermsAccepted, 20, "גרסת התקנון")
    };
    if (p.IsParent === true) {
        const entries = Object.entries(p.Kids && typeof p.Kids === "object" ? p.Kids : {});
        if (!entries.length) throw new HttpsError("invalid-argument", "צריך להוסיף לפחות ילד/ה אחד/ת.");
        if (entries.length > MAX_KIDS) throw new HttpsError("invalid-argument", "יותר מדי ילדים.");
        data.IsParent = true;
        data.Kids = {};
        for (const [id, k] of entries) {
            if (!/^[A-Za-z0-9_-]{1,64}$/.test(id) || !k || typeof k !== "object") throw new HttpsError("invalid-argument", "פרטי הילדים לא תקינים.");
            const kid = { FullName: text(k.FullName, 100, "שם הילד/ה", true) };
            const grade = text(k.Grade, 30, "כיתה"), units = text(k.Units, 30, "יחידות");
            if (grade) kid.Grade = grade;
            if (units) kid.Units = units;
            data.Kids[id] = kid;
        }
    } else {
        const grade = text(p.Grade, 30, "כיתה"), units = text(p.Units, 30, "יחידות");
        if (grade) data.Grade = grade;
        if (units) data.Units = units;
    }
    if (!data.TermsAccepted) delete data.TermsAccepted;
    return data;
}

/** שומר את פרטי ההרשמה של המשתמש המחובר. אם כבר נשמרו (ניסיון חוזר) - מחזיר הצלחה בלי לשנות. */
exports.completeRegistration = regional.https.onCall(async (data, context) => {
    if (!context.auth) throw new HttpsError("unauthenticated", "צריך להתחבר מחדש.");
    const uid = context.auth.uid;
    const profile = buildProfile(data && data.profile, context.auth.token.email, Date.now());
    const ref = admin.database().ref(`Students/${uid}`);
    // רק אם אין עדיין פרופיל: לא דורסים תלמיד קיים (ההרשמה היא פעם אחת)
    const result = await ref.transaction(current => (current == null ? profile : undefined), undefined, false);
    return { ok: true, existed: !result.committed };
});

exports._internal = { buildProfile, utcStamp };

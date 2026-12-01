// ==========================================
// הודעות לתלמידים - התראות פוש ומיילים
// ==========================================
// מקום אחד לשליחת הודעות, כדי שכל הפונקציות (תזכורות, קביעה, ביטול) ישלחו אותו דבר באותה דרך.
// מיילים לא נשלחים מכאן ישירות: הם נכנסים ל-/EmailQueue ופונקציית sendQueuedEmail שולחת אותם.

const admin = require("firebase-admin");

const HEBREW_DAYS = ["ראשון", "שני", "שלישי", "רביעי", "חמישי", "שישי", "שבת"];

/** "YYYY-MM-DD" -> "יום רביעי 02/12" (עם withYear: "יום רביעי 02/12/2026"). */
function formatDateHe(dateStr, withYear = false) {
    const [y, m, d] = dateStr.split("-").map(Number);
    const dow = new Date(Date.UTC(y, m - 1, d)).getUTCDay();
    const dd = String(d).padStart(2, "0");
    const mm = String(m).padStart(2, "0");
    return `יום ${HEBREW_DAYS[dow]} ${dd}/${mm}${withYear ? `/${y}` : ""}`;
}

/** מוצא את פרופיל התלמיד לפי אימייל (בלי תלות באותיות גדולות/קטנות). מחזיר { uid, student } או null. */
async function findStudentByEmail(email) {
    if (!email) return null;
    const snap = await admin.database().ref("Students").once("value");
    const wanted = String(email).toLowerCase();
    for (const [uid, student] of Object.entries(snap.val() || {})) {
        if (student && student.Email && String(student.Email).toLowerCase() === wanted) {
            return { uid, student };
        }
    }
    return null;
}

/**
 * שולח התראת פוש לתלמיד, אם יש לו טוקן ולא כיבה התראות.
 * טוקן שכבר לא תקף נמחק (הוא יתעדכן בהתחברות הבאה).
 * מחזיר true אם נשלח.
 */
async function sendPush(uid, student, title, body) {
    if (!student || student.WantsNotifications === false || !student.FcmToken) {
        console.log(`Push "${title}" to ${student && student.Email} skipped: ${student && student.FcmToken ? "notifications turned off" : "no FCM token"}`);
        return false;
    }
    try {
        await admin.messaging().send({
            notification: { title, body },
            android: { priority: "high", notification: { channelId: "default_channel", sound: "default" } },
            token: student.FcmToken
        });
        return true;
    } catch (e) {
        console.error(`Push "${title}" to ${student.Email} failed:`, e.code || e.message);
        if (e.code === "messaging/registration-token-not-registered" || e.code === "messaging/invalid-registration-token") {
            await admin.database().ref(`Students/${uid}/FcmToken`).remove();
            student.FcmToken = null;
        }
        return false;
    }
}

/** מכניס מייל לתור. בלי to - המייל נשלח למורה. */
async function queueEmail({ to, subject, body }) {
    const entry = { Subject: String(subject).slice(0, 200), Body: String(body).slice(0, 2000) };
    if (to) entry.To = String(to).toLowerCase();
    await admin.database().ref("EmailQueue").push(entry);
}

/**
 * הודעה לתלמיד על שינוי בשיעור שלו: פוש (אם אפשר) + מייל.
 * כל אחד מהם נשלח רק אם התלמיד לא כיבה אותו בהגדרות (WantsNotifications / WantsEmails).
 */
async function notifyStudent(email, { pushTitle, pushBody, emailSubject, emailBody }) {
    try {
        const found = await findStudentByEmail(email);
        const name = (found && found.student.FullName) || "";
        const tasks = [];
        if (pushTitle && found) tasks.push(sendPush(found.uid, found.student, pushTitle, pushBody(name)));
        if (emailSubject && found && found.student.WantsEmails === false) {
            console.log(`Email "${emailSubject}" to ${email} skipped: emails turned off`);
        } else if (emailSubject) {
            tasks.push(queueEmail({ to: email, subject: emailSubject, body: emailBody(name) }));
        }
        await Promise.all(tasks);
    } catch (e) {
        // הודעה שלא נשלחה לא צריכה להכשיל את הפעולה עצמה (הביטול/הקביעה כבר בוצעו)
        console.error(`notifyStudent(${email}) failed:`, e);
    }
}

/**
 * "השיעור שלך" / "השיעור של נועה" (בחשבון משפחתי ההודעות הולכות להורה).
 * recurring: "השיעור הקבוע שלך" / "השיעור הקבוע של נועה".
 */
function whose(kidName, recurring = false) {
    const lesson = recurring ? "השיעור הקבוע" : "השיעור";
    return kidName ? `${lesson} של ${kidName}` : `${lesson} שלך`;
}

/** חתימה וברכה אחידות למיילים לתלמידים. */
function studentEmail(name, lines) {
    return [`היי${name ? " " + name : ""},`, "", ...lines, "", "אופק"].join("\n");
}

module.exports = { HEBREW_DAYS, formatDateHe, findStudentByEmail, sendPush, queueEmail, notifyStudent, studentEmail, whose };

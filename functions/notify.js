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

const SITE_URL = "https://schedule-me-tutor.web.app";

/** לאן אפשר לשלוח פוש לתלמיד: האפליקציה (FcmToken) וכל דפדפן שהפעיל התראות (WebPush). */
function pushTargets(uid, student) {
    const targets = [];
    if (student && student.FcmToken) targets.push({ token: student.FcmToken, path: `Students/${uid}/FcmToken` });
    for (const [id, entry] of Object.entries((student && student.WebPush) || {})) {
        if (entry && typeof entry.Token === "string") targets.push({ token: entry.Token, path: `Students/${uid}/WebPush/${id}` });
    }
    return targets;
}

/** יש לתלמיד לפחות מכשיר אחד שמקבל פוש (אחרת התזכורת נשלחת במייל). */
const hasPushTarget = student => pushTargets("", student).length > 0;

/** שומר את ההתראה בהיסטוריה של התלמיד (/Inbox) - מוצגת אצלו ב"הודעות" (נמחקת אחרי חודש). */
async function logInbox(uid, title, body) {
    if (!uid) return;
    try {
        await admin.database().ref(`Inbox/${uid}`).push({ Title: String(title).slice(0, 200), Body: String(body || "").slice(0, 1000), At: Date.now() });
    } catch (e) { console.error(`logInbox(${uid}) failed:`, e.code || e.message); }
}

/**
 * שולח התראת פוש לתלמיד - לאפליקציה ולכל דפדפן שהפעיל התראות - אם לא כיבה התראות.
 * ההתראה נרשמת גם ב"הודעות" של התלמיד (גם כשלא נשלח פוש), אלא אם log: false.
 * טוקן שכבר לא תקף נמחק (הוא יתעדכן בכניסה הבאה).
 * מחזיר true אם נשלח לפחות למכשיר אחד.
 */
async function sendPush(uid, student, title, body, { log = true, link = "/#/calendar?from=push" } = {}) {
    if (log) await logInbox(uid, title, body);
    const targets = pushTargets(uid, student);
    if (!student || student.WantsNotifications === false || targets.length === 0) {
        console.log(`Push "${title}" to ${student && student.Email} skipped: ${targets.length ? "notifications turned off" : "no push token"}`);
        return false;
    }
    try {
        const res = await admin.messaging().sendEachForMulticast({
            tokens: targets.map(t => t.token),
            notification: { title, body },
            android: { priority: "high", notification: { channelId: "default_channel", sound: "default" } },
            webpush: {
                notification: { icon: `${SITE_URL}/app/icons/icon-192.png`, dir: "rtl", lang: "he" },
                fcmOptions: { link: `${SITE_URL}${link}` }
            }
        });
        const dead = {};
        res.responses.forEach((r, i) => {
            if (r.success) return;
            const code = r.error && r.error.code;
            console.error(`Push "${title}" to ${student.Email} (${targets[i].path.split("/")[2]}) failed:`, code || (r.error && r.error.message));
            if (code === "messaging/registration-token-not-registered" || code === "messaging/invalid-registration-token" || code === "messaging/invalid-argument") {
                dead[targets[i].path] = null;
            }
        });
        if (Object.keys(dead).length) {
            await admin.database().ref().update(dead);
            if (dead[`Students/${uid}/FcmToken`] === null) student.FcmToken = null;
            for (const path of Object.keys(dead)) {
                const id = path.split("/WebPush/")[1];
                if (id && student.WebPush) delete student.WebPush[id];
            }
        }
        return res.successCount > 0;
    } catch (e) {
        console.error(`Push "${title}" to ${student.Email} failed:`, e.code || e.message);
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

/**
 * התראה למורה: פוש לטלפון שלו (/TeacherDevice/FcmToken, נשמר בכניסה לאפליקציה) + מייל.
 * פוש שנכשל לא מכשיל את הפעולה - המייל נשלח בכל מקרה.
 */
async function notifyTeacher({ title, body, emailBody }) {
    try {
        const ref = admin.database().ref("TeacherDevice/FcmToken");
        const token = (await ref.once("value")).val();
        if (typeof token === "string" && token) {
            try {
                await admin.messaging().send({
                    token,
                    notification: { title, body },
                    android: { priority: "high", notification: { channelId: "default_channel", sound: "default" } }
                });
            } catch (e) {
                console.error(`Teacher push "${title}" failed:`, e.code || e.message);
                if (e.code === "messaging/registration-token-not-registered" || e.code === "messaging/invalid-registration-token") await ref.remove();
            }
        }
        await queueEmail({ subject: title, body: emailBody || body });
    } catch (e) {
        console.error("notifyTeacher failed:", e);
    }
}

/** חתימה וברכה אחידות למיילים לתלמידים. */
function studentEmail(name, lines) {
    return [`היי${name ? " " + name : ""},`, "", ...lines, "", "אופק"].join("\n");
}

module.exports = { SITE_URL, logInbox, HEBREW_DAYS, formatDateHe, findStudentByEmail, sendPush, hasPushTarget, queueEmail, notifyStudent, notifyTeacher, studentEmail, whose };

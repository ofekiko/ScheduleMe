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

const MAX_PHONES = 5;

/**
 * הטלפונים של חשבון: Devices (טוקן לכל טלפון, הכי חדשים קודם, עד MAX_PHONES) + FcmToken הישן.
 * base = הנתיב של החשבון במסד (Students/{uid} או TeacherDevice).
 */
function phoneTargets(base, record) {
    const targets = [];
    const devices = Object.entries((record && record.Devices) || {})
        .filter(([, d]) => d && typeof d.Token === "string" && d.Token)
        .sort((a, b) => (Number(b[1].At) || 0) - (Number(a[1].At) || 0))
        .slice(0, MAX_PHONES);
    for (const [id, d] of devices) targets.push({ token: d.Token, path: `${base}/Devices/${id}` });
    if (record && typeof record.FcmToken === "string" && record.FcmToken) targets.push({ token: record.FcmToken, path: `${base}/FcmToken` });
    return targets;
}

/** בלי אותו טוקן פעמיים (טלפון שעבר מ-FcmToken ל-Devices). */
function uniqueTargets(targets) {
    const seen = new Set();
    return targets.filter(t => !seen.has(t.token) && seen.add(t.token));
}

const DEAD_TOKEN = new Set(["messaging/registration-token-not-registered", "messaging/invalid-registration-token", "messaging/invalid-argument"]);

/** לאן אפשר לשלוח פוש לתלמיד: כל הטלפונים (האפליקציה) וכל דפדפן שהפעיל התראות (WebPush). */
function pushTargets(uid, student) {
    const targets = phoneTargets(`Students/${uid}`, student);
    for (const [id, entry] of Object.entries((student && student.WebPush) || {})) {
        if (entry && typeof entry.Token === "string") targets.push({ token: entry.Token, path: `Students/${uid}/WebPush/${id}` });
    }
    return uniqueTargets(targets);
}

/** מוחק מהמסד (ומהרשומה שבזיכרון) טוקנים שכבר לא תקפים. */
async function removeDeadTargets(record, dead) {
    if (!Object.keys(dead).length) return;
    await admin.database().ref().update(dead);
    for (const path of Object.keys(dead)) {
        if (path.endsWith("/FcmToken")) record.FcmToken = null;
        for (const key of ["Devices", "WebPush"]) {
            const id = path.split(`/${key}/`)[1];
            if (id && record[key]) delete record[key][id];
        }
    }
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
            if (DEAD_TOKEN.has(code)) dead[targets[i].path] = null;
        });
        await removeDeadTargets(student, dead);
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
 * התראה למורה: פוש לכל טלפון שנכנס ממנו (/TeacherDevice, נשמר בכניסה לאפליקציה) + מייל.
 * פוש שנכשל לא מכשיל את הפעולה - המייל נשלח בכל מקרה.
 */
async function notifyTeacher({ title, body, emailBody }) {
    try {
        const record = (await admin.database().ref("TeacherDevice").once("value")).val() || {};
        const targets = uniqueTargets(phoneTargets("TeacherDevice", record));
        if (targets.length) {
            try {
                const res = await admin.messaging().sendEachForMulticast({
                    tokens: targets.map(t => t.token),
                    notification: { title, body },
                    android: { priority: "high", notification: { channelId: "default_channel", sound: "default" } }
                });
                const dead = {};
                res.responses.forEach((r, i) => {
                    if (r.success) return;
                    const code = r.error && r.error.code;
                    console.error(`Teacher push "${title}" failed:`, code || (r.error && r.error.message));
                    if (DEAD_TOKEN.has(code)) dead[targets[i].path] = null;
                });
                await removeDeadTargets(record, dead);
            } catch (e) {
                console.error(`Teacher push "${title}" failed:`, e.code || e.message);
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

module.exports = { _internal: { phoneTargets, uniqueTargets, pushTargets }, SITE_URL, logInbox, HEBREW_DAYS, formatDateHe, findStudentByEmail, sendPush, hasPushTarget, queueEmail, notifyStudent, notifyTeacher, studentEmail, whose };

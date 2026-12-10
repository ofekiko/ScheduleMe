// ==========================================
// תחזוקה: גיבוי יומי של המסד + סיכום שגיאות מהאפליקציה ומהשרת
// ==========================================

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const { google } = require("googleapis");
const scheduling = require("./scheduling");
const notify = require("./notify");

const BACKUP_PREFIX = "Backups/";
const BACKUP_KEEP_DAYS = 30;
const ERRORS_KEEP_DAYS = 30;

/** הגיבויים שצריך למחוק (ישנים מ-keepDays). names = שמות הקבצים ב-Storage. */
function oldBackups(names, today, keepDays = BACKUP_KEEP_DAYS) {
    const cutoff = scheduling.addDays(today, -keepDays);
    return names.filter(name => {
        const m = /^Backups\/(\d{4}-\d{2}-\d{2})\.json$/.exec(name);
        return m && m[1] < cutoff;
    });
}

/**
 * גיבוי יומי (03:00): כל המסד כקובץ JSON ב-Storage (Backups/YYYY-MM-DD.json), 30 יום אחורה.
 * חוקי Storage חוסמים את התיקייה לגמרי (רק השרת ניגש אליה).
 * שחזור: מורידים את הקובץ מ-Firebase Console ← Storage, ומייבאים ב-Realtime Database ← ⋮ ← Import JSON.
 */
const CANCEL_LOG_KEEP_DAYS = 365;

exports.dailyBackup = regional.runWith({ memory: "512MB", timeoutSeconds: 300 })
    .pubsub.schedule("every day 03:00").timeZone("Asia/Jerusalem").onRun(async () => {
        const today = scheduling.israelNow().date;
        const data = (await admin.database().ref("/").once("value")).val() || {};
        // לא מגבים דברים זמניים
        delete data.EmailQueue;
        delete data.BookingLocks;
        delete data.SentReminders;

        const bucket = scheduling.bucket();
        const json = JSON.stringify(data);
        await bucket.file(`${BACKUP_PREFIX}${today}.json`).save(json, { contentType: "application/json", resumable: false });

        const [files] = await bucket.getFiles({ prefix: BACKUP_PREFIX });
        const toDelete = oldBackups(files.map(f => f.name), today);
        await Promise.all(toDelete.map(name => bucket.file(name).delete().catch(() => {})));

        console.log(`Backup ${today}: ${Math.round(json.length / 1024)} KB, removed ${toDelete.length} old`);

        // רישום ביטולים: נשמר שנה (להשוואה בסיכום החודשי), אחר כך נמחק - כמו שכתוב במדיניות הפרטיות
        const cutoff = scheduling.addDays(today, -CANCEL_LOG_KEEP_DAYS);
        const oldCancels = (await admin.database().ref("CancelLog").orderByChild("Date").endAt(cutoff).once("value")).val() || {};
        const drop = Object.fromEntries(Object.keys(oldCancels).filter(k => oldCancels[k].Date < cutoff).map(k => [k, null]));
        if (Object.keys(drop).length) await admin.database().ref("CancelLog").update(drop);
        return null;
    });

/** שורה לכל מקום שהייתה בו שגיאה (הכי הרבה קודם), עם ההודעה האחרונה. withDevice = פרטי המכשיר (שגיאות מהאפליקציה). */
function groupErrors(errors, withDevice) {
    const byWhere = {};
    for (const e of errors) {
        const key = e.Where || "?";
        (byWhere[key] = byWhere[key] || []).push(e);
    }
    return Object.entries(byWhere)
        .sort((a, b) => b[1].length - a[1].length)
        .map(([where, list]) => {
            const last = list[list.length - 1];
            const device = withDevice ? ` (${last.Platform || "?"}, גרסה ${last.Version || "?"})` : "";
            return `• ${where} - ${list.length} פעמים${device}\n  ${String(last.Message || "").split("\n")[0].slice(0, 300)}`;
        });
}

/**
 * טקסט המייל עם סיכום השגיאות.
 * errors = מהאפליקציה [{ At, Where, Message, Platform, Version }]; server = מהשרת [{ At, Where, Message }].
 */
function errorDigest(errors, server = []) {
    const lines = ["ב-24 השעות האחרונות:", ""];
    if (errors.length) {
        lines.push(`באפליקציה - ${errors.length} שגיאות:`, ...groupErrors(errors, true), "",
            "הפרטים המלאים: Firebase Console ← Realtime Database ← ClientErrors (נמחקים אחרי 30 יום).", "");
    }
    if (server.length) {
        lines.push(`בשרת - ${server.length} שגיאות:`, ...groupErrors(server, false), "",
            "הפרטים המלאים: Firebase Console ← Functions ← Logs.");
    }
    return lines.join("\n").trimEnd();
}

/** שגיאות מהשרת (console.error בפונקציות) מאז since (מילישניות), מ-Cloud Logging. אם אין גישה - רשימה ריקה. */
async function serverErrors(since) {
    try {
        const auth = new google.auth.GoogleAuth({ scopes: ["https://www.googleapis.com/auth/logging.read"] });
        const logging = google.logging({ version: "v2", auth });
        const project = process.env.GCLOUD_PROJECT || admin.app().options.projectId;
        const res = await logging.entries.list({
            requestBody: {
                resourceNames: [`projects/${project}`],
                filter: `resource.type="cloud_function" severity>=ERROR timestamp>="${new Date(since).toISOString()}"`,
                orderBy: "timestamp asc",
                pageSize: 500
            }
        });
        return (res.data.entries || []).map(e => ({
            At: Date.parse(e.timestamp),
            Where: (e.resource && e.resource.labels && e.resource.labels.function_name) || "?",
            Message: e.textPayload || JSON.stringify(e.jsonPayload || {})
        }));
    } catch (e) {
        console.warn("serverErrors: can't read logs:", e.message);
        return [];
    }
}

/** כל בוקר (08:00): אם היו שגיאות באפליקציה או בשרת ביממה האחרונה - מייל סיכום למורה. ומנקה שגיאות ישנות. */
exports.dailyErrorDigest = regional.pubsub.schedule("every day 08:00").timeZone("Asia/Jerusalem").onRun(async () => {
    const db = admin.database();
    const since = Date.now() - 24 * 60 * 60 * 1000;
    const recent = Object.values((await db.ref("ClientErrors").orderByChild("At").startAt(since).once("value")).val() || {});
    const server = await serverErrors(since);
    const total = recent.length + server.length;
    if (total) {
        await notify.queueEmail({ subject: `${total} שגיאות ביממה האחרונה`, body: errorDigest(recent, server) });
    }

    const old = (await db.ref("ClientErrors").orderByChild("At").endAt(Date.now() - ERRORS_KEEP_DAYS * 86400000).once("value")).val() || {};
    const cleanup = {};
    Object.keys(old).forEach(key => { cleanup[key] = null; });
    if (Object.keys(cleanup).length) await db.ref("ClientErrors").update(cleanup);
    return null;
});

exports._internal = { oldBackups, errorDigest, serverErrors };

// ==========================================
// תחזוקה: גיבוי יומי של המסד + סיכום שגיאות מהאפליקציה
// ==========================================

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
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
        return null;
    });

/** טקסט המייל עם סיכום השגיאות. errors = [{ At, Where, Message, Platform, Version }]. */
function errorDigest(errors) {
    const byWhere = {};
    for (const e of errors) {
        const key = e.Where || "?";
        (byWhere[key] = byWhere[key] || []).push(e);
    }
    const sections = Object.entries(byWhere)
        .sort((a, b) => b[1].length - a[1].length)
        .map(([where, list]) => {
            const last = list[list.length - 1];
            return `• ${where} - ${list.length} פעמים (${last.Platform || "?"}, גרסה ${last.Version || "?"})\n  ${String(last.Message || "").split("\n")[0].slice(0, 300)}`;
        });
    return [
        `ב-24 השעות האחרונות היו ${errors.length} שגיאות באפליקציה:`,
        "",
        ...sections,
        "",
        "הפרטים המלאים נמצאים ב-Firebase Console ← Realtime Database ← ClientErrors (נמחקים אחרי 30 יום)."
    ].join("\n");
}

/** כל בוקר (08:00): אם היו שגיאות מהאפליקציה ביממה האחרונה - מייל סיכום למורה. ומנקה שגיאות ישנות. */
exports.dailyErrorDigest = regional.pubsub.schedule("every day 08:00").timeZone("Asia/Jerusalem").onRun(async () => {
    const db = admin.database();
    const since = Date.now() - 24 * 60 * 60 * 1000;
    const recent = Object.values((await db.ref("ClientErrors").orderByChild("At").startAt(since).once("value")).val() || {});
    if (recent.length) {
        await notify.queueEmail({ subject: `⚠️ ${recent.length} שגיאות באפליקציה ביממה האחרונה`, body: errorDigest(recent) });
    }

    const old = (await db.ref("ClientErrors").orderByChild("At").endAt(Date.now() - ERRORS_KEEP_DAYS * 86400000).once("value")).val() || {};
    const cleanup = {};
    Object.keys(old).forEach(key => { cleanup[key] = null; });
    if (Object.keys(cleanup).length) await db.ref("ClientErrors").update(cleanup);
    return null;
});

exports._internal = { oldBackups, errorDigest };

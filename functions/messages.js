// ==========================================
// הודעות: הודעות של המורה לכל התלמידים + היסטוריית ההתראות של כל תלמיד
// ==========================================
// /Broadcasts/{id}: { Text, At } - המורה כותב ומוחק ישירות (החוקים מתירים רק לו); כל משתמש מחובר קורא.
//   כשנוספת הודעה - כל תלמיד מקבל פוש, ומי שאין לו התראות (או כיבה אותן) מקבל מייל.
// /Inbox/{uid}/{id}: { Title, Body, At } - כל התראה שנשלחה לתלמיד (notify.sendPush רושם אותה). רק השרת כותב.
// /DirectMessages/{id}: { Text, At, To: { uid: שם } } - הודעה של המורה לתלמידים מסוימים. רק המורה קורא וכותב.
//   כשנוספת - כל נמען מקבל אותה ב-/Inbox/{uid}/{id} (אותו מפתח) + פוש או מייל. כשנמחקת - נמחקת גם אצלם.
// /Students/{uid}/MessagesSeenAt - מתי התלמיד פתח את "הודעות" בפעם האחרונה (בשביל הנקודה האדומה).
// הודעות והתראות ישנות מחודש נמחקות בניקוי היומי.

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");
const notify = require("./notify");

const KEEP_DAYS = 31;
const MAX_TEXT = 1000;

/** נשלח לכל התלמידים כשהמורה מוסיף הודעה. */
exports.onBroadcastCreated = regional.database.ref("/Broadcasts/{id}").onCreate(async snap => {
    const msg = snap.val() || {};
    const text = String(msg.Text || "").trim().slice(0, MAX_TEXT);
    if (!text) return null;
    const students = (await admin.database().ref("Students").once("value")).val() || {};
    const title = "הודעה חדשה מאופק";
    let pushed = 0, emailed = 0;
    await Promise.all(Object.entries(students).map(async ([uid, student]) => {
        if (!student || !student.Email) return;
        try {
            const sent = await notify.sendPush(uid, student, title, text, { log: false, link: "/#/messages" });
            if (sent) { pushed++; return; }
            if (student.WantsEmails === false) return;
            await notify.queueEmail({
                to: student.Email,
                subject: title,
                body: notify.studentEmail(student.FullName || "", [text, "", `אפשר לראות את כל ההודעות באפליקציה או באתר: ${notify.SITE_URL}`])
            });
            emailed++;
        } catch (e) {
            console.error(`Broadcast to ${student.Email} failed:`, e);
        }
    }));
    console.log(`Broadcast ${snap.key}: push ${pushed}, email ${emailed}`);
    return null;
});

const DIRECT_TITLE = "הודעה מאופק";

/** הודעה לתלמידים מסוימים: נכנסת ל"הודעות" של כל נמען, עם פוש (או מייל למי שאין לו התראות). */
exports.onDirectMessageCreated = regional.database.ref("/DirectMessages/{id}").onCreate(async (snap, context) => {
    const msg = snap.val() || {};
    const text = String(msg.Text || "").trim().slice(0, MAX_TEXT);
    const uids = Object.keys(msg.To || {});
    if (!text || !uids.length) return null;
    const db = admin.database();
    const id = context.params.id;
    const at = msg.At || Date.now();
    let pushed = 0, emailed = 0;
    await Promise.all(uids.map(async uid => {
        const student = (await db.ref(`Students/${uid}`).once("value")).val();
        if (!student || !student.Email) return;
        try {
            await db.ref(`Inbox/${uid}/${id}`).set({ Title: DIRECT_TITLE, Body: text, At: at });
            const sent = await notify.sendPush(uid, student, DIRECT_TITLE, text, { log: false, link: "/#/messages" });
            if (sent) { pushed++; return; }
            if (student.WantsEmails === false) return;
            await notify.queueEmail({
                to: student.Email,
                subject: DIRECT_TITLE,
                body: notify.studentEmail(student.FullName || "", [text, "", `אפשר לראות את כל ההודעות באפליקציה או באתר: ${notify.SITE_URL}`])
            });
            emailed++;
        } catch (e) {
            console.error(`Direct message to ${student.Email} failed:`, e);
        }
    }));
    console.log(`Direct message ${id} to ${uids.length}: push ${pushed}, email ${emailed}`);
    return null;
});

/** המורה מחק הודעה לתלמידים מסוימים: נמחקת גם ב"הודעות" של כל נמען. */
exports.onDirectMessageDeleted = regional.database.ref("/DirectMessages/{id}").onDelete(async (snap, context) => {
    const uids = Object.keys((snap.val() || {}).To || {});
    if (!uids.length) return null;
    const updates = {};
    for (const uid of uids) updates[`Inbox/${uid}/${context.params.id}`] = null;
    await admin.database().ref().update(updates);
    return null;
});

/** ניקוי יומי: הודעות והתראות ישנות מ-KEEP_DAYS. */
async function cleanupMessages(now = Date.now()) {
    const cutoff = now - KEEP_DAYS * 24 * 60 * 60 * 1000;
    const db = admin.database();
    const updates = {};
    const broadcasts = (await db.ref("Broadcasts").once("value")).val() || {};
    for (const [id, m] of Object.entries(broadcasts)) if (!m || !(m.At >= cutoff)) updates[`Broadcasts/${id}`] = null;
    const direct = (await db.ref("DirectMessages").once("value")).val() || {};
    for (const [id, m] of Object.entries(direct)) if (!m || !(m.At >= cutoff)) updates[`DirectMessages/${id}`] = null;
    const inbox = (await db.ref("Inbox").once("value")).val() || {};
    for (const [uid, items] of Object.entries(inbox)) {
        for (const [id, m] of Object.entries(items || {})) if (!m || !(m.At >= cutoff)) updates[`Inbox/${uid}/${id}`] = null;
    }
    if (Object.keys(updates).length) await db.ref().update(updates);
    return Object.keys(updates).length;
}

exports.cleanupMessages = cleanupMessages;
exports.KEEP_DAYS = KEEP_DAYS;

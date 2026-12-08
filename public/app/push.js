// ==========================================
// התראות פוש באתר (אותן התראות שהאפליקציה מקבלת: תזכורות, ביטולים, מקום שהתפנה).
// כל דפדפן שהתלמיד אישר בו התראות שומר טוקן ב-/Students/{uid}/WebPush/{id},
// והשרת (notify.sendPush) שולח לכל הטוקנים + לאפליקציה.
// באייפון: רק אחרי "הוספה למסך הבית" (iOS 16.4 ומעלה) - Safari רגיל לא תומך.
// ==========================================
import { app, auth, savePushToken, removePushToken, logClientError } from "./firebase.js";
import { h, icon, alertBox, toast } from "./ui.js";

const SDK = "https://www.gstatic.com/firebasejs/10.12.2/firebase-messaging.js";
const DISMISS_KEY = "pushBannerDismissed";
const tokenKey = uid => `pushTokenId:${uid}`;

const isIos = () => /iphone|ipad|ipod/i.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
const isStandalone = () => window.matchMedia("(display-mode: standalone)").matches || navigator.standalone === true;
const browserSupports = () => "serviceWorker" in navigator && "PushManager" in window && "Notification" in window;

/** מחכה שה-service worker יהיה פעיל: בפעם הראשונה הוא עוד בהתקנה, ובקשת טוקן לפני זה נכשלת. */
function whenActive(registration) {
    if (registration.active) return Promise.resolve(registration);
    const worker = registration.installing || registration.waiting;
    return new Promise((resolve, reject) => {
        const timer = setTimeout(() => reject(new Error("service worker did not activate")), 15000);
        worker?.addEventListener("statechange", () => {
            if (worker.state === "activated") { clearTimeout(timer); resolve(registration); }
        });
        if (!worker) navigator.serviceWorker.ready.then(r => { clearTimeout(timer); resolve(r); });
    });
}

let messagingPromise = null;
/** הספרייה של פיירבייס נטענת רק כשצריך (ורק בדפדפן שתומך). כישלון לא נשמר - בפעם הבאה מנסים שוב. */
function messaging() {
    messagingPromise ??= (async () => {
        const m = await import(SDK);
        if (!(await m.isSupported())) return null;
        const registration = await whenActive(await navigator.serviceWorker.register("/firebase-messaging-sw.js"));
        return { m, messaging: m.getMessaging(app), registration };
    })().catch(e => { console.warn("push unavailable", e); messagingPromise = null; throw e; });
    return messagingPromise;
}

/** שגיאה בהפעלת התראות נשמרת ב-/ClientErrors (המורה רואה בסיכום היומי), כדי שאפשר יהיה לדעת מה קרה. */
function reportPushError(where, e) {
    const message = String((e && (e.code || e.message)) || e).slice(0, 1000);
    logClientError(`web.${where}`, `${message} | ${navigator.userAgent}`);
}

/**
 * מה המצב בדפדפן הזה:
 * "on" - מאושר ונשמר, "off" - עוד לא ביקשנו, "denied" - נחסם בדפדפן,
 * "ios-install" - אייפון בלי הוספה למסך הבית, "unsupported" - דפדפן שלא תומך.
 */
export function pushState() {
    if (isIos() && !isStandalone()) return "ios-install";
    if (!browserSupports()) return "unsupported";
    if (Notification.permission === "denied") return "denied";
    // אישרו פעם אחת בדפדפן הזה = פעיל (גם אחרי התנתקות והתחברות מחדש - refreshPush רושם את הטוקן בשקט)
    if (Notification.permission === "granted" && auth.currentUser) return "on";
    return "off";
}

/** מזהה קבוע לטוקן (מפתח במסד לא יכול להכיל את כל התווים של טוקן). */
async function idFor(token) {
    const bytes = new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(token)));
    return [...bytes.slice(0, 12)].map(b => b.toString(16).padStart(2, "0")).join("");
}

async function register() {
    const ctx = await messaging();
    if (!ctx) return false;
    const ask = () => ctx.m.getToken(ctx.messaging, { serviceWorkerRegistration: ctx.registration });
    let token;
    try {
        token = await ask();
    } catch (e) {
        // הפעם הראשונה בדפדפן לפעמים נכשלת (ההרשמה לשירות ההתראות עוד לא הסתיימה) - ניסיון נוסף אחרי רגע
        await new Promise(r => setTimeout(r, 1500));
        token = await ask();
    }
    if (!token) return false;
    const uid = auth.currentUser.uid;
    const id = await idFor(token);
    const old = localStorage.getItem(tokenKey(uid));
    if (old && old !== id) await removePushToken(uid, old).catch(() => {});
    await savePushToken(uid, id, { Token: token, At: Date.now(), Device: deviceName() });
    localStorage.setItem(tokenKey(uid), id);
    return true;
}

function deviceName() {
    const ua = navigator.userAgent;
    const os = /android/i.test(ua) ? "Android" : isIos() ? "iPhone" : /windows/i.test(ua) ? "Windows" : /mac/i.test(ua) ? "Mac" : "אחר";
    const browser = /edg\//i.test(ua) ? "Edge" : /chrome|crios/i.test(ua) ? "Chrome" : /firefox|fxios/i.test(ua) ? "Firefox" : /safari/i.test(ua) ? "Safari" : "דפדפן";
    return `${browser} · ${os}`;
}

let enabling = null;
/**
 * לחיצה על "הפעלת התראות": בקשת הרשאה מהדפדפן ושמירת הטוקן. מחזיר true אם הצליח.
 * לחיצות נוספות בזמן שזה רץ מחכות לאותה פעולה (ולא מפעילות שוב - אחרת "ההתראות הופעלו" קופץ כמה פעמים).
 */
export function enablePush() {
    enabling ??= doEnablePush().finally(() => { enabling = null; });
    return enabling;
}

async function doEnablePush() {
    const state = pushState();
    if (state === "ios-install") { await iosHelp(); return false; }
    if (state === "unsupported") { await alertBox("הדפדפן לא תומך", "הדפדפן הזה לא תומך בהתראות. אפשר לנסות ב-Chrome, או להמשיך לקבל עדכונים במייל."); return false; }
    if (state === "denied") { await alertBox("ההתראות חסומות", "חסמת התראות מהאתר בדפדפן הזה. כדי לפתוח: לחיצה על סמל המנעול ליד הכתובת ← הרשאות ← התראות ← אישור."); return false; }
    const permission = await Notification.requestPermission();
    if (permission !== "granted") return false;
    try {
        if (!(await register())) throw new Error("no token");
        toast("ההתראות הופעלו");
        return true;
    } catch (e) {
        console.warn("enablePush", e);
        reportPushError("enablePush", e);
        await alertBox("לא הצלחנו להפעיל", "משהו השתבש בהפעלת ההתראות. נסו שוב בעוד כמה שניות.");
        return false;
    }
}

/** אחרי התחברות: אם כבר אישרו - מרעננים את הטוקן בשקט (טוקנים מתחלפים מדי פעם), ומציגים הודעות כשהאתר פתוח. */
export async function refreshPush() {
    if (!browserSupports() || Notification.permission !== "granted" || !auth.currentUser) return;
    try {
        await register();
        const ctx = await messaging();
        ctx?.m.onMessage(ctx.messaging, payload => {
            const n = payload.notification || {};
            toast([n.title, n.body].filter(Boolean).join(" - "));
        });
    } catch (e) { console.warn("refreshPush", e); }
}

/**
 * ביציאה מהחשבון: הדפדפן הזה מפסיק לקבל את ההתראות של התלמיד
 * (חשוב במחשב משותף - שהתלמיד הבא לא יקבל התראות של הקודם).
 */
export async function forgetPush() {
    const uid = auth.currentUser?.uid;
    if (!uid) return;
    const id = localStorage.getItem(tokenKey(uid));
    if (!id) return;
    localStorage.removeItem(tokenKey(uid));
    await removePushToken(uid, id).catch(() => {});
    const ctx = messagingPromise && await messagingPromise.catch(() => null);
    if (ctx) await ctx.m.deleteToken(ctx.messaging).catch(() => {});
}

function iosHelp() {
    return alertBox("התראות באייפון",
        "באייפון אפשר לקבל התראות רק מהאתר שנוסף למסך הבית:\n\n" +
        "1. לוחצים על כפתור השיתוף (ריבוע עם חץ למעלה) למטה ב-Safari\n" +
        "2. בוחרים \"הוספה למסך הבית\"\n" +
        "3. פותחים את ScheduleMe מהמסך הבית ולוחצים שוב על \"הפעלת התראות\"");
}

/** בזמן ההפעלה הכפתור מושבת וכתוב עליו "מפעיל..." - שיהיה ברור שמשהו קורה. */
async function busyClick(button, fn) {
    if (button.disabled) return;
    const label = button.textContent;
    button.disabled = true;
    button.textContent = "מפעיל...";
    try { await fn(); }
    finally { button.disabled = false; button.textContent = label; }
}

/** הבאנר בראש היומן: מוצג עד שמפעילים או סוגרים אותו (ולא כשאי אפשר בכלל). */
export function pushBanner() {
    const state = pushState();
    if (state === "on" || state === "unsupported" || state === "denied" || localStorage.getItem(DISMISS_KEY)) return null;
    const el = h("div", { class: "push-banner" },
        h("span", { class: "push-icon" }, icon("notifications_active")),
        h("div", { class: "push-text" },
            h("b", {}, "רוצה תזכורות לשיעורים?"),
            h("span", {}, "נשלח התראה יום לפני, ואם שיעור בוטל או שהתפנה מקום שחיכית לו.")),
        h("button", { class: "push-on", onclick: e => busyClick(e.currentTarget, async () => { if (await enablePush()) el.remove(); }) }, "הפעלה"),
        h("button", { class: "push-x", "aria-label": "סגירה", onclick: () => { localStorage.setItem(DISMISS_KEY, "1"); el.remove(); } }, icon("close")));
    return el;
}

/** שורה בפרטים שלי: מצב ההתראות בדפדפן הזה, עם כפתור הפעלה. */
export function pushRow() {
    const status = h("span", { class: "push-status" });
    const btn = h("button", { class: "btn primary small" }, "הפעלה");
    const paint = () => {
        const s = pushState();
        status.textContent = { on: "פעילות בדפדפן הזה", off: "לא פעילות בדפדפן הזה", denied: "חסומות בדפדפן", "ios-install": "דורש הוספה למסך הבית", unsupported: "הדפדפן לא תומך" }[s];
        btn.style.display = s === "on" || s === "unsupported" ? "none" : "";
    };
    btn.addEventListener("click", () => busyClick(btn, async () => { await enablePush(); paint(); }));
    paint();
    return h("div", { class: "switch-row" }, h("span", {}, "התראות בדפדפן", h("br"), status), btn);
}

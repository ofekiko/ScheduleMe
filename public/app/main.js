// ==========================================
// ScheduleMe בדפדפן - לתלמידים ולהורים (אייפון, או כל מי שמעדיף בלי להתקין). המורה משתמש באפליקציית האנדרואיד,
// ובדפדפן רואה רק את דפי העבודה (כדי לפתוח אותם בשיעור, מכל מחשב).
// ניווט לפי ה-hash: #/home, #/calendar, #/lessons, #/messages, #/details, #/login, #/register
// פרופיל, הודעות, צור קשר והתנתקות - בתפריט הצד (☰ בראש כל מסך, menu.js)
// ==========================================
import { auth, onAuthStateChanged, signOut, login, register, resetPassword, loadProfile, saveProfile, TEACHER_EMAIL } from "./firebase.js";
import { h, icon, alertBox, confirmBox, dismissAll, spinner, withEye, busy } from "./ui.js";
import { state, GRADES, UNITS } from "./state.js";
import { renderCalendar, refreshCalendar } from "./calendar.js";
import { watchSchedule } from "./firebase.js";
import { renderLessons } from "./lessons.js";
import { renderDetails, kidsEditor } from "./profile.js";
import { renderHome } from "./home.js";
import { renderWorksheets, worksheetsTitle, resetWorksheets } from "./worksheets.js";
import { renderMessages, menuButton } from "./menu.js";
import { refreshPush } from "./push.js";

const root = document.getElementById("app");

const TABS = [
    { route: "home", title: "בית", icon: "home" },
    { route: "calendar", title: "קביעת שיעור", icon: "calendar_month" },
    { route: "lessons", title: "לוח שיעורים", icon: "list_alt" },
    { route: "worksheets", get title() { return worksheetsTitle(); }, icon: "folder_open" }
];

export const go = route => { location.hash = `#/${route}`; };
let lastTabIndex = -1; // הטאב האחרון שהוצג (לכיוון האנימציה)
const currentRoute = () => (location.hash.replace(/^#\/?/, "").split("?")[0]) || "home";

/**
 * החלקה הצידה עוברת בין הטאבים (כמו באפליקציה), חוץ מביומן - שם היא מחליפה ימים.
 * בעברית הבא משמאל: האצבע זזה ימינה = הטאב הבא.
 */
function tabSwipe() {
    let sx = null, sy = 0, st = 0, skip = false;
    const scrollsSideways = el => {
        for (; el && el !== document.body; el = el.parentElement) {
            const o = getComputedStyle(el).overflowX;
            if ((o === "auto" || o === "scroll") && el.scrollWidth > el.clientWidth + 2) return true;
        }
        return false;
    };
    document.addEventListener("touchstart", e => {
        const r = currentRoute(), i = TABS.findIndex(t => t.route === r);
        skip = e.touches.length > 1 || !state.user || state.teacher || i < 0 || r === "calendar" ||
            !!document.querySelector(".overlay.show, .guide-sheet") ||
            !!e.target.closest("input, textarea, select, [contenteditable]") || scrollsSideways(e.target);
        const t = e.touches[0];
        sx = t.clientX; sy = t.clientY; st = Date.now();
    }, { passive: true });
    document.addEventListener("touchend", e => {
        if (skip || sx === null || e.touches.length) return;
        const t = e.changedTouches[0], dx = t.clientX - sx, dy = t.clientY - sy;
        sx = null;
        if (Math.abs(dx) < 70 || Math.abs(dx) < 1.8 * Math.abs(dy) || Date.now() - st > 700) return;
        const i = TABS.findIndex(x => x.route === currentRoute()), next = TABS[i + (dx > 0 ? 1 : -1)];
        if (next) go(next.route);
    }, { passive: true });
}
tabSwipe();

/**
 * מסך עם סרגל עליון (☰ או חזרה, כותרת באמצע) וסרגל טאבים למטה.
 * header - סרגל נוסף מתחת לעליון (ביומן: החודש והימים).
 */
/** title: טקסט, או אלמנט (ביומן - כפתור החודש). end: מה שבצד השמאלי של הסרגל (ביומן - "היום"). */
export function screen(title, content, { back = null, tab = null, header = null, end = null } = {}) {
    const bar = h("header", { class: "topbar" },
        back ? h("button", { class: "back", "aria-label": "חזרה", onclick: back }, icon("arrow_forward")) : (state.user && !state.teacher ? menuButton() : h("span")),
        typeof title === "string" ? h("h1", {}, title) : title,
        // צד שמאל: אייקון הפרופיל (ביומן - "היום" ולידו הפרופיל); במסך עם חזרה - רק מה שהמסך ביקש
        state.teacher ? teacherLogoutButton()
            : state.user && !back ? (end ? h("div", { class: "top-end" }, end, avatarButton()) : avatarButton()) : (end || h("span")));
    const top = header ? h("div", { class: "top-stack" }, bar, header) : bar;
    const tabs = h("nav", { class: "tabs" }, h("div", { class: "tabs-inner" },
        // לחיצה על "דפי עבודה" (גם כשכבר נמצאים שם) חוזרת למסך הפתיחה שלו
        TABS.map(t => h("button", { class: `tab${t.route === tab ? " active" : ""}`, onclick: () => { if (t.route === "worksheets") { resetWorksheets(); if (currentRoute() === t.route) return route(); } go(t.route); } }, icon(t.icon), t.title))));
    // מעבר בין טאבים (בהחלקה או בלחיצה): העמוד נכנס מהצד של הטאב החדש - הבא משמאל, כמו בעברית
    const tabIndex = TABS.findIndex(t => t.route === tab);
    const slide = tabIndex >= 0 && lastTabIndex >= 0 && tabIndex !== lastTabIndex ? (tabIndex > lastTabIndex ? "page-next" : "page-prev") : "";
    if (tabIndex >= 0) lastTabIndex = tabIndex;
    root.replaceChildren(top, h("main", slide ? { class: slide } : {}, content), ...(state.teacher ? [] : [tabs])); // מורה: רק דפי עבודה, בלי טאבים
    const name = typeof title === "string" ? title : tab === "calendar" ? "קביעת שיעור" : "";
    document.title = name && name !== "ScheduleMe" ? `${name} · ScheduleMe` : "ScheduleMe";
    window.scrollTo(0, 0);
}

/** אייקון פרופיל בעיגול (בצד השמאלי של הסרגל העליון) - פותח את הפרופיל. */
function avatarButton() {
    return h("button", { class: "top-avatar", "aria-label": "פרופיל", onclick: () => go("details") }, icon("person"));
}

/** מורה בדפדפן: כפתור התנתקות במקום הפרופיל. */
function teacherLogoutButton() {
    return h("button", { class: "top-avatar", "aria-label": "התנתקות", onclick: async () => { if (await confirmBox("התנתקות", "להתנתק?", "כן, התנתק", "ביטול")) logout(); } }, icon("logout"));
}

async function route() {
    dismissAll(); // מעבר מסך סוגר חלונות פתוחים
    const r = currentRoute();
    if (!state.user) {
        if (r === "register") return renderRegister();
        return renderLogin();
    }
    if (state.teacher) { if (r !== "worksheets") return go("worksheets"); return renderWorksheets(); }
    switch (r) {
        case "lessons": return renderLessons();
        case "notes": go("lessons"); return; // הדף הוסר: קישורים ישנים מגיעים ללוח השיעורים
        case "worksheets": return renderWorksheets();
        case "calendar": return renderCalendar();
        case "messages": return renderMessages();
        case "profile":
        case "details": return renderDetails();
        default: return renderHome();
    }
}
window.addEventListener("hashchange", route);

// ---------------- כניסה ----------------

// מסך טעינה מהלחיצה על "כניסה" עד שהמסך הבא נפתח (או עד חלון שצריך לענות עליו)
let loginBusy = null;
function endLoginBusy() { if (loginBusy) { loginBusy(); loginBusy = null; } }

function renderLogin() {
    const email = h("input", { class: "field-input", type: "email", autocomplete: "email", placeholder: "name@gmail.com", dir: "ltr" });
    const pass = h("input", { class: "field-input", type: "password", autocomplete: "current-password", placeholder: "הסיסמה שלך" });
    const err = h("div", { class: "error" });
    const btn = h("button", { class: "btn primary", type: "submit" }, "כניסה");

    const form = h("form", {
        onsubmit: async e => {
            e.preventDefault();
            err.textContent = "";
            if (!email.value.trim() || !pass.value) { err.textContent = "הכניסו אימייל וסיסמה."; return; }
            btn.disabled = true; btn.textContent = "מתחבר...";
            endLoginBusy(); loginBusy = busy("מתחבר...");
            try {
                await login(email.value, pass.value);
                // onAuthStateChanged ממשיך מכאן
            } catch (ex) {
                err.textContent = /invalid|wrong|not-found|credential/i.test(ex.code || "") ? "האימייל או הסיסמה לא נכונים." :
                    /too-many/i.test(ex.code || "") ? "יותר מדי ניסיונות. נסו שוב בעוד כמה דקות." : "לא הצלחנו להתחבר. בדקו את החיבור ונסו שוב.";
                endLoginBusy();
                btn.disabled = false; btn.textContent = "כניסה";
            }
        }
    },
        h("div", { class: "field" }, h("label", {}, "אימייל"), email),
        h("div", { class: "field" }, h("label", {}, "סיסמה"), withEye(pass)),
        err, btn);

    root.replaceChildren(h("div", { class: "auth" },
        h("div", { class: "logo" }, icon("event_available")),
        h("h1", {}, "ScheduleMe"),
        h("p", { class: "lead" }, "קביעת שיעורים פרטיים עם אופק"),
        form,
        h("button", {
            class: "btn link", onclick: async () => {
                if (!email.value.trim()) { err.textContent = "כתבו את האימייל שלכם למעלה, ואז לחצו שוב."; return; }
                // פיירבייס לא אומר אם יש חשבון עם האימייל (הגנה על החשבונות) - לכן הנוסח "אם קיים"
                try { await resetPassword(email.value); await alertBox("איפוס סיסמה", "אם קיים חשבון עם האימייל הזה, שלחנו אליו קישור לאיפוס. לא הגיע? בדקו בספאם, או שאולי נרשמתם עם אימייל אחר."); }
                catch { err.textContent = "הקישור לא נשלח. בדקו שהאימייל נכתב נכון ונסו שוב."; }
            }
        }, "שכחתי סיסמה"),
        h("div", { class: "divider", style: "margin:14px 0" }),
        h("button", { class: "btn secondary", onclick: () => go("register") }, "אין לך חשבון? להרשמה"),
        h("p", { class: "center", style: "margin-top:22px;font-size:13px" }, h("a", { href: "/privacy/" }, "מדיניות פרטיות"))));
    document.title = "כניסה · ScheduleMe";
}

// ---------------- הרשמה ----------------

/** תאריך העדכון של התקנון שמאשרים בהרשמה (כמו TermsPage.LastUpdated באפליקציה). */
const TERMS_VERSION = "09/12/2026";

function renderRegister() {
    const field = (label, input) => h("div", { class: "field" }, h("label", {}, label), input);
    const input = (attrs = {}) => h("input", { class: "field-input", ...attrs });
    const select = (placeholder, options) => h("select", { class: "field-input" },
        h("option", { value: "" }, placeholder), options.map(o => h("option", { value: o }, o)));

    const parent = h("input", { type: "checkbox" });
    const name = input({ autocomplete: "name", placeholder: "ישראל ישראלי" });
    const phone = input({ type: "tel", autocomplete: "tel", placeholder: "050-1234567", dir: "ltr" });
    const address = input({ autocomplete: "street-address", placeholder: "עיר, רחוב ומספר בית" });
    const email = input({ type: "email", autocomplete: "email", placeholder: "name@gmail.com", dir: "ltr" });
    const grade = select("בחרו כיתה", GRADES);
    const units = select("בחרו יחידות", UNITS);
    const pass = input({ type: "password", autocomplete: "new-password", placeholder: "לפחות 6 תווים" });
    const pass2 = input({ type: "password", autocomplete: "new-password", placeholder: "הקלידו שוב את הסיסמה" });
    const wantsNotif = h("input", { type: "checkbox", checked: true });
    const wantsEmails = h("input", { type: "checkbox", checked: true });
    const kids = kidsEditor({});
    const agree = h("input", { type: "checkbox" });
    const agreeErr = h("div", { class: "error", style: "margin:2px 30px 0 0" });
    agree.addEventListener("change", () => { if (agree.checked) agreeErr.textContent = ""; });
    const nameLabel = h("label", {}, "שם מלא");
    const study = h("div", { class: "row2" }, field("כיתה", grade), field("יחידות", units));
    kids.el.style.display = "none";
    parent.addEventListener("change", () => {
        study.style.display = parent.checked ? "none" : "";
        kids.el.style.display = parent.checked ? "" : "none";
        nameLabel.textContent = parent.checked ? "שם מלא (של ההורה)" : "שם מלא";
        if (parent.checked && kids.count() === 0) kids.add();
    });

    const err = h("div", { class: "error" });
    const btn = h("button", { class: "btn primary", type: "submit" }, "הרשמה");

    const form = h("form", {
        onsubmit: async e => {
            e.preventDefault();
            err.textContent = "";
            const isParent = parent.checked;
            const cleanPhone = phone.value.replace(/[-\s]/g, "");
            if (!name.value.trim() || !phone.value.trim() || !address.value.trim() || !email.value.trim() || !pass.value || !pass2.value ||
                (!isParent && (!grade.value || !units.value))) { err.textContent = "מלאו את כל השדות כדי להמשיך."; return; }
            if (isParent) { const kErr = kids.validate(); if (kErr) { err.textContent = kErr; return; } }
            if (!/^\S+@\S+\.\S+$/.test(email.value.trim())) { err.textContent = "כתובת האימייל אינה תקינה."; return; }
            if (pass.value.length < 6) { err.textContent = "הסיסמה צריכה להכיל לפחות 6 תווים."; return; }
            if (pass.value !== pass2.value) { err.textContent = "הסיסמאות אינן תואמות."; return; }
            if (!/^05\d{8}$/.test(cleanPhone)) { err.textContent = "מספר הטלפון אינו תקין."; return; }
            if (!agree.checked) { agreeErr.textContent = "צריך לאשר את התקנון כדי להירשם"; agree.focus(); return; }

            const profile = {
                FullName: name.value.trim(), Phone: cleanPhone, Address: address.value.trim(),
                WantsNotifications: wantsNotif.checked, WantsEmails: wantsEmails.checked,
                TermsAccepted: TERMS_VERSION
            };
            if (isParent) { profile.IsParent = true; profile.Kids = kids.get(); }
            else { profile.Grade = grade.value; profile.Units = units.value; }

            btn.disabled = true; btn.textContent = "נרשם...";
            registering = true;
            try {
                await register(email.value, pass.value, profile);
                registering = false;
                await alertBox("נרשמת", `ההרשמה הושלמה, ${profile.FullName}.`, "המשך");
                await startSession();
            } catch (ex) {
                err.textContent = /email-already/i.test(ex.code || "") ? "כבר יש חשבון עם האימייל הזה. אפשר להתחבר." :
                    /weak-password/i.test(ex.code || "") ? "הסיסמה חלשה מדי." :
                    /invalid-argument/i.test(ex.code || "") ? ex.message : "ההרשמה נכשלה. בדקו את החיבור ונסו שוב.";
                registering = false;
                btn.disabled = false; btn.textContent = "הרשמה";
            }
        }
    },
        h("div", { class: "card", style: "margin-bottom:12px" },
            h("label", { class: "switch-row" }, h("span", {}, "אני הורה ורוצה לקבוע שיעורים לילדים שלי"), parent)),
        h("div", { class: "field" }, nameLabel, name),
        field("טלפון", phone),
        field("כתובת (לשיעורים בבית)", address),
        field("אימייל", email),
        study,
        kids.el,
        field("סיסמה", withEye(pass)),
        field("אימות סיסמה", withEye(pass2)),
        h("div", { class: "card", style: "margin:4px 0 12px" },
            h("label", { class: "switch-row" }, h("span", {}, "תזכורות והתראות"), wantsNotif),
            h("label", { class: "switch-row" }, h("span", {}, "עדכונים במייל"), wantsEmails)),
        h("label", { class: "agree-row" }, agree,
            h("span", {}, "קראתי ואני מסכים/ה ל", h("a", { href: "/terms/", target: "_blank" }, "תקנון"), " ול",
                h("a", { href: "/privacy/", target: "_blank" }, "מדיניות הפרטיות"))),
        agreeErr,
        err, btn);

    screen("הרשמה", h("div", {}, form, h("button", { class: "btn link", onclick: () => go("login") }, "יש לך חשבון? לכניסה")),
        { back: () => go("login") });
    document.querySelector(".tabs").remove();
}

// ---------------- התחלה ----------------

// אפליקציה מותקנת (מסך הבית) שנפתחה מחדש אחרי שנסגרה: נפתחת על "בית", גם אם היא שמורה עם הכתובת הישנה (/#/calendar).
// לחיצה על התראה פותחת את היומן כרגיל (בקישור יש from=push), וגם רענון של הדף נשאר במקום.
let launchedFresh = (window.matchMedia("(display-mode: standalone)").matches || navigator.standalone === true) &&
    (performance.getEntriesByType("navigation")[0]?.type ?? "navigate") === "navigate" &&
    !location.hash.includes("from=push");

/** אחרי התחברות: טוענים את הפרופיל, ומוודאים שזה חשבון תלמיד. */
async function startSession() {
    root.replaceChildren(spinner());
    const u = auth.currentUser;
    if (!u) { state.user = null; return route(); }
    if ((u.email || "").toLowerCase() === TEACHER_EMAIL) {
        // המורה: רק דפי העבודה (קריאה בלבד; הוספה ועריכה - מהאפליקציה)
        state.teacher = true;
        state.profile = {};
        state.user = u;
        launchedFresh = false;
        if (currentRoute() !== "worksheets") go("worksheets"); else route();
        return;
    }
    // כניסה מהירה: הפרופיל השמור מהכניסה הקודמת פותח מיד, והעדכני נטען ברקע
    const cacheKey = "profile_" + u.uid;
    let cached = null;
    try { cached = JSON.parse(localStorage.getItem(cacheKey) || "null"); } catch { }
    if (cached && cached.TermsAccepted === TERMS_VERSION) {
        state.profile = cached;
        loadProfile().then(p => {
            if (p) { state.profile = p; localStorage.setItem(cacheKey, JSON.stringify(p)); }
            else if (p === null && auth.currentUser) logout(); // החשבון נמחק
        }).catch(() => { });
    } else {
        try {
            state.profile = await loadProfile();
        } catch {
            state.profile = null;
        }
    }
    if (!state.profile) {
        // יכול לקרות לרגע מיד אחרי הרשמה; אם עדיין אין - החשבון לא שלם
        await new Promise(r => setTimeout(r, 800));
        state.profile = await loadProfile().catch(() => null);
    }
    if (!state.profile) {
        await signOut(auth);
        endLoginBusy();
        await alertBox("החשבון לא נמצא", "לא מצאנו פרטי תלמיד לחשבון הזה. נסו להירשם שוב או פנו לאופק.");
        return;
    }
    // חשבון שנרשם לפני התקנון (או לפני העדכון האחרון שלו): מאשרים פעם אחת
    if (state.profile.TermsAccepted !== TERMS_VERSION) {
        endLoginBusy();
        while (!(await confirmBox("התקנון עודכן",
            "כדי להמשיך צריך לאשר את תקנון השימוש. בין השאר: ביטול פחות מ-6 שעות לפני השיעור - 50 ₪, ביטול פחות משעתיים לפני השיעור - 100 ₪, ואם התלמיד לא נמצא כשהמורה מגיע - מחיר מלא.",
            "אני מסכים/ה", "לקריאת התקנון"))) window.open("/terms/", "_blank");
        await saveProfile({ TermsAccepted: TERMS_VERSION }).catch(() => { });
        state.profile.TermsAccepted = TERMS_VERSION;
    }
    try { localStorage.setItem(cacheKey, JSON.stringify(state.profile)); } catch { }
    state.user = u;
    refreshPush(); // ברקע
    startScheduleWatch();
    const openHome = launchedFresh && currentRoute() === "calendar";
    launchedFresh = false;
    if (openHome || ["login", "register", ""].includes(currentRoute())) go("home");
    else route();
}

// ---------------- היומן מתעדכן לבד ----------------
let stopScheduleWatch = null, scheduleTimer = null;

/** שינוי ביומן (גם מטלפון או ממחשב אחר): מרעננים את המסך הפתוח - אבל לא כשחלון פתוח (באמצע קביעה). */
function startScheduleWatch() {
    if (stopScheduleWatch) return;
    stopScheduleWatch = watchSchedule(() => {
        clearTimeout(scheduleTimer);
        scheduleTimer = setTimeout(() => {
            if (!state.user || document.querySelector(".overlay")) return;
            const r = currentRoute();
            if (r === "calendar") refreshCalendar();
            else if (r === "home" || r === "") renderHome();
            else if (r === "lessons") renderLessons();
        }, 1200);
    });
}

export async function logout() {
    if (stopScheduleWatch) { stopScheduleWatch(); stopScheduleWatch = null; }
    // ההתראות ממשיכות להגיע גם אחרי התנתקות (כמו באפליקציה), לכן לא מוחקים את הטוקן
    const uid = auth.currentUser && auth.currentUser.uid;
    if (uid) { localStorage.removeItem("profile_" + uid); localStorage.removeItem("home_snapshot_" + uid); }
    await signOut(auth);
    state.user = null; state.profile = null; state.teacher = false;
    go("login");
}

// בזמן הרשמה ההתחברות קורית לפני שהפרופיל נשמר - ממתינים לסוף ההרשמה
let registering = false;
let first = true;
onAuthStateChanged(auth, async u => {
    if (registering) return;
    if (u && !state.user) { try { await startSession(); } finally { endLoginBusy(); } }
    else if (!u) { state.user = null; state.profile = null; state.teacher = false; route(); }
    else if (first) route();
    first = false;
});

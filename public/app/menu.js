// ==========================================
// תפריט הצד (☰ בראש כל מסך): הודעות · פרופיל · צור קשר · התקנה במסך הבית · פרטיות ואבטחה · התנתקות
// + מסך "הודעות" והנקודה האדומה של הודעות שלא נקראו
// ==========================================
import { auth, loadMessages, markMessagesSeen, deleteMessage, TEACHER_PHONE } from "./firebase.js";
import { h, icon, confirmBox, sheet, spinner, alertBox } from "./ui.js";
import { state } from "./state.js";
import { screen, go, logout } from "./main.js";

// ---------------- הודעות שלא נקראו ----------------

export const unread = { count: 0, listeners: new Set() };
function setUnread(n) { unread.count = n; unread.listeners.forEach(f => f()); }

export async function refreshUnread() {
    try {
        const { items, seenAt } = await loadMessages();
        setUnread(items.filter(m => m.At > seenAt).length);
    } catch (e) { console.warn("refreshUnread", e); }
}

/** הנקודה האדומה על ☰ - מתעדכנת לבד. */
export function menuButton() {
    const dot = h("span", { class: "menu-dot" });
    const sync = () => { dot.style.display = unread.count > 0 ? "" : "none"; };
    sync();
    unread.listeners.add(sync);
    return h("button", { class: "menu-btn", "aria-label": "תפריט", onclick: openMenu }, icon("menu"), dot);
}

// ---------------- התפריט ----------------

const firstName = n => String(n || "").trim().split(/\s+/)[0] || "";
const isStandalone = () => window.matchMedia("(display-mode: standalone)").matches || navigator.standalone === true;

// מראה: אוטומטי (לפי המכשיר) / בהיר / כהה - נשמר בדפדפן (theme.js)
function appearancePicker() {
    const options = [["light", "בהיר"], ["dark", "כהה"], ["blue1", "כחול 1"], ["blue2", "כחול 2"], ["blue3", "כחול 3"]];
    const classes = ["dark", "blue1", "blue2", "blue3"];
    const effective = () => {
        let p = "auto";
        try { p = localStorage.getItem("appearance") || "auto"; } catch (e) { }
        if (!options.some(o => o[0] === p)) p = window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
        return p;
    };
    // מחיל בעצמו (גם אם theme.js לא נטען, למשל דף ישן שנשאר פתוח)
    const apply = value => {
        if (window.appearance) { window.appearance.set(value); return; }
        try { localStorage.setItem("appearance", value); } catch (e) { }
        classes.forEach(c => document.documentElement.classList.toggle(c, c === value || (c === "blue2" && value === "blue3")));
        document.documentElement.style.colorScheme = value === "dark" ? "dark" : "light";
    };
    const buttons = options.map(([value, text]) => h("button", {
        type: "button", "aria-pressed": String(effective() === value),
        onclick: () => {
            apply(value);
            buttons.forEach((b, i) => { const on = options[i][0] === value; b.classList.toggle("on", on); b.setAttribute("aria-pressed", String(on)); });
        }
    }, text));
    buttons.forEach((b, i) => b.classList.toggle("on", options[i][0] === effective()));
    return h("div", { class: "appearance" },
        h("div", { class: "appearance-label" }, "מראה"),
        h("div", { class: "seg", role: "group", "aria-label": "מראה" }, buttons));
}

export function openMenu() {
    const name = (state.profile && state.profile.FullName) || "";
    const item = (ic, text, onclick, opts = {}) => h("button", { class: `menu-item${opts.danger ? " danger" : ""}`, onclick: () => { close(); onclick(); } },
        icon(ic), h("span", { class: "menu-text" }, text),
        opts.badge ? h("span", { class: "menu-badge" }, opts.badge > 9 ? "9+" : String(opts.badge)) : null);
    const panel = h("nav", { class: "drawer", "aria-label": "תפריט" },
        h("div", { class: "drawer-head" },
            h("div", { class: "drawer-avatar" }, name ? name[0] : icon("person")),
            h("div", {},
                h("div", { class: "drawer-name" }, name ? `שלום, ${firstName(name)}` : "שלום"),
                h("div", { class: "drawer-mail", dir: "ltr" }, auth.currentUser ? auth.currentUser.email : ""))),
        h("div", { class: "drawer-line" }),
        item("forum", "הודעות", () => go("messages"), { badge: unread.count }),
        item("person", "פרופיל", () => go("details")),
        h("div", { class: "drawer-line" }),
        appearancePicker(),
        h("div", { class: "drawer-line" }),
        item("support_agent", "צור קשר", contact),
        isStandalone() ? null : item("install_mobile", "התקנה במסך הבית", installHelp),
        item("gavel", "תקנון", () => window.open("/terms/", "_blank")),
        item("shield", "פרטיות ואבטחה", () => window.open("/privacy/", "_blank")),
        h("div", { class: "drawer-line" }),
        item("logout", "התנתקות", async () => { if (await confirmBox("התנתקות", "להתנתק?", "כן, התנתק", "ביטול")) logout(); }, { danger: true }));
    const shade = h("div", { class: "drawer-shade", onclick: () => close() }, panel);
    panel.addEventListener("click", e => e.stopPropagation());
    const onKey = e => { if (e.key === "Escape") close(); };
    function close() {
        shade.classList.remove("open");
        document.removeEventListener("keydown", onKey);
        setTimeout(() => shade.remove(), 200);
    }
    document.addEventListener("keydown", onKey);
    window.addEventListener("hashchange", close, { once: true });
    document.body.append(shade);
    requestAnimationFrame(() => shade.classList.add("open"));
}

export async function contact() {
    const intl = "972" + TEACHER_PHONE.slice(1);
    const choice = await sheet("צור קשר עם אופק", [
        { text: "הודעת WhatsApp", icon: "chat", value: "wa" },
        { text: `התקשרות (${TEACHER_PHONE})`, icon: "call", value: "call" }], "סגירה");
    if (choice === "wa") window.open(`https://wa.me/${intl}`, "_blank");
    if (choice === "call") location.href = `tel:${TEACHER_PHONE}`;
}

export function whatsApp(text) {
    window.open(`https://wa.me/972${TEACHER_PHONE.slice(1)}${text ? `?text=${encodeURIComponent(text)}` : ""}`, "_blank");
}

function installHelp() {
    const steps = h("div", { style: "font-size:15px" },
        h("p", { style: "margin:0 0 8px;font-weight: 400" }, "באייפון (Safari):"),
        h("ol", { style: "margin:0 0 12px;padding-inline-start:20px" },
            h("li", {}, "לוחצים על כפתור השיתוף ", icon("ios_share"), " בתחתית המסך"),
            h("li", {}, "בוחרים \"הוספה למסך הבית\""),
            h("li", {}, "לוחצים \"הוסף\" - ומעכשיו ScheduleMe נפתח כמו אפליקציה")),
        h("p", { style: "margin:0 0 8px;font-weight: 400" }, "באנדרואיד (Chrome):"),
        h("ol", { style: "margin:0;padding-inline-start:20px" },
            h("li", {}, "לוחצים על התפריט ", icon("more_vert"), " בפינה העליונה"),
            h("li", {}, "בוחרים \"הוספה למסך הבית\" או \"התקנת אפליקציה\"")));
    return sheet("התקנה במסך הבית", [], "הבנתי", steps);
}

// ---------------- מסך הודעות ----------------

const pad = n => String(n).padStart(2, "0");
/** "היום 14:05" / "אתמול 20:00" / "יום שלישי 3/12" (לפי שעון ישראל). */
export function when(at) {
    const fmt = new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Jerusalem", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hour12: false });
    const parts = d => Object.fromEntries(fmt.formatToParts(d).map(p => [p.type, p.value]));
    const t = parts(new Date(at)), now = parts(new Date()), y = parts(new Date(Date.now() - 864e5));
    const day = p => `${p.year}-${p.month}-${p.day}`;
    const time = `${pad(Number(t.hour) % 24)}:${t.minute}`;
    if (day(t) === day(now)) return `היום ${time}`;
    if (day(t) === day(y)) return `אתמול ${time}`;
    const days = ["ראשון", "שני", "שלישי", "רביעי", "חמישי", "שישי", "שבת"];
    const dow = new Date(Date.UTC(+t.year, +t.month - 1, +t.day)).getUTCDay();
    return `יום ${days[dow]} ${+t.day}/${+t.month}`;
}

const iconFor = m => m.FromTeacher ? "campaign" : /בוטל/.test(m.Title) ? "event_busy" : /התפנה/.test(m.Title) ? "event_available" :
    /הועבר/.test(m.Title) ? "swap_horiz" : /נקבע/.test(m.Title) ? "event" : /תזכורת|מחר|היום/.test(m.Title) ? "alarm" : "notifications";

export async function renderMessages() {
    const list = h("div", {}, spinner());
    const clearAll = h("button", { class: "top-text-btn", style: "visibility:hidden", onclick: removeAll }, icon("delete_sweep"), "מחיקת הכל");
    screen("הודעות", list, { back: () => history.length > 1 ? history.back() : go("home"), end: clearAll });
    let items;
    try { items = (await loadMessages()).items; }
    catch (e) { list.replaceChildren(); return alertBox("שגיאה", "לא הצלחנו לטעון את ההודעות."); }
    markMessagesSeen().catch(() => {});
    setUnread(0);
    if (!items.length) {
        list.replaceChildren(h("div", { class: "empty" }, icon("forum"), h("h2", {}, "אין הודעות"), "כאן יופיעו הודעות מאופק, תזכורות לשיעורים ועדכונים."));
        return;
    }
    const empty = () => h("div", { class: "empty" }, icon("forum"), h("h2", {}, "אין הודעות"), "כאן יופיעו הודעות מאופק, תזכורות לשיעורים ועדכונים.");
    clearAll.style.visibility = "visible";
    // "מחיקת הכל": בלי חלון אישור - מוחק את כל ההודעות שמוצגות
    async function removeAll() {
        clearAll.style.visibility = "hidden";
        list.replaceChildren(spinner());
        const results = await Promise.allSettled(items.map(m => deleteMessage(m)));
        if (results.some(r => r.status === "rejected")) { alertBox("שגיאה", "לא הצלחנו למחוק את כל ההודעות."); return renderMessages(); }
        list.replaceChildren(empty());
    }
    list.replaceChildren(...items.map(m => {
        const card = h("div", { class: `card msg${m.FromTeacher ? " teacher" : ""}` },
            h("div", { class: "msg-head" }, icon(iconFor(m)), h("b", {}, m.Title), h("span", { class: "msg-when" }, when(m.At)),
                h("button", { class: "msg-x", "aria-label": "מחיקת ההודעה", onclick: remove }, icon("close"))),
            m.Body ? h("div", { class: "msg-body pre" }, m.Body) : null);
        async function remove() {
            card.classList.add("gone");
            try {
                await deleteMessage(m);
                items.splice(items.indexOf(m), 1);
                setTimeout(() => { card.remove(); if (!list.children.length) { clearAll.style.visibility = "hidden"; list.replaceChildren(empty()); } }, 150);
            } catch (e) {
                card.classList.remove("gone");
                alertBox("שגיאה", "לא הצלחנו למחוק את ההודעה.");
            }
        }
        return card;
    }));
}

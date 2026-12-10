// ==========================================
// תפריט הצד (☰ בראש כל מסך): הודעות · פרופיל · צור קשר · התקנה במסך הבית · פרטיות ואבטחה · התנתקות
// + מסך "הודעות" והנקודה האדומה של הודעות שלא נקראו
// ==========================================
import { auth, loadMessages, markMessagesSeen, deleteMessage, TEACHER_PHONE, api } from "./firebase.js";
import { h, icon, confirmBox, sheet, formSheet, spinner, alertBox, busy } from "./ui.js";
import { state } from "./state.js";
import { screen, go, logout } from "./main.js";
import { showGuide } from "./guide.js";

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
    // auto = לפי המכשיר, blue2 = בהיר, blue3 = כהה (theme.js)
    const options = [["auto", "אוטומטי"], ["blue2", "בהיר"], ["blue3", "כהה"]];
    const effective = () => {
        if (window.appearance) return window.appearance.get();
        let p = "auto";
        try { p = localStorage.getItem("appearance") || "auto"; } catch (e) { }
        return p === "light" || p === "blue1" || p === "test" ? "blue2" : p === "dark" ? "blue3" : options.some(o => o[0] === p) ? p : "auto";
    };
    // מחיל בעצמו (גם אם theme.js לא נטען, למשל דף ישן שנשאר פתוח)
    const apply = value => {
        if (window.appearance) { window.appearance.set(value); return; }
        try { localStorage.setItem("appearance", value); } catch (e) { }
        const dark = value === "blue3" || (value === "auto" && window.matchMedia("(prefers-color-scheme: dark)").matches);
        const root = document.documentElement;
        root.classList.toggle("dark", dark); root.classList.toggle("graphite", dark); root.classList.toggle("blue2", !dark); root.classList.add("flat");
        root.style.colorScheme = dark ? "dark" : "light";
    };
    const buttons = options.map(([value, text]) => h("button", {
        type: "button", "aria-pressed": String(effective() === value),
        onclick: () => {
            if (effective() === value) return;
            // הכפתור קודם (דהייה של 180ms ב-CSS), ואז כל הדף עובר בדהייה בין הצבעים
            buttons.forEach((b, i) => { const on = options[i][0] === value; b.classList.toggle("on", on); b.setAttribute("aria-pressed", String(on)); });
            const still = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
            setTimeout(() => {
                if (document.startViewTransition && !still) document.startViewTransition(() => apply(value));
                else apply(value);
            }, still ? 0 : 160);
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
        item("help", "איך זה עובד", showGuide),
        item("support_agent", "צור קשר", contact),
        item("rate_review", "משוב", feedback),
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

/** משוב: תיבת טקסט ונשלח למורה. ריק - חוזרים לתיבה; שליחה שנכשלה - הטקסט נשאר בתיבה לניסיון נוסף. */
async function feedback() {
    const text = h("textarea", { class: "field-input", rows: "5", maxlength: "2000", placeholder: "כתבו כאן...", style: "width:100%;box-sizing:border-box" });
    for (;;) {
        if (!await formSheet("משוב\nמה אפשר לשפר באפליקציה? כל הערה עוזרת", text, "שליחה", "ביטול", true)) return;
        const value = text.value.trim();
        if (!value) { await alertBox("המשוב ריק", "כתבו משהו לפני השליחה."); continue; }
        const done = busy("שולח...");
        try {
            await api.submitFeedback(value);
            done();
            await alertBox("תודה", "המשוב התקבל. תודה שעזרתם לשפר את האפליקציה.", "סגירה");
            return;
        } catch (e) {
            done();
            if (e.code === "functions/resource-exhausted") { await alertBox("המשוב לא נשלח", e.message, "סגירה"); return; }
            if (!await confirmBox("המשוב לא נשלח", e.message, "לנסות שוב", "סגירה")) return;
        }
    }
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

const iconFor = m => m.FromTeacher || m.Title === "הודעה מאופק" ? "campaign" : /בוטל/.test(m.Title) ? "event_busy" : /התפנה/.test(m.Title) ? "event_available" :
    /הועבר/.test(m.Title) ? "swap_horiz" : /נקבע/.test(m.Title) ? "event" : /תזכורת|מחר|היום/.test(m.Title) ? "alarm" : "notifications";

export async function renderMessages() {
    const list = h("div", {}, spinner());
    // "בחירה": מסמנים הודעות (או "בחירת הכל") ולוחצים "מחיקה"
    const selectBtn = h("button", { class: "top-text-btn", style: "visibility:hidden", onclick: () => setSelecting(!selecting) }, icon("checklist"), "בחירה");
    screen("הודעות", list, { back: () => history.length > 1 ? history.back() : go("home"), end: selectBtn });
    let items;
    try { items = (await loadMessages()).items; }
    catch (e) { list.replaceChildren(); return alertBox("ההודעות לא נטענו", "נסו שוב בעוד רגע."); }
    markMessagesSeen().catch(() => {});
    setUnread(0);
    const empty = () => h("div", { class: "empty" }, icon("forum"), h("h2", {}, "אין הודעות"), "כאן יופיעו הודעות מאופק, תזכורות לשיעורים ועדכונים.");
    if (!items.length) { list.replaceChildren(empty()); return; }
    selectBtn.style.visibility = "visible";

    let selecting = false;
    const chosen = new Set();
    const cards = new Map();
    const allBtn = h("button", { class: "btn secondary", onclick: () => { chosen.size === items.length ? chosen.clear() : items.forEach(m => chosen.add(m)); paint(); } });
    const delBtn = h("button", { class: "btn danger", onclick: removeChosen });
    const bar = h("div", { class: "msg-select-bar", hidden: true }, allBtn, delBtn);

    function paint() {
        list.classList.toggle("selecting", selecting);
        bar.hidden = !selecting;
        selectBtn.replaceChildren(...(selecting ? ["ביטול"] : [icon("checklist"), "בחירה"]));
        for (const [m, card] of cards) card.classList.toggle("chosen", chosen.has(m));
        allBtn.textContent = chosen.size === items.length ? "ביטול הבחירה" : "בחירת הכל";
        delBtn.disabled = chosen.size === 0;
        delBtn.replaceChildren(icon("delete"), chosen.size ? ` מחיקה (${chosen.size})` : " מחיקה");
    }
    function setSelecting(on) { selecting = on; chosen.clear(); paint(); }
    function done() {
        if (!items.length) { selectBtn.style.visibility = "hidden"; bar.hidden = true; list.replaceChildren(empty()); }
    }

    // בלי חלון אישור - מוחק את ההודעות שסומנו
    async function removeChosen() {
        const del = [...chosen];
        if (!del.length) return;
        del.forEach(m => cards.get(m).classList.add("gone"));
        const results = await Promise.allSettled(del.map(m => deleteMessage(m)));
        del.forEach((m, k) => {
            if (results[k].status === "fulfilled") { items.splice(items.indexOf(m), 1); cards.get(m).remove(); cards.delete(m); }
            else cards.get(m).classList.remove("gone");
        });
        if (results.some(r => r.status === "rejected")) alertBox("חלק מההודעות לא נמחקו", "נסו שוב בעוד רגע.");
        setSelecting(false);
        done();
    }

    const cardList = items.map(m => {
        const card = h("div", { class: `card msg${m.FromTeacher ? " teacher" : ""}` },
            h("div", { class: "msg-head" }, h("span", { class: "msg-check" }, icon("check")), icon(iconFor(m)), h("b", {}, m.Title), h("span", { class: "msg-when" }, when(m.At)),
                h("button", { class: "msg-x", "aria-label": "מחיקת ההודעה", onclick: e => { e.stopPropagation(); remove(); } }, icon("close"))),
            m.Body ? h("div", { class: "msg-body pre" }, m.Body) : null);
        card.addEventListener("click", () => { if (!selecting) return; chosen.has(m) ? chosen.delete(m) : chosen.add(m); paint(); });
        cards.set(m, card);
        async function remove() {
            card.classList.add("gone");
            try {
                await deleteMessage(m);
                items.splice(items.indexOf(m), 1);
                setTimeout(() => { card.remove(); cards.delete(m); done(); }, 150);
            } catch (e) {
                card.classList.remove("gone");
                alertBox("ההודעה לא נמחקה", "נסו שוב בעוד רגע.");
            }
        }
        return card;
    });
    list.replaceChildren(...cardList, bar);
    paint();
}

// ==========================================
// רכיבי ממשק משותפים: בניית אלמנטים, אייקונים, חלונות וגיליונות (כמו באפליקציה)
// ==========================================

/** h("div", { class: "x", onclick }, child, "text", ...) */
export function h(tag, attrs, ...children) {
    const el = document.createElement(tag);
    for (const [k, v] of Object.entries(attrs || {})) {
        if (v === null || v === undefined || v === false) continue;
        if (k.startsWith("on") && typeof v === "function") el.addEventListener(k.slice(2), v);
        else if (k === "class") el.className = v;
        else if (k === "html") el.innerHTML = v;
        else el.setAttribute(k, v === true ? "" : v);
    }
    for (const c of children.flat()) {
        if (c === null || c === undefined || c === false) continue;
        el.append(c instanceof Node ? c : document.createTextNode(String(c)));
    }
    return el;
}

/** אייקון מגופן Material Icons (אותו גופן כמו באפליקציה). */
export const icon = (name, cls = "") => h("span", { class: `icon ${cls}`, "aria-hidden": "true" }, name);

// ---------------- שכבת חלונות ----------------

let layer;
function overlay() {
    if (!layer) {
        layer = h("div", { class: "overlay" });
        document.body.append(layer);
    }
    return layer;
}

/** סוגר את החלון הפתוח (אם יש) כאילו בוטל. */
let closeCurrent = null;
export function dismissAll() { if (closeCurrent) closeCurrent(); }

function open(panel, onCancel, isSheet) {
    dismissAll();
    const ov = overlay();
    ov.replaceChildren(panel);
    ov.className = "overlay show" + (isSheet ? " sheet-mode" : "");
    document.body.classList.add("no-scroll");
    const close = () => {
        ov.className = "overlay";
        ov.replaceChildren();
        document.body.classList.remove("no-scroll");
        closeCurrent = null;
    };
    closeCurrent = () => { close(); onCancel(); };
    ov.onclick = e => { if (e.target === ov) closeCurrent(); };
    return close;
}

export function alertBox(title, message, ok = "הבנתי") {
    return new Promise(resolve => {
        let close;
        const panel = h("div", { class: "dialog" },
            h("h3", {}, title),
            message ? h("p", { class: "dialog-msg" }, message) : null,
            h("button", { class: "btn primary", onclick: () => { close(); resolve(); } }, ok));
        close = open(panel, () => resolve(), false);
    });
}

export function confirmBox(title, message, ok = "כן", cancel = "לא", danger = false) {
    return new Promise(resolve => {
        let close;
        const panel = h("div", { class: "dialog" },
            h("h3", {}, title),
            message ? h("p", { class: "dialog-msg" }, message) : null,
            h("div", { class: "btn-row" },
                h("button", { class: `btn ${danger ? "danger" : "primary"}`, onclick: () => { close(); resolve(true); } }, ok),
                h("button", { class: "btn quiet", onclick: () => { close(); resolve(false); } }, cancel)));
        close = open(panel, () => resolve(false), false);
    });
}

export function promptBox(title, message, initial = "", ok = "שמירה", cancel = "ביטול", multiline = true) {
    return new Promise(resolve => {
        let close;
        const input = multiline
            ? h("textarea", { class: "field-input", rows: "4", maxlength: "2000" })
            : h("input", { class: "field-input" });
        input.value = initial || "";
        const panel = h("div", { class: "dialog" },
            h("h3", {}, title),
            message ? h("p", { class: "dialog-msg" }, message) : null,
            h("div", { class: "field" }, input),
            h("div", { class: "btn-row" },
                h("button", { class: "btn primary", onclick: () => { close(); resolve(input.value); } }, ok),
                h("button", { class: "btn quiet", onclick: () => { close(); resolve(null); } }, cancel)));
        close = open(panel, () => resolve(null), false);
        setTimeout(() => input.focus(), 50);
    });
}

/**
 * גיליון מלמטה. options: [{ text, icon?, danger?, value? }].
 * עד 4 אפשרויות קצרות בלי אייקון -> צ'יפים בשורה אחת; אחרת שורות (אייקון בצד, כפתור צבעוני עם טקסט במרכז).
 * מחזיר את value (או text) של מה שנבחר, או null.
 */
export function sheet(title, options, cancel = "ביטול", content = null) {
    return new Promise(resolve => {
        let close;
        const pick = o => { close(); resolve(o.value ?? o.text); };
        const [main, sub] = String(title || "").split("\n");
        const chips = options.length >= 1 && options.length <= 4 && options.every(o => !o.icon && !o.danger && o.text.length <= 12);

        const body = h("div", { class: "sheet-body" });
        if (content) body.append(content);
        if (chips) {
            body.append(h("div", { class: "chip-row" }, options.map(o => h("button", { class: "chip", onclick: () => pick(o) }, o.text))));
        } else {
            for (const o of options) {
                body.append(h("button", { class: `sheet-row${o.danger ? " danger" : ""}`, onclick: () => pick(o) },
                    h("span", { class: "sheet-icon" }, o.icon ? icon(o.icon) : null),
                    h("span", { class: "sheet-btn" }, o.text),
                    h("span", { class: "sheet-icon" })));
            }
        }

        const handle = h("div", { class: "sheet-grab" },
            h("div", { class: "handle" }),
            main ? h("div", { class: "sheet-title" }, main.replace(/:$/, "")) : null,
            sub ? h("div", { class: "sheet-sub" }, sub.replace(/:$/, "")) : null);
        const panel = h("div", { class: "sheet" }, handle, body,
            h("button", { class: "btn quiet sheet-cancel", onclick: () => { close(); resolve(null); } }, cancel));
        close = open(panel, () => resolve(null), true);
        enableDragToClose(panel, handle, () => { close(); resolve(null); });
    });
}

/**
 * גיליון עם תוכן חופשי (טופס) וכפתור אישור ראשי מתחתיו. מחזיר true באישור, false בביטול.
 */
export function formSheet(title, content, accept, cancel = "ביטול") {
    return new Promise(resolve => {
        let close;
        const [main, sub] = String(title || "").split("\n");
        const handle = h("div", { class: "sheet-grab" },
            h("div", { class: "handle" }),
            main ? h("div", { class: "sheet-title" }, main) : null,
            sub ? h("div", { class: "sheet-sub" }, sub) : null);
        const panel = h("div", { class: "sheet" }, handle,
            h("div", { class: "sheet-body" }, content,
                h("button", { class: "btn primary", style: "margin-top:6px", onclick: () => { close(); resolve(true); } }, accept)),
            h("button", { class: "btn quiet sheet-cancel", onclick: () => { close(); resolve(false); } }, cancel));
        close = open(panel, () => resolve(false), true);
        enableDragToClose(panel, handle, () => { close(); resolve(false); });
    });
}

/** גרירה של החלק העליון של הגיליון למטה סוגרת אותו (כמו באפליקציה). */
function enableDragToClose(panel, handle, onClose) {
    let startY = null, dy = 0;
    handle.addEventListener("pointerdown", e => { startY = e.clientY; dy = 0; panel.style.transition = "none"; handle.setPointerCapture(e.pointerId); });
    handle.addEventListener("pointermove", e => {
        if (startY === null) return;
        dy = Math.max(0, e.clientY - startY);
        panel.style.transform = `translateY(${dy}px)`;
    });
    const end = () => {
        if (startY === null) return;
        startY = null;
        panel.style.transition = "";
        if (dy > Math.max(90, panel.offsetHeight * 0.25)) onClose();
        else panel.style.transform = "";
    };
    handle.addEventListener("pointerup", end);
    handle.addEventListener("pointercancel", end);
}

// ---------------- מסך טעינה ----------------

let busyEl = null, busyCount = 0;

/**
 * מסך טעינה שחוסם את המסך עד שהפעולה מסתיימת (אי אפשר ללחוץ על שום דבר בינתיים).
 * const done = busy(); try { await ... } finally { done(); }
 * או: await withBusy("מבטל...", () => api.cancelLesson(l))
 * תמיד כתוב רק "טוען..." - הטקסט שמועבר הוא רק תיעוד בקוד של מה שקורה.
 */
export function busy(_what) {
    const text = "טוען...";
    busyCount++;
    if (!busyEl) {
        busyEl = h("div", { class: "busy" }, h("div", { class: "busy-card" }, h("div", { class: "spinner small" }), h("div", { class: "busy-text" })));
        document.body.append(busyEl);
    }
    busyEl.querySelector(".busy-text").textContent = text;
    busyEl.classList.add("show");
    let ended = false;
    return () => {
        if (ended) return;
        ended = true;
        if (--busyCount <= 0) { busyCount = 0; busyEl.classList.remove("show"); }
    };
}

export async function withBusy(text, fn) {
    const done = busy(text);
    try { return await fn(); } finally { done(); }
}

export function toast(text) {
    const t = h("div", { class: "toast" }, text);
    document.body.append(t);
    setTimeout(() => t.classList.add("show"), 10);
    setTimeout(() => { t.classList.remove("show"); setTimeout(() => t.remove(), 300); }, 2600);
}

export const spinner = () => h("div", { class: "spinner" });

// ---------------- תאריכים (שעון ישראל) ----------------

/** { date: "YYYY-MM-DD", minutes } בשעון ישראל, בלי קשר לאזור הזמן של המכשיר. */
export function israelNow() {
    const parts = Object.fromEntries(new Intl.DateTimeFormat("en-CA", {
        timeZone: "Asia/Jerusalem", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23"
    }).formatToParts(new Date()).map(p => [p.type, p.value]));
    return { date: `${parts.year}-${parts.month}-${parts.day}`, minutes: Number(parts.hour) * 60 + Number(parts.minute) };
}

const toUtc = s => { const [y, m, d] = s.split("-").map(Number); return new Date(Date.UTC(y, m - 1, d)); };
const fromUtc = d => d.toISOString().slice(0, 10);
export const addDays = (s, n) => { const d = toUtc(s); d.setUTCDate(d.getUTCDate() + n); return fromUtc(d); };
export const dayOfWeek = s => toUtc(s).getUTCDay();
export const weekStart = s => addDays(s, -dayOfWeek(s));
export const toMinutes = t => { const [hh, mm] = t.split(":").map(Number); return hh * 60 + mm; };
export const fromMinutes = m => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;
export const dm = s => { const d = toUtc(s); return `${d.getUTCDate()}/${d.getUTCMonth() + 1}`; };

export const HEB_DAYS = ["ראשון", "שני", "שלישי", "רביעי", "חמישי", "שישי", "שבת"];
export const HEB_DAY_LETTERS = ["א׳", "ב׳", "ג׳", "ד׳", "ה׳", "ו׳", "ש׳"];
export const HEB_MONTHS = ["ינואר", "פברואר", "מרץ", "אפריל", "מאי", "יוני", "יולי", "אוגוסט", "ספטמבר", "אוקטובר", "נובמבר", "דצמבר"];
export const dayName = s => `יום ${HEB_DAYS[dayOfWeek(s)]} ${dm(s)}`;
export const lengthText = m => m === 60 ? "שעה" : m === 90 ? "שעה וחצי" : m === 120 ? "שעתיים" : `${m} דקות`;

export const fileSize = n => n >= 1024 * 1024 ? `${(n / 1024 / 1024).toFixed(1)} MB` : `${Math.max(1, Math.round(n / 1024))} KB`;

/** שדה סיסמה עם עין: לחיצה מציגה / מסתירה את מה שהוקלד. */
export function withEye(input) {
    const eye = h("button", { type: "button", class: "pw-eye", "aria-label": "הצגת הסיסמה" }, icon("visibility"));
    eye.addEventListener("click", () => {
        const show = input.type === "password";
        input.type = show ? "text" : "password";
        eye.firstChild.textContent = show ? "visibility_off" : "visibility";
        eye.setAttribute("aria-label", show ? "הסתרת הסיסמה" : "הצגת הסיסמה");
    });
    return h("div", { class: "pw-wrap" }, input, eye);
}

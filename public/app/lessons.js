// ==========================================
// "השיעורים שלי" (קרובים + 3 חודשים אחורה), "סיכומים", וקבצים שמצרפים לשיעור
// ==========================================
import { api, uploadStudentFile, MAX_FILE_BYTES } from "./firebase.js";
import { h, icon, alertBox, confirmBox, sheet, formSheet, spinner, toast, busy, withBusy, israelNow, addDays, toMinutes, fromMinutes, dayName, lengthText, fileSize } from "./ui.js";
import { state, lessonTitle } from "./state.js";
import { screen } from "./main.js";
import { lessonCard, editLessonNote } from "./calendar.js";
import { details } from "./home.js";
import { detailRows, detailTitle } from "./details.js";

// ---------------- השיעורים שלי ----------------

export async function renderLessons() {
    const list = h("div", {}, spinner());
    screen("לוח שיעורים", list, { tab: "lessons" });

    const now = israelNow();
    let upcoming, history;
    try {
        const res = await api.getSchedule(now.date, addDays(now.date, Math.min(state.rules.maxDaysAhead, 20)), true);
        if (res.rules) Object.assign(state.rules, res.rules);
        upcoming = Object.values(res.days || {}).flat().filter(l => l.IsMine)
            .filter(l => l.DateString > now.date || toMinutes(l.StartTimeString) + l.DurationMinutes > now.minutes)
            .sort((a, b) => (a.DateString + a.StartTimeString).localeCompare(b.DateString + b.StartTimeString));
        history = res.history || [];
    } catch (e) {
        list.replaceChildren();
        return alertBox("השיעורים לא נטענו", e.message || "נסו שוב בעוד רגע.");
    }

    notesCache = null;
    list.replaceChildren(h("div", { class: "section-label" }, "השיעורים הקרובים"));
    if (!upcoming.length) list.append(h("p", { style: "color:var(--muted);font-size:14px" }, "אין שיעורים מתוכננים. אפשר לקבוע במסך \"קביעת שיעור\"."));
    // לכל שיעור קרוב: "פרטי שיעור" (כמו במסך הבית) ו"הערות וקבצים"
    for (const l of upcoming) {
        const card = withDate(l, lessonCard(l, null));
        card.querySelector(".lc-main").append(h("div", { class: "lc-actions" },
            h("button", { class: "lc-btn main", onclick: () => details(l) }, icon("info"), "פרטי שיעור"),
            h("button", { class: "lc-btn", onclick: async () => { await editLessonNote(l); renderLessons(); } }, icon("edit_note"), "הערות וקבצים")));
        list.append(card);
    }

    if (history.length) {
        list.append(h("div", { class: "section-label" }, "שיעורים שהתקיימו (3 החודשים האחרונים)"));
        for (const l of history) {
            const card = lessonCard(l, () => showPastLesson(l), true);
            if (l.HasNote) card.querySelector(".meta-row").append(h("span", { class: "meta" }, icon("menu_book"), "יש סיכום"));
            list.append(withDate(l, card));
        }
    }
}

/** מוסיף את התאריך לשורת הפרטים של הכרטיס. */
function withDate(l, card) {
    card.querySelector(".meta-row").prepend(h("span", { class: "meta" }, icon("event"), dayName(l.DateString)));
    return card;
}

let notesCache = null;

async function showPastLesson(l) {
    let note = null;
    if (l.HasNote) {
        try {
            notesCache = notesCache || await withBusy("טוען את הסיכום...", () => api.myLessonNotes());
            note = notesCache.find(n => n.DateString === l.DateString && n.StartTime === l.StartTimeString && (n.KidId || "") === (l.KidId || ""));
        } catch (e) { console.warn(e); }
    }
    const content = h("div", {},
        detailRows(l, { withNote: false }),
        l.StudentNotes ? box("mine", "sticky_note_2", "ההערה שלי", l.StudentNotes) : null,
        note && note.Summary ? box("note", "menu_book", "סיכום השיעור", note.Summary) : null,
        note && note.Homework ? box("hw", "assignment", "שיעורי בית", note.Homework) : null,
        note ? worksheets(note.Worksheets) : null,
        !note ? h("p", { class: "center", style: "color:var(--muted);font-size:14px" }, "אין סיכום לשיעור הזה.") : null,
        files("קבצים מאופק", note && note.Files),
        files("קבצים שצירפתי", l.Files));
    await sheet(detailTitle(l), [], "סגירה", content);
}

const box = (cls, ic, title, text) => h("div", { class: `box ${cls}` }, h("div", { class: "meta" }, icon(ic), title), h("div", { class: "pre" }, text));

function files(title, list) {
    const ok = (list || []).filter(f => f && f.Url);
    if (!ok.length) return null;
    return h("div", {}, h("div", { class: "section-label" }, title),
        ok.map(f => h("a", { class: "file-row", href: f.Url, target: "_blank", rel: "noopener" },
            icon(fileIcon(f.Name)), h("span", { class: "fname" }, f.Name), f.Size ? h("span", { class: "fsize" }, fileSize(f.Size)) : null)));
}

/** דפי עבודה מהספרייה שאופק צירף לשיעורי הבית: פתיחה, ותשובות כשיש. */
function worksheets(list) {
    if (!list || !list.length) return null;
    return h("div", {}, h("div", { class: "section-label" }, list.length === 1 ? "דף עבודה לשיעורי הבית" : "דפי עבודה לשיעורי הבית"),
        list.filter(w => w && w.Url).map(w => h("div", { class: "file-row ws-sheet" },
            h("a", { class: "ws-text", href: w.Url, target: "_blank", rel: "noopener" },
                h("span", { class: "ws-title" }, w.Title, w.Level ? h("span", { class: "ws-level" }, w.Level) : null)),
            w.AnswersUrl ? h("a", { class: "ws-ans", href: w.AnswersUrl, target: "_blank", rel: "noopener" }, "תשובות") : null,
            h("a", { class: "ws-open", href: w.Url, target: "_blank", rel: "noopener" }, "פתיחה"))));
}

const fileIcon = n => /\.(png|jpe?g|gif|heic|webp)$/i.test(n || "") ? "image" : /\.pdf$/i.test(n || "") ? "picture_as_pdf" : "description";

// ---------------- סיכומים ----------------

export async function renderNotes() {
    const list = h("div", {}, spinner());
    screen("סיכומים ושיעורי בית", list, { tab: "notes" });
    let notes;
    try { notes = await api.myLessonNotes(); }
    catch (e) { list.replaceChildren(); return alertBox("הסיכומים לא נטענו", e.message || "נסו שוב בעוד רגע."); }

    if (!notes.length) {
        list.replaceChildren(h("div", { class: "empty" }, icon("menu_book"), h("h2", {}, "עדיין אין סיכומים"), "אחרי שיעור, אופק יכול לכתוב כאן סיכום ושיעורי בית."));
        return;
    }
    list.replaceChildren(...notes.map(n => h("div", { class: "card", style: "margin-bottom:12px" },
        h("div", { style: "font-weight: 400;font-size:17px" }, (n.KidId && n.StudentName ? `${n.StudentName} · ` : "") + n.Subject),
        h("div", { style: "color:var(--muted);font-size:13px" }, `${dayName(n.DateString)} · ${n.StartTime}`),
        n.Summary ? h("p", { class: "pre", style: "margin:10px 0 0" }, n.Summary) : null,
        n.Homework ? box("hw", "assignment", "שיעורי בית", n.Homework) : null,
        worksheets(n.Worksheets),
        files(n.Files && n.Files.length === 1 ? "קובץ מצורף" : "קבצים מצורפים", n.Files))));
}

// ---------------- הערות וקבצים לשיעור (חלון אחד) ----------------

const MAX_FILES = 5;

/**
 * חלון אחד: תיבת טקסט להערה + צירוף קבצים (עד 5, עד 15MB).
 * קבצים חדשים לא עולים כאן - הם חוזרים ב-added והקורא מעלה אותם (למשל אחרי שהשיעור נקבע).
 * מחזיר { note, kept, added } או null בביטול.
 */
export async function noteAndFilesSheet({ title, sub = "", note = "", files = [], added: prevAdded = [], accept, cancel = "ביטול" }) {
    const kept = files.slice(), added = prevAdded.slice();
    const text = h("textarea", { class: "field-input", rows: "4", maxlength: "2000", placeholder: "למשל: נתמקד במשוואות" });
    text.value = note || "";
    const listEl = h("div");
    const err = h("div", { class: "error center" });
    const picker = h("input", { type: "file", style: "display:none", multiple: true });
    const addBtn = h("button", { class: "btn secondary", onclick: () => picker.click() }, icon("attach_file"), " צירוף קובץ");

    const row = (name, size, href, onRemove) => h("div", { class: "file-row" },
        icon(fileIcon(name)),
        href ? h("a", { class: "fname", href, target: "_blank", rel: "noopener" }, name) : h("span", { class: "fname" }, name),
        size ? h("span", { class: "fsize" }, fileSize(size)) : null,
        h("button", { class: "remove", "aria-label": "הסרה", onclick: onRemove }, icon("close")));
    const draw = () => {
        listEl.replaceChildren(
            ...kept.map(f => row(f.Name, f.Size, f.Url, () => { kept.splice(kept.indexOf(f), 1); draw(); })),
            ...added.map(f => row(f.name, f.size, null, () => { added.splice(added.indexOf(f), 1); draw(); })));
        const full = kept.length + added.length >= MAX_FILES;
        addBtn.disabled = full;
        addBtn.lastChild.textContent = full ? ` אפשר לצרף עד ${MAX_FILES} קבצים` : " צירוף קובץ";
    };
    picker.addEventListener("change", () => {
        const tooBig = [];
        for (const f of picker.files) {
            if (kept.length + added.length >= MAX_FILES) break;
            if (f.size > MAX_FILE_BYTES) tooBig.push(f.name); else added.push(f);
        }
        picker.value = "";
        err.textContent = tooBig.length ? `אפשר לצרף קבצים עד 15MB. לא צורף: ${tooBig.join(", ")}` : "";
        draw();
    });
    draw();

    const ok = await formSheet(sub ? `${title}\n${sub}` : title, h("div", { style: "display:flex;flex-direction:column;gap:8px" }, text, listEl, err, addBtn, picker), accept, cancel);
    return ok ? { note: text.value.trim(), kept, added } : null;
}

/** מעלה את הקבצים החדשים ושומר את רשימת הקבצים המלאה של השיעור. זורק שגיאה אם משהו נכשל. */
export async function saveLessonFiles(lesson, kept, added) {
    const all = kept.slice();
    for (const f of added) all.push(await uploadStudentFile(f));
    const res = await api.setLessonAttachments(lesson, all);
    lesson.Files = res.files || all;
}

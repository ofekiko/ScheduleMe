// ==========================================
// "השיעורים שלי" (קרובים + 3 חודשים אחורה), "סיכומים", וקבצים שמצרפים לשיעור
// ==========================================
import { api, uploadStudentFile, MAX_FILE_BYTES } from "./firebase.js";
import { h, icon, alertBox, confirmBox, sheet, spinner, toast, busy, withBusy, israelNow, addDays, toMinutes, fromMinutes, dayName, lengthText, fileSize } from "./ui.js";
import { state, lessonTitle } from "./state.js";
import { screen } from "./main.js";
import { lessonCard, openInCalendar } from "./calendar.js";

// ---------------- השיעורים שלי ----------------

export async function renderLessons() {
    const list = h("div", {}, spinner());
    screen("השיעורים שלי", list, { tab: "lessons" });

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
        return alertBox("שגיאה", e.message || "לא הצלחנו לטעון את השיעורים.");
    }

    notesCache = null;
    list.replaceChildren(h("div", { class: "section-label" }, "השיעורים הקרובים"));
    if (!upcoming.length) list.append(h("p", { style: "color:var(--muted);font-size:14px" }, "אין שיעורים מתוכננים. אפשר לקבוע בטאב \"יומן\"."));
    for (const l of upcoming) list.append(withDate(l, lessonCard(l, () => openInCalendar(l))));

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
    const end = fromMinutes(toMinutes(l.StartTimeString) + l.DurationMinutes);
    const content = h("div", {},
        h("div", { class: "center", style: "font-size:21px;font-weight:600" }, lessonTitle(l)),
        h("div", { class: "tags" },
            h("span", { class: "tag" }, icon("event"), dayName(l.DateString)),
            h("span", { class: "tag" }, icon("schedule"), `${l.StartTimeString}–${end}`)),
        l.StudentNotes ? box("mine", "sticky_note_2", "ההערה שלי", l.StudentNotes) : null,
        note && note.Summary ? box("note", "menu_book", "סיכום השיעור", note.Summary) : null,
        note && note.Homework ? box("hw", "assignment", "שיעורי בית", note.Homework) : null,
        !note ? h("p", { class: "center", style: "color:var(--muted);font-size:14px" }, "אין סיכום לשיעור הזה.") : null,
        files("קבצים מאופק", note && note.Files),
        files("קבצים שצירפתי", l.Files));
    await sheet("", [], "סגירה", content);
}

const box = (cls, ic, title, text) => h("div", { class: `box ${cls}` }, h("div", { class: "meta" }, icon(ic), title), h("div", { class: "pre" }, text));

function files(title, list) {
    const ok = (list || []).filter(f => f && f.Url);
    if (!ok.length) return null;
    return h("div", {}, h("div", { class: "section-label" }, title),
        ok.map(f => h("a", { class: "file-row", href: f.Url, target: "_blank", rel: "noopener" },
            icon(fileIcon(f.Name)), h("span", { class: "fname" }, f.Name), f.Size ? h("span", { class: "fsize" }, fileSize(f.Size)) : null)));
}

const fileIcon = n => /\.(png|jpe?g|gif|heic|webp)$/i.test(n || "") ? "image" : /\.pdf$/i.test(n || "") ? "picture_as_pdf" : "description";

// ---------------- סיכומים ----------------

export async function renderNotes() {
    const list = h("div", {}, spinner());
    screen("סיכומים ושיעורי בית", list, { tab: "notes" });
    let notes;
    try { notes = await api.myLessonNotes(); }
    catch (e) { list.replaceChildren(); return alertBox("שגיאה", e.message || "לא הצלחנו לטעון את הסיכומים."); }

    if (!notes.length) {
        list.replaceChildren(h("div", { class: "empty" }, icon("menu_book"), h("h2", {}, "עדיין אין סיכומים"), "אחרי שיעור, אופק יכול לכתוב כאן סיכום ושיעורי בית."));
        return;
    }
    list.replaceChildren(...notes.map(n => h("div", { class: "card", style: "margin-bottom:12px" },
        h("div", { style: "font-weight:600;font-size:17px" }, (n.KidId && n.StudentName ? `${n.StudentName} · ` : "") + n.Subject),
        h("div", { style: "color:var(--muted);font-size:13px" }, `${dayName(n.DateString)} · ${n.StartTime}`),
        n.Summary ? h("p", { class: "pre", style: "margin:10px 0 0" }, n.Summary) : null,
        n.Homework ? box("hw", "assignment", "שיעורי בית", n.Homework) : null,
        files(n.Files && n.Files.length === 1 ? "קובץ מצורף" : "קבצים מצורפים", n.Files))));
}

// ---------------- קבצים לשיעור ----------------

const MAX_FILES = 5;

/** הקבצים שהתלמיד צירף לשיעור: צפייה, הוספה (עד 5, עד 15MB) והסרה. */
export async function openAttachments(lesson, onChanged) {
    let current = (lesson.Files || []).slice();

    const listEl = h("div");
    const picker = h("input", { type: "file", style: "display:none", multiple: true });
    const addBtn = h("button", { class: "btn secondary", style: "margin-top:12px", onclick: () => picker.click() }, "הוספת קובץ");
    const status = h("div", { class: "center", style: "color:var(--muted);font-size:14px;margin-top:8px" });

    const drawList = () => {
        listEl.replaceChildren(...(current.length ? current.map(f => h("div", { class: "file-row" },
            icon(fileIcon(f.Name)),
            f.Url ? h("a", { class: "fname", href: f.Url, target: "_blank", rel: "noopener" }, f.Name) : h("span", { class: "fname" }, f.Name),
            h("button", { class: "remove", "aria-label": "הסרה", onclick: () => remove(f) }, icon("delete")))) :
            [h("p", { class: "center", style: "color:var(--muted)" }, "עוד לא צורפו קבצים. אפשר לצרף דף עבודה, מבחן או שאלה.")]));
        addBtn.style.display = current.length >= MAX_FILES ? "none" : "";
    };

    const save = async next => {
        const res = await withBusy("שומר...", () => api.setLessonAttachments(lesson, next));
        current = res.files || next;
        lesson.Files = current;
        drawList();
        if (onChanged) onChanged();
    };

    const remove = async f => {
        if (!await confirmBox("הסרת קובץ", `להסיר את "${f.Name}" מהשיעור?`, "כן, הסר", "לא", true)) return reopen();
        try { await save(current.filter(x => x !== f)); toast("הקובץ הוסר"); }
        catch (e) { await alertBox("שגיאה", e.message); }
        reopen();
    };

    picker.addEventListener("change", async () => {
        const chosen = [...picker.files];
        picker.value = "";
        if (!chosen.length) return;
        if (current.length + chosen.length > MAX_FILES) return alertBox("יותר מדי קבצים", `אפשר לצרף עד ${MAX_FILES} קבצים לשיעור.`).then(reopen);
        const big = chosen.find(f => f.size > MAX_FILE_BYTES);
        if (big) return alertBox("הקובץ גדול מדי", `"${big.name}" גדול מ-15MB.`).then(reopen);
        addBtn.disabled = true;
        try {
            const uploaded = [];
            for (const f of chosen) uploaded.push(await withBusy(`מעלה את ${f.name}...`, () => uploadStudentFile(f)));
            await save([...current, ...uploaded]);
            toast("הקבצים צורפו");
        } catch (e) {
            await alertBox("ההעלאה נכשלה", e.message || "נסו שוב.");
            reopen();
        } finally { addBtn.disabled = false; status.textContent = ""; }
    });

    const content = h("div", {},
        h("div", { class: "center", style: "font-weight:600;font-size:18px" }, `קבצים · ${lessonTitle(lesson)}`),
        h("div", { class: "center", style: "color:var(--muted);font-size:14px" }, `${dayName(lesson.DateString)} · ${lesson.StartTimeString} · ${lengthText(lesson.DurationMinutes)}`),
        listEl, addBtn, status, picker);
    const reopen = () => { drawList(); return sheet("", [], "סגירה", content); };
    drawList();
    await sheet("", [], "סגירה", content);
}

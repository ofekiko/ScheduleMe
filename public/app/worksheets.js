// "דפי עבודה" (השם ניתן לשינוי ע"י המורה באפליקציה): ספרייה של דפים לפי כיתה ואז נושא.
// נפתח על הכיתה של התלמיד; תיקייה לכל נושא; לחיצה על דף פותחת אותו. המורה מוסיף דפים מהאפליקציה.
import { loadWorksheets } from "./firebase.js";
import { h, icon, spinner, fileSize } from "./ui.js";
import { state } from "./state.js";
import { screen } from "./main.js";

export const DEFAULT_TITLE = "דפי עבודה";
const GRADE_ORDER = ["א'", "ב'", "ג'", "ד'", "ה'", "ו'", "ז'", "ח'", "ט'", "י'", 'י"א', 'י"ב'];
const LEVELS = ["בסיסי", "מתקדם"];

/** השם של הטאב (שמור מהפעם הקודמת, מתעדכן בכל טעינה). */
export const worksheetsTitle = () => { try { return localStorage.getItem("worksheets_title") || DEFAULT_TITLE; } catch { return DEFAULT_TITLE; } };

let items = null, grade = null, subject = null;

const gradeLabel = g => GRADE_ORDER.includes(g) ? `כיתה ${g}` : g;
const sortGrades = list => [...new Set(list.filter(Boolean))]
    .sort((a, b) => ((GRADE_ORDER.indexOf(a) + 1 || 99) - (GRADE_ORDER.indexOf(b) + 1 || 99)) || a.localeCompare(b, "he"));
const fileIcon = w => /pdf/i.test(w.ContentType || "") || /\.pdf$/i.test(w.Name || "") ? "picture_as_pdf"
    : /^image/i.test(w.ContentType || "") || /\.(png|jpe?g|heic|webp)$/i.test(w.Name || "") ? "image" : "description";
const kind = w => ({ picture_as_pdf: "PDF", image: "תמונה" })[fileIcon(w)] || "מסמך";

export async function renderWorksheets() {
    const body = h("div", { class: "ws" }, items ? null : spinner());
    screen(worksheetsTitle(), body, { tab: "worksheets" });
    if (items) paint(body);
    try {
        const res = await loadWorksheets();
        items = res.items;
        const title = res.title || DEFAULT_TITLE;
        if (title !== worksheetsTitle()) {
            try { localStorage.setItem("worksheets_title", title); } catch { }
            if (body.isConnected) return renderWorksheets(); // השם בטאב ובכותרת
        }
    } catch {
        if (!items) body.replaceChildren(h("p", { class: "muted ws-empty" }, "הדפים לא נטענו. בדקו את החיבור ונסו שוב."));
        return;
    }
    if (!body.isConnected) return;
    if (grade === null) grade = defaultGrade();
    paint(body);
}

/** הכיתה של התלמיד (או של אחד הילדים) אם יש בה דפים, אחרת הראשונה שיש בה דפים. */
function defaultGrade() {
    const grades = sortGrades(items.map(i => i.Grade));
    const p = state.profile || {};
    const mine = [p.Grade, ...Object.values(p.Kids || {}).map(k => k && k.Grade)];
    return mine.find(g => g && grades.includes(g)) || grades[0] || null;
}

function paint(body) {
    const grades = sortGrades(items.map(i => i.Grade));
    if (!grades.length) return body.replaceChildren(h("p", { class: "muted ws-empty" }, "עוד אין כאן דפי עבודה."));
    if (!grades.includes(grade)) { grade = grades[0]; subject = null; }
    const again = () => paint(body);

    if (subject === null) {
        const counts = {};
        for (const i of items.filter(i => i.Grade === grade)) counts[i.Subject] = (counts[i.Subject] || 0) + 1;
        const subjects = Object.entries(counts).sort((a, b) => a[0].localeCompare(b[0], "he"));
        body.replaceChildren(
            h("div", { class: "ws-grades" }, grades.map(g => h("button", { class: `chip${g === grade ? " on" : ""}`, onclick: () => { grade = g; subject = null; again(); } }, gradeLabel(g)))),
            h("div", { class: "section-label" }, `${gradeLabel(grade)} · ${subjects.length === 1 ? "נושא אחד" : `${subjects.length} נושאים`}`),
            h("div", { class: "ws-folders" }, subjects.map(([s, n]) => h("button", { class: "card ws-folder", onclick: () => { subject = s; again(); window.scrollTo(0, 0); } },
                icon("folder"), h("div", { class: "ws-name" }, s), h("div", { class: "ws-count" }, n === 1 ? "דף אחד" : `${n} דפים`)))));
        return;
    }

    const rank = w => w.Level ? LEVELS.indexOf(w.Level) + 1 : 0;
    const sheets = items.filter(i => i.Grade === grade && i.Subject === subject)
        .sort((a, b) => (rank(a) - rank(b)) || (b.At || 0) - (a.At || 0));
    if (!sheets.length) { subject = null; return again(); }
    body.replaceChildren(
        h("button", { class: "ws-crumb", onclick: () => { subject = null; again(); } },
            icon("arrow_forward"), h("span", {}, gradeLabel(grade)), icon("chevron_left"), h("span", { class: "here" }, subject)),
        ...sheets.map(w => h("div", { class: "file-row ws-sheet" },
            h("a", { class: "ws-text", href: w.Url, target: "_blank", rel: "noopener" },
                h("span", { class: "ws-title" }, w.Title, w.Level ? h("span", { class: "ws-level" }, w.Level) : null),
                h("span", { class: "fsize" }, `${kind(w)}${w.Size ? " · " + fileSize(w.Size) : ""}`)),
            h("a", { class: "ws-dl", href: w.Url, download: fileName(w), "aria-label": `הורדה של ${w.Title}` }, icon("download")),
            h("a", { class: "ws-open", href: w.Url, target: "_blank", rel: "noopener" }, "פתיחה"))));
}

/** שם הקובץ בהורדה: שם הדף + הסיומת של הקובץ המקורי. */
function fileName(w) {
    const ext = (/\.[a-z0-9]{2,5}$/i.exec(w.Name || "") || [fileIcon(w) === "picture_as_pdf" ? ".pdf" : ""])[0];
    return `${(w.Title || "דף עבודה").replace(/[\\/:*?"<>|]+/g, " ").trim()}${ext}`;
}

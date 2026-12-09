// "דפי עבודה" (השם ניתן לשינוי ע"י המורה באפליקציה): ספרייה של דפים לפי כיתה ואז נושא.
// מסך הפתיחה: תיקייה לכל כיתה, בכל כיתה מתמטיקה ומדעי המחשב, ואז נושאים ודפים. המורה מוסיף דפים מהאפליקציה.
import { loadWorksheets } from "./firebase.js";
import { h, icon, spinner, fileSize } from "./ui.js";
import { state, kidList } from "./state.js";
import { screen } from "./main.js";

export const DEFAULT_TITLE = "דפי עבודה";
const GRADE_ORDER = ["א'", "ב'", "ג'", "ד'", "ה'", "ו'", "ז'", "ח'", "ט'", "י'", 'י"א', 'י"ב'];
const LEVELS = ["בסיסי", "בינוני", "מתקדם", "3 יחידות", "4 יחידות", "5 יחידות"];
/** תיקיית המבחנים מופיעה ראשונה בכל תחום. */
const EXAMS = "מבחנים";
const bySubject = (a, b) => ((b === EXAMS) - (a === EXAMS)) || a.localeCompare(b, "he");

/** השם של הטאב (שמור מהפעם הקודמת, מתעדכן בכל טעינה). */
export const worksheetsTitle = () => { try { return localStorage.getItem("worksheets_title") || DEFAULT_TITLE; } catch { return DEFAULT_TITLE; } };

let items = null, grade = null, field = null, subject = null;

/** תחום הדף. דפים בלי תחום (כל הדפים הישנים) הם מתמטיקה. */
export const FIELDS = ["מתמטיקה", "מדעי המחשב"];
const fieldOf = w => w.Field || FIELDS[0];
/** לחיצה על הטאב מחזירה למסך הפתיחה (בחירת כיתה). */
export function resetWorksheets() { grade = null; field = null; subject = null; }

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
    paint(body);
}

/** "עידן", "עידן ורועי", "עידן, רועי ונועה" */
const joinNames = names => names.length < 2 ? names.join("") : `${names.slice(0, -1).join(", ")} ו${names[names.length - 1]}`;
/**
 * הסימון על התיקיות במסך הפתיחה: כיתה → טקסט.
 * תלמיד: "הכיתה שלך". הורה: "הכיתה של עידן" ליד הכיתה של כל ילד (שני ילדים באותה כיתה: "הכיתה של עידן ורועי").
 */
function myGrades() {
    const p = state.profile || {};
    const marks = {};
    if (p.IsParent) {
        const byGrade = {};
        for (const [, k] of kidList()) if (k.Grade) (byGrade[k.Grade] = byGrade[k.Grade] || []).push(k.FullName.trim().split(" ").filter(Boolean)[0]);
        for (const [g, names] of Object.entries(byGrade)) marks[g] = `הכיתה של ${joinNames(names)}`;
    } else if (p.Grade) marks[p.Grade] = "הכיתה שלך";
    return marks;
}

const folder = (ic, name, sub, onclick, extra) => h("button", { class: `card ws-folder${extra ? " mine" : ""}`, onclick },
    icon(ic), h("div", { class: "ws-name" }, name), sub ? h("div", { class: "ws-count" }, sub) : null, extra || null);

function paint(body) {
    const grades = sortGrades(items.map(i => i.Grade));
    if (!grades.length) return body.replaceChildren(h("p", { class: "muted ws-empty" }, "עוד אין כאן דפי עבודה."));
    if (grade !== null && !grades.includes(grade)) resetWorksheets();
    const go = (g, f, s) => { grade = g; field = f; subject = s; paint(body); window.scrollTo(0, 0); };

    // 1. בחירת כיתה
    if (grade === null) {
        const mine = myGrades();
        const ordered = [...grades.filter(g => mine[g]), ...grades.filter(g => !mine[g])];
        const counts = g => FIELDS.map(f => [f, items.filter(i => i.Grade === g && fieldOf(i) === f).length]).filter(([, n]) => n)
            .map(([f, n], k) => k === 0 ? `${f} ${n === 1 ? "דף אחד" : n + " דפים"}` : `${f} ${n}`).join(" · ");
        body.replaceChildren(h("div", { class: "ws-list" }, ordered.map(g =>
            h("button", { class: `card ws-row${mine[g] ? " mine" : ""}`, onclick: () => go(g, null, null) },
                icon("folder"),
                h("div", { class: "ws-row-text" },
                    h("div", { class: "ws-name" }, gradeLabel(g), mine[g] ? h("span", { class: "ws-mine" }, mine[g]) : null),
                    h("div", { class: "ws-count" }, counts(g))),
                icon("chevron_left")))));
        return;
    }
    const inGrade = items.filter(i => i.Grade === grade);
    const fields = FIELDS.filter(f => inGrade.some(i => fieldOf(i) === f));
    if (field !== null && !fields.includes(field)) { field = null; subject = null; }
    const nav = (back, ...path) => [
        h("button", { class: "ws-back", onclick: back }, icon("arrow_forward"), "חזרה"),
        h("div", { class: "ws-path" }, path.join(" › "))];

    // 2. מתמטיקה / מדעי המחשב
    if (field === null) {
        body.replaceChildren(...nav(() => go(null, null, null), worksheetsTitle(), gradeLabel(grade)),
            h("div", { class: "ws-list" }, fields.map(f => {
                const own = inGrade.filter(i => fieldOf(i) === f);
                const subs = [...new Set(own.map(i => i.Subject))].sort(bySubject);
                const more = subs.length - 4;
                return h("button", { class: "card ws-field", onclick: () => go(grade, f, null) },
                    h("div", { class: "ws-field-top" }, icon(f === FIELDS[0] ? "functions" : "code"),
                        h("div", null, h("div", { class: "ws-name" }, f),
                            h("div", { class: "ws-count" }, `${subs.length === 1 ? "נושא אחד" : subs.length + " נושאים"} · ${own.length === 1 ? "דף אחד" : own.length + " דפים"}`))),
                    h("div", { class: "ws-preview" }, subs.slice(0, 4).join(" · ") + (more > 0 ? ` · ועוד ${more}` : "")));
            })));
        return;
    }
    const inField = inGrade.filter(i => fieldOf(i) === field);

    // 3. נושאים
    if (subject === null) {
        const counts = {};
        for (const i of inField) counts[i.Subject] = (counts[i.Subject] || 0) + 1;
        const subjects = Object.entries(counts).sort((a, b) => bySubject(a[0], b[0]));
        body.replaceChildren(...nav(() => go(grade, null, null), worksheetsTitle(), gradeLabel(grade), field),
            h("div", { class: "ws-folders" }, subjects.map(([s, n]) => s === EXAMS
                ? folder("assignment_turned_in", s, n === 1 ? "מבחן אחד" : `${n} מבחנים`, () => go(grade, field, s))
                : folder("folder", s, n === 1 ? "דף אחד" : `${n} דפים`, () => go(grade, field, s)))));
        return;
    }

    // 4. דפים
    const rank = w => w.Level ? LEVELS.indexOf(w.Level) + 1 : 0;
    const sheets = inField.filter(i => i.Subject === subject)
        .sort((a, b) => (rank(a) - rank(b)) || (b.At || 0) - (a.At || 0));
    if (!sheets.length) return go(grade, field, null);
    body.replaceChildren(...nav(() => go(grade, field, null), gradeLabel(grade), field, subject),
        ...sheets.map(w => h("div", { class: "file-row ws-sheet" },
            h("a", { class: "ws-text", href: w.Url, target: "_blank", rel: "noopener" },
                h("span", { class: "ws-title" }, w.Title, w.Level ? h("span", { class: "ws-level" }, w.Level) : null),
                h("span", { class: "fsize" }, `${kind(w)}${w.Size ? " · " + fileSize(w.Size) : ""}`)),
            h("a", { class: "ws-dl", href: w.Url, download: fileName(w), "aria-label": `הורדה של ${w.Title}` }, icon("download")),
            h("a", { class: "ws-open", href: w.Url, target: "_blank", rel: "noopener" }, "פתיחה"),
            w.AnswersUrl ? h("div", { class: "ws-ans-row" },
                h("a", { class: "ws-ans", href: w.AnswersUrl, target: "_blank", rel: "noopener" }, icon("check_circle"), "תשובות")) : null)));
}

/** שם הקובץ בהורדה: שם הדף + הסיומת של הקובץ המקורי. */
function fileName(w) {
    const ext = (/\.[a-z0-9]{2,5}$/i.exec(w.Name || "") || [fileIcon(w) === "picture_as_pdf" ? ".pdf" : ""])[0];
    return `${(w.Title || "דף עבודה").replace(/[\\/:*?"<>|]+/g, " ").trim()}${ext}`;
}

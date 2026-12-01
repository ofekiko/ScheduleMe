// בונה את דף מדיניות הפרטיות לאינטרנט (public/privacy/index.html) מתוך PrivacyPolicyPage.cs,
// כך שהגרסה שבאפליקציה והגרסה שבאתר (לחנות Google Play) תמיד זהות.
// הרצה: node tools/build-privacy-page.js   ואז: firebase deploy --only hosting
const fs = require("fs");
const path = require("path");

const root = path.join(__dirname, "..");
const src = fs.readFileSync(path.join(root, "PrivacyPolicyPage.cs"), "utf8").replace(/\r\n/g, "\n");

const updated = (/LastUpdated = "([^"]+)"/.exec(src) || [])[1] || "";
const block = src.slice(src.indexOf("Sections ="), src.indexOf("};", src.indexOf("Sections =")));

/** מחרוזות C# ("..." + "...") לטקסט אחד. */
function csharpStrings(code) {
    let out = "";
    const re = /"((?:[^"\\]|\\.)*)"/g;
    let m;
    while ((m = re.exec(code))) out += m[1].replace(/\\n/g, "\n").replace(/\\"/g, "\"").replace(/\\\\/g, "\\");
    return out;
}

// כל סעיף: ("כותרת", "גוף" + "...")
const sections = [];
const sectionRe = /\(\s*("(?:[^"\\]|\\.)*")\s*,([\s\S]*?)\)\s*,?\s*(?=\(\s*"|$)/g;
let m;
while ((m = sectionRe.exec(block + "\n"))) {
    sections.push({ title: csharpStrings(m[1]), body: csharpStrings(m[2]) });
}
if (sections.length < 5) throw new Error(`parsed only ${sections.length} sections - check PrivacyPolicyPage.cs format`);

const esc = s => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
/** טקסט עם קישורים לחיצים (https://..., אימייל). */
const linkify = s => esc(s)
    .replace(/https:\/\/[^\s<]+[^\s<.,)]/g, url => `<a href="${url}">${url}</a>`)
    .replace(/[\w.+-]+@[\w-]+\.[\w.]+/g, mail => `<a href="mailto:${mail}">${mail}</a>`);

/** שורות לפסקאות, ושורות שמתחילות ב-"• " לרשימה. */
function toHtml(text) {
    let html = "", inList = false;
    for (const line of text.split("\n")) {
        const bullet = line.startsWith("• ");
        if (bullet && !inList) { html += "<ul>"; inList = true; }
        if (!bullet && inList) { html += "</ul>"; inList = false; }
        html += bullet ? `<li>${linkify(line.slice(2))}</li>` : `<p>${linkify(line)}</p>`;
    }
    return html + (inList ? "</ul>" : "");
}

const body = sections.map(({ title, body }) => `<h2>${esc(title)}</h2>\n${toHtml(body)}`).join("\n");

const page = `<!doctype html>
<html lang="he" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>מדיניות פרטיות - ScheduleMe</title>
<style>
  body { font-family: system-ui, -apple-system, "Segoe UI", Arial, sans-serif; max-width: 720px; margin: 0 auto; padding: 24px; color: #333; line-height: 1.6; }
  h1 { color: #2B0B98; margin-bottom: 4px; }
  h2 { font-size: 1.15rem; margin-top: 28px; }
  .updated { color: #6B7280; font-size: 0.9rem; }
  ul { padding-right: 20px; }
</style>
</head>
<body>
<h1>מדיניות פרטיות</h1>
<div class="updated">ScheduleMe · עודכן לאחרונה: ${esc(updated)}</div>
${body}
</body>
</html>
`;

const outDir = path.join(root, "public", "privacy");
fs.mkdirSync(outDir, { recursive: true });
fs.writeFileSync(path.join(outDir, "index.html"), page);

// ---- דף מחיקת חשבון (Google Play דורש קישור שבו אפשר לבקש מחיקה גם בלי האפליקציה) ----
const deletePage = page
    .replace("<title>מדיניות פרטיות - ScheduleMe</title>", "<title>מחיקת חשבון - ScheduleMe</title>")
    .replace(/<body>[\s\S]*<\/body>/, `<body>
<h1>מחיקת חשבון ב-ScheduleMe</h1>
<div class="updated">ScheduleMe · אפליקציה לקביעת שיעורים פרטיים אצל אופק</div>
<h2>מחיקה מתוך האפליקציה</h2>
<ul><li>נכנסים לתפריט ← "הפרופיל שלי".</li><li>לוחצים על "מחיקת החשבון" ומאשרים.</li><li>החשבון נמחק מיד.</li></ul>
<h2>בקשת מחיקה בלי האפליקציה</h2>
<p>שלחו לאופק בקשה עם האימייל שאיתו נרשמתם, והחשבון יימחק תוך 7 ימים:</p>
<ul><li>טלפון / WhatsApp: <a href="tel:+972558824368">055-882-4368</a></li><li>אימייל: <a href="mailto:ofekiko89@gmail.com">ofekiko89@gmail.com</a></li></ul>
<h2>מה נמחק</h2>
<ul><li>פרטי החשבון: שם, אימייל, טלפון, כתובת, ופרטי הילדים בחשבון משפחתי.</li><li>השיעורים העתידיים, ושיעורים קבועים מופסקים.</li><li>סיכומי שיעור, שיעורי בית וכל הקבצים (שלכם ושל הסיכומים).</li><li>ההתחברות לאפליקציה ורשימות ההמתנה.</li></ul>
<h2>מה נשמר</h2>
<ul><li>שיעורים שכבר התקיימו (תאריך, שם, מחיר ומצב תשלום) נשמרים אצל המורה לצורך רישום הכנסות וקבלות, כנדרש בחוק.</li><li>גיבויים יומיים של המערכת נמחקים אוטומטית אחרי 30 יום.</li></ul>
<p><a href="/privacy/">למדיניות הפרטיות המלאה</a></p>
</body>`);
fs.mkdirSync(path.join(root, "public", "delete-account"), { recursive: true });
fs.writeFileSync(path.join(root, "public", "delete-account", "index.html"), deletePage);
console.log("delete-account page -> public/delete-account/index.html");
console.log(`privacy page: ${sections.length} sections -> public/privacy/index.html`);

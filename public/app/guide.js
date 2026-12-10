// ==========================================
// "איך זה עובד": חלון אחד מלמטה עם חמישה שלבים - מה יש באפליקציה, קביעת שיעור, עריכת שיעור,
// רשימת המתנה והתראות, התקנה במסך הבית (רק באתר). החלון נשאר פתוח והתוכן מחליק בין השלבים (בלי שהחלון קופץ מחדש).
// מופיע פעם אחת בכניסה הראשונה (לכל חשבון, בכל דפדפן), ואפשר לפתוח שוב מהתפריט.
// אותו טקסט כמו באפליקציה (Controls/StudentGuide.cs).
// ==========================================
import { h, icon, openPanel } from "./ui.js";
import { state } from "./state.js";
import { enablePush, pushState } from "./push.js";
import { worksheetsTitle } from "./worksheets.js";

const seenKey = () => "guide_seen_" + (state.user && state.user.uid);

/** בכניסה הראשונה של החשבון בדפדפן הזה - מציג את המדריך. */
export function showGuideIfFirstTime() {
    if (!state.user || localStorage.getItem(seenKey())) return;
    try { localStorage.setItem(seenKey(), "1"); } catch { }
    showGuide();
}

/** השלבים: כותרת, אייקון גדול (לא חובה), טקסט או שורות של אייקון + כותרת קטנה + הסבר. */
function steps() {
    const hours = state.rules.cancelMinHours;
    return [
        {
            title: "מה יש באפליקציה", rows: [
                ["home", "בית", "השיעור הבא, שיעורי הבית והסיכום האחרון."],
                ["calendar_month", "קביעת שיעור", "רואים את השעות הפנויות וקובעים שיעור בכמה לחיצות."],
                ["list_alt", "לוח שיעורים", "השיעורים הקרובים והקודמים, עם הסיכומים והקבצים."],
                ["folder_open", worksheetsTitle(), "דפי עבודה ותרגול שאופק העלה."],
                ["menu", "התפריט", "הודעות, פרופיל, צור קשר, תקנון והתנתקות."]
            ]
        },
        {
            title: "קביעת שיעור", art: "event_available", rows: [
                ["event", "בחירת זמן", "בוחרים יום ושעה פנויה ביומן."],
                ["tune", "פרטי השיעור", "בוחרים משך שיעור, מקצוע ומקום."],
                ["hourglass_top", "שיעור לאותו יום", "נשלח לאישורו של המורה לפני שהשיעור נקבע."],
                ["event_repeat", "שיעור קבוע", "אפשר לבקש את אותה שעה כל שבוע, בכפוף לאישור המורה."]
            ]
        },
        {
            title: "עריכת שיעור שנקבע", art: "edit_calendar", rows: [
                ["swap_horiz", "העברה", "לוחצים על השיעור ובוחרים זמן אחר ביומן."],
                ["edit", "שינוי פרטים", "משך, מקצוע, מקום, הערה למורה וקבצים."],
                ["event_available", "ביטול ללא עלות", `עד ${hours} שעות לפני תחילת השיעור.`],
                ["payments", "ביטול מאוחר", "דרך אופק. פחות מ-6 שעות לפני: 50 ₪. פחות משעתיים לפני: 100 ₪."]
            ]
        },
        {
            title: "רשימת המתנה והתראות", art: "notifications_active", rows: [
                ["group_add", "שעה תפוסה", "אפשר להצטרף לרשימת ההמתנה של אותה שעה."],
                ["schedule", "כשהשעה מתפנה", "הראשון ברשימה מקבל הודעה, והשעה שמורה לו למשך שעה."],
                ["notifications", "התראות", "מומלץ להפעיל התראות כדי לקבל את ההודעה בזמן."]
            ]
        },
        {
            title: "התקנה במסך הבית", art: "install_mobile", rows: [
                ["phone_iphone", "באייפון (Safari)", "כפתור השיתוף בתחתית המסך, ואז \"הוספה למסך הבית\"."],
                ["android", "באנדרואיד (Chrome)", "התפריט בפינה העליונה, ואז \"הוספה למסך הבית\" או \"התקנת אפליקציה\"."],
                ["touch_app", "מעכשיו", "ScheduleMe נפתח מהמסך הבית כמו אפליקציה. ההסבר נמצא גם בתפריט."]
            ]
        }
    ];
}

const rowsView = rows => h("div", { class: "guide-pages" }, rows.map(([ic, name, text]) =>
    h("div", { class: "guide-page" }, h("span", { class: "guide-badge" }, icon(ic)),
        h("div", {}, h("div", { class: "guide-name" }, name), h("div", { class: "guide-sub" }, text)))));

export function showGuide() {
    const list = steps();
    const last = list.length - 1;
    const pushOn = pushState() === "on";
    let i = 0, close;

    // כל השלבים יושבים זה על זה באותו תא: הגובה = של השלב הגבוה, כך שהחלון לא משנה גודל במעבר
    const slides = list.map(s => h("section", { class: "guide-slide" },
        s.art ? h("div", { class: "guide-art" }, icon(s.art)) : null,
        h("div", { class: "sheet-title guide-title" }, s.title),
        s.text ? h("p", { class: "guide-text" }, s.text) : null,
        s.rows ? rowsView(s.rows) : null));
    const dots = list.map(() => h("i"));
    const back = h("button", { class: "btn quiet", onclick: () => i === 0 ? finish() : go(i - 1) });
    const next = h("button", { class: "btn primary", onclick: () => i < last ? go(i + 1) : finish(true) });

    const handle = h("div", { class: "sheet-grab" }, h("div", { class: "handle" }));
    const stage = h("div", { class: "guide-stage" }, slides);
    const panel = h("div", { class: "sheet guide-sheet" }, handle, stage,
        h("div", { class: "guide-dots" }, dots),
        h("div", { class: "guide-buttons" }, back, next));

    // השלב הנוכחי במרכז; מה שעבר זז ימינה ומה שעוד לא הגיע מחכה משמאל (קריאה מימין לשמאל)
    function go(n) {
        i = n;
        slides.forEach((s, k) => {
            s.classList.toggle("on", k === n);
            s.classList.toggle("before", k < n);
            s.inert = k !== n;
        });
        dots.forEach((d, k) => d.classList.toggle("on", k === n));
        back.textContent = n === 0 ? "דילוג" : "חזרה";
        next.textContent = n < last ? "הבא" : (pushOn ? "סיום" : "הפעלת התראות");
    }

    const keys = e => {
        if (e.key === "ArrowLeft" && i < last) go(i + 1);
        else if (e.key === "ArrowRight" && i > 0) go(i - 1);
    };

    async function finish(done = false) {
        document.removeEventListener("keydown", keys);
        close();
        if (done && !pushOn) await enablePush();
    }

    // החלקה הצידה במגע: ימינה = הבא, שמאלה = חזרה
    let sx = null, sy = 0;
    stage.addEventListener("touchstart", e => { sx = e.touches[0].clientX; sy = e.touches[0].clientY; }, { passive: true });
    stage.addEventListener("touchend", e => {
        if (sx == null) return;
        const dx = e.changedTouches[0].clientX - sx, dy = e.changedTouches[0].clientY - sy;
        sx = null;
        if (Math.abs(dx) < 50 || Math.abs(dx) < Math.abs(dy) * 1.5) return;
        if (dx > 0 && i < last) go(i + 1);
        else if (dx < 0 && i > 0) go(i - 1);
    });
    document.addEventListener("keydown", keys);

    go(0);
    close = openPanel(panel, handle, () => document.removeEventListener("keydown", keys));
}

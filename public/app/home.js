// ==========================================
// מסך הבית: ברכה לפי השעה + התאריך, "השיעור הבא שלך" (פרטים, הערות וקבצים, הודעה לאופק),
// שיעורי הבית האחרונים וסיכום השיעור האחרון
// ==========================================
import { api } from "./firebase.js";
import { h, icon, sheet, spinner, israelNow, addDays, toMinutes, fromMinutes, dayOfWeek, dm, HEB_DAYS, HEB_MONTHS, lengthText } from "./ui.js";
import { state, lessonTitle } from "./state.js";
import { screen, go } from "./main.js";
import { openInCalendar, editLessonNote } from "./calendar.js";
import { whatsApp, refreshUnread } from "./menu.js";
import { pushBanner } from "./push.js";
import { addToCalendar } from "./calexport.js";
import { detailRows, detailTitle } from "./details.js";
import { showGuideIfFirstTime } from "./guide.js";

const firstName = n => String(n || "").trim().split(/\s+/)[0] || "";

function greeting() {
    const hour = Math.floor(israelNow().minutes / 60);
    return hour >= 5 && hour < 12 ? "בוקר טוב" : hour >= 12 && hour < 17 ? "צהריים טובים" : "ערב טוב";
}

/** "יום ראשון, 6 בדצמבר 2026" */
function todayText() {
    const d = israelNow().date;
    return `יום ${HEB_DAYS[dayOfWeek(d)]}, ${Number(d.slice(8, 10))} ב${HEB_MONTHS[Number(d.slice(5, 7)) - 1]} ${d.slice(0, 4)}`;
}

/** "היום" / "מחר" / "יום שלישי · 15/12" */
function dayTag(date) {
    const today = israelNow().date;
    if (date === today) return "היום";
    if (date === addDays(today, 1)) return "מחר";
    return `יום ${HEB_DAYS[dayOfWeek(date)]} · ${dm(date)}`;
}

const range = l => `${l.StartTimeString}–${fromMinutes(toMinutes(l.StartTimeString) + l.DurationMinutes)}`;

export async function renderHome() {
    const p = state.profile || {};
    const cards = h("div", { class: "home-cards" }, spinner());
    screen("ScheduleMe", h("div", {},
        pushBanner(),
        h("div", { class: "hello" },
            h("h2", {}, `${greeting()}${firstName(p.FullName) ? ", " + firstName(p.FullName) : ""}`),
            h("div", { class: "hello-date" }, todayText())),
        cards), { tab: "home" });
    refreshUnread();

    // תמונת מצב של המסך האחרון, שמורה בדפדפן: מציירים אותה מיד ומרעננים מהשרת ברקע
    const key = "home_snapshot_" + (state.user && state.user.uid);
    let showing = false;
    try {
        const snap = JSON.parse(localStorage.getItem(key) || "null");
        if (snap) { paintHome(cards, { status: "fulfilled", value: { days: { x: snap.lessons } } }, { status: "fulfilled", value: snap.notes }); showing = true; }
    } catch { }

    const now = israelNow();
    const [sched, notes] = await Promise.allSettled([
        api.getSchedule(now.date, addDays(now.date, Math.max(state.rules.maxDaysAhead || 14, 14))),
        api.myLessonNotes()
    ]);
    if (!cards.isConnected) return; // עברו למסך אחר בינתיים
    const ok = sched.status === "fulfilled" && notes.status === "fulfilled";
    // אין רשת אבל כבר מוצג המסך השמור: משאירים אותו במקום הודעת שגיאה
    if (!ok && showing) return;
    if (ok) {
        try {
            const lessons = Object.values(sched.value.days || {}).flat().filter(l => l.IsMine);
            localStorage.setItem(key, JSON.stringify({ lessons, notes: notes.value.slice(0, 10) }));
        } catch { }
    }
    paintHome(cards, sched, notes);
    showGuideIfFirstTime(); // "איך זה עובד" - פעם אחת, אחרי שהחוקים (שעות הביטול) נטענו
}

function paintHome(cards, sched, notes) {
    const now = israelNow();
    const parts = [];
    const list = notes.status === "fulfilled" ? notes.value : [];
    const hwText = n => (n.Homework && n.Homework.trim()) || (n.Worksheets && n.Worksheets.length ? "דף עבודה: " + n.Worksheets.map(w => w.Title).join(", ") : "");
    const hw = list.find(hwText);
    const hwCard = hw ? h("button", { class: "card home-hw mini-card", onclick: () => go("lessons") },
        h("div", { class: "meta" }, icon("assignment"), "שיעורי בית"),
        h("div", { class: "clamp3 mini-text" }, hwText(hw)),
        h("div", { class: "mini-sub" }, hw.Subject || "")) : null;
    if (sched.status === "fulfilled") {
        const res = sched.value;
        if (res.rules) Object.assign(state.rules, res.rules);
        const mine = Object.values(res.days || {}).flat().filter(l => l.IsMine)
            .filter(l => l.DateString > now.date || toMinutes(l.StartTimeString) + l.DurationMinutes > now.minutes)
            .sort((a, b) => (a.DateString + a.StartTimeString).localeCompare(b.DateString + b.StartTimeString));
        parts.push(mine[0] ? nextCard(mine[0]) : noLessonCard());
        // שני כרטיסים קטנים: שיעורי בית + כמה שיעורים בשבועיים הקרובים
        const count = mine.filter(l => l.DateString < addDays(now.date, 14)).length;
        const countCard = h("button", { class: "card mini-card", onclick: () => go("lessons") },
            h("div", { class: "meta" }, icon("calendar_month"), "בשבועיים הקרובים"),
            h("div", { class: "mini-big" }, count === 1 ? "שיעור אחד" : `${count} שיעורים`),
            h("div", { class: "more" }, "ללוח השיעורים"));
        parts.push(h("div", { class: `mini-grid${hwCard ? "" : " single"}` }, hwCard, countCard));
    } else {
        parts.push(h("div", { class: "card" }, h("p", { class: "muted" }, "לא הצלחנו לטעון את השיעורים. בדקו את החיבור."),
            h("button", { class: "btn secondary", onclick: renderHome }, "נסו שוב")));
        if (hwCard) parts.push(hwCard);
    }
    const sum = list.find(n => n.Summary && n.Summary.trim());
    if (sum) parts.push(h("button", { class: "card summary-card", onclick: () => go("lessons") },
        h("div", { class: "meta" }, icon("menu_book"), `סיכום השיעור האחרון · ${noteWhen(sum)}`),
        h("div", { class: "clamp3" }, sum.Summary),
        h("div", { class: "more" }, "לסיכום המלא")));
    cards.replaceChildren(...parts);
}

const noteWhen = n => `${n.KidId && n.StudentName ? n.StudentName + " · " : ""}${n.Subject} · יום ${HEB_DAYS[dayOfWeek(n.DateString)]} ${dm(n.DateString)}`;

/** הכותרת הגדולה: "היום" / "מחר" / "יום חמישי" */
function dayTitle(date) {
    const today = israelNow().date;
    if (date === today) return "היום";
    if (date === addDays(today, 1)) return "מחר";
    return `יום ${HEB_DAYS[dayOfWeek(date)]}`;
}

/** מתחת לכותרת: "יום שלישי, 8 בדצמבר" (היום/מחר) או "10 בדצמבר" */
function dateLine(date) {
    const dayMonth = `${Number(date.slice(8, 10))} ב${HEB_MONTHS[Number(date.slice(5, 7)) - 1]}`;
    return date <= addDays(israelNow().date, 1) ? `יום ${HEB_DAYS[dayOfWeek(date)]}, ${dayMonth}` : dayMonth;
}

/**
 * הכרטיס הבולט: היום/מחר/שם היום בגדול (בלי המקצוע - התלמידים יודעים מה הם לומדים), התאריך מתחת,
 * שם הילד (אצל הורה), השעה, ושלושה כפתורים (פרטים · הערות · הודעה)
 */
function nextCard(l) {
    const today = israelNow().date;
    const metas = [
        l.Pending ? h("span", { class: "meta" }, icon("hourglass_top"), l.MoveFrom ? "העברה ממתינה לאישור" : "ממתין לאישור של אופק") : null,
        l.KidId && l.StudentName ? h("span", { class: "meta" }, icon("person"), l.StudentName) : null,
        h("span", { class: "meta" }, icon("schedule"), h("bdi", { dir: "ltr" }, range(l))),
        h("span", { class: "meta" }, icon(l.IsOnline ? "videocam" : "home"), l.IsOnline ? "אונליין" : "פרונטלי"),
        l.IsRecurring ? h("span", { class: "meta" }, icon("repeat"), "קבוע")
            : l.RecurringRequested ? h("span", { class: "meta" }, icon("hourglass_top"), "בקשה לשיעור קבוע") : null,
        (l.Files || []).length ? h("span", { class: "meta" }, icon("attach_file"), `${l.Files.length} קבצים`) : null
    ];
    const join = l.IsOnline && l.OnlineLink && l.DateString === today
        ? h("button", { class: "hero-btn main", onclick: () => window.open(l.OnlineLink, "_blank") }, icon("videocam"), "הצטרפות לשיעור") : null;
    return h("div", { class: "hero-card" },
        h("div", { class: "next-head" }, h("span", { class: "hero-label" }, "השיעור הבא שלך")),
        h("div", { class: "hero-title hero-day" }, dayTitle(l.DateString)),
        h("div", { class: "hero-date" }, dateLine(l.DateString)),
        h("div", { class: "meta-row" }, metas),
        h("div", { class: "hero-actions" },
            h("button", { class: "hero-btn main", onclick: () => details(l) }, icon("info"), "פרטים"),
            h("button", { class: "hero-btn", onclick: async () => { await editLessonNote(l); renderHome(); } }, icon("edit_note"), "הערות"),
            h("button", { class: "hero-btn", onclick: () => whatsApp(`היי אופק, לגבי השיעור ב${dayTag(l.DateString).replace(" · ", " ")} בשעה ${l.StartTimeString}: `) }, icon("chat"), "הודעה")),
        join);
}

function noLessonCard() {
    return h("div", { class: "card next-card" },
        h("h3", {}, "השיעור הבא שלך"),
        h("p", { class: "muted" }, "אין שיעורים מתוכננים כרגע."),
        h("button", { class: "btn primary", onclick: () => go("calendar") }, "לקביעת שיעור"));
}

/** "פרטי השיעור" (גם מ"השיעורים שלי"): הפרטים, הצטרפות, הוספה ליומן, וביטול/העברה ביומן */
export async function details(l) {
    const opts = [];
    if (l.IsOnline && l.OnlineLink) opts.push({ text: "הצטרפות לשיעור", icon: "videocam", value: "link" });
    opts.push({ text: "הוספה ליומן שלי", icon: "event", value: "add" });
    opts.push({ text: "ביטול או העברת השיעור", icon: "calendar_month", value: "cal" });
    const choice = await sheet(detailTitle(l), opts, "סגירה", detailRows(l));
    if (choice === "cal") openInCalendar(l);
    else if (choice === "add") addToCalendar(l);
    else if (choice === "link") window.open(l.OnlineLink, "_blank");
}

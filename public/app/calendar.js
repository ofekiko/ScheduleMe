// ==========================================
// היומן: ימי השבוע, השיעורים שלי, ושעות פנויות/תפוסות. כל החוקים נבדקים שוב בשרת.
// ==========================================
import { api, saveLessonNote, emailTeacher, saveLastBooking } from "./firebase.js";
import {
    h, icon, alertBox, confirmBox, sheet, toast, spinner, busy, withBusy,
    israelNow, addDays, dayOfWeek, weekStart, toMinutes, fromMinutes, dm, dayName, HEB_DAY_LETTERS, HEB_DAYS, HEB_MONTHS, lengthText, formSheet
} from "./ui.js";
import { state, kidList, isFamily, lessonTitle } from "./state.js";
import { screen } from "./main.js";
import { noteAndFilesSheet, saveLessonFiles } from "./lessons.js";
import { addToCalendar } from "./calexport.js";
import { detailRows, detailTitle } from "./details.js";

const cal = {
    selected: null,          // "YYYY-MM-DD"
    days: {},                // date -> entries
    loadedWeeks: new Set(),  // תחילת שבוע שנטען
    waitlist: new Set(),
    waitTimes: {},           // date -> { Start, Duration } (השעה והאורך שביקשו; הרשמה ישנה ליום שלם - לא כאן)
    moving: null,            // שיעור שמעבירים
    vacations: {},           // id -> { From, To, Note } (חופשות של המורה - היומן סגור בהן)
    cancelMinHours: 4
};

/** טווח הטעינה: מתחילת השבוע הנוכחי ועד סוף השבוע של עוד שבועיים (בקשה אחת), או שבוע בודד מחוץ לטווח. */
function rangeFor(date) {
    const today = israelNow().date;
    const first = weekStart(today), last = weekStart(addDays(today, 14)), week = weekStart(date);
    return week >= first && week <= last ? [first, addDays(last, 6)] : [week, addDays(week, 6)];
}

function apply(result, from, to) {
    if (result.rules) Object.assign(state.rules, result.rules);
    cal.cancelMinHours = result.cancelMinHours ?? state.rules.cancelMinHours;
    if (result.prices) cal.prices = result.prices; // המחיר לכל אורך שיעור (לתלמיד הזה)
    for (const [d, entries] of Object.entries(result.days || {})) { cal.days[d] = entries; cal.waitlist.delete(d); delete cal.waitTimes[d]; }
    for (const d of result.waitlistDates || []) cal.waitlist.add(d);
    Object.assign(cal.waitTimes, result.waitlistTimes || {});
    for (const v of result.vacations || []) cal.vacations[v.id || v.From] = v;
    for (let w = from; w <= to; w = addDays(w, 7)) cal.loadedWeeks.add(w);
}

async function reload() {
    const [from, to] = rangeFor(cal.selected);
    try {
        const result = await api.getSchedule(from, to);
        cal.days = {}; cal.loadedWeeks.clear(); cal.vacations = {};
        apply(result, from, to);
    } catch (e) {
        await alertBox("היומן לא נטען", e.message || "בדקו את החיבור ונסו שוב.");
    }
    draw();
}

/** היומן השתנה (גם ממכשיר אחר): טוענים מחדש בשקט, בלי הודעת שגיאה. */
export async function refreshCalendar() {
    const [from, to] = rangeFor(cal.selected);
    try {
        const result = await api.getSchedule(from, to);
        cal.days = {}; cal.loadedWeeks.clear(); cal.vacations = {};
        apply(result, from, to);
        draw();
    } catch { }
}

async function ensureWeek(date) {
    if (cal.loadedWeeks.has(weekStart(date))) return draw();
    draw();
    const [from, to] = rangeFor(date);
    try { apply(await api.getSchedule(from, to), from, to); }
    catch (e) { await alertBox("היומן לא נטען", e.message || "בדקו את החיבור ונסו שוב."); }
    draw();
}

const entriesFor = d => cal.days[d] || [];
const sameLesson = (a, b) => a.IsMine && a.DateString === b.DateString && a.StartTimeString === b.StartTimeString &&
    a.Id === b.Id && a.RecurringId === b.RecurringId;

// ---------------- המסך ----------------

let body;

let pendingOpen = null;

/** מ"השיעורים שלי": עוברים ליומן ופותחים בו את השיעור (העברה, ביטול, קבצים - הכל כרגיל). */
export function openInCalendar(lesson) {
    pendingOpen = lesson;
    location.hash = "#/calendar";
}

export function renderCalendar() {
    const openLesson = pendingOpen;
    pendingOpen = null;
    if (!cal.selected) cal.selected = israelNow().date;
    if (openLesson) cal.selected = openLesson.DateString;
    body = h("div", { class: "cal-body" });
    onSwipe(body, next => { shiftWeek(next ? 1 : -1); slideIn(next); });
    const head = header();
    screen(monthBtn, body, { tab: "calendar", header: head });
    const ready = cal.loadedWeeks.has(weekStart(cal.selected));
    draw();
    const done = ready ? ensureWeek(cal.selected) : reload();
    if (openLesson) done.then(() => {
        const match = entriesFor(openLesson.DateString).find(l => sameLesson(l, openLesson)) || openLesson;
        onLessonTapped(match);
    });
    if (ready) reload(); // מרעננים ברקע (שינויים מאז הטעינה האחרונה)
}

let headEl, monthBtn;
function header() {
    // שורה עליונה (בסרגל של ☰): החודש ⌄ פותח בחירת יום
    monthBtn = h("button", { class: "cal-month", "aria-label": "בחירת יום", onclick: pickDate });
    headEl = h("header", { class: "cal-head" });
    onSwipe(headEl, next => shiftWeek(next ? 7 : -7));
    drawHeader();
    return headEl;
}

const monthText = d => `${HEB_MONTHS[Number(d.slice(5, 7)) - 1]} ${d.slice(0, 4)}`;

/** קפיצה ליום מסוים (מ"חזרה להיום" או מבחירת יום בלוח השנה). */
function goTo(d) {
    cal.selected = d;
    drawHeader();
    ensureWeek(d);
}

const vacationOn = d => Object.values(cal.vacations).find(v => v.From <= d && d <= v.To) || null;

/** "20.12 – 27.12" (מימין לשמאל), או "14.1" ליום אחד. */
const vacRange = v => v.From === v.To ? dm(v.From) : `‏${dm(v.From)}‏ – ‏${dm(v.To)}‏`;

/** יום חסום (חופשה של המורה): רק "לא ניתן לקבוע שיעורים" וממתי אפשר שוב - בלי סיבה. */
function vacationCard(v) {
    let reopen = addDays(v.To, 1);
    if (dayOfWeek(reopen) === 6) reopen = addDays(reopen, 1);
    return h("div", { class: "vac-card" },
        h("div", { class: "vac-emoji" }, icon("event_busy")),
        h("div", { class: "vac-title" }, "לא ניתן לקבוע שיעורים"),
        h("div", { class: "vac-text" }, `היומן סגור ${v.From === v.To ? "ב-" : "מ-"}${vacRange(v)}.`),
        h("div", { class: "vac-text" }, `אפשר לקבוע שוב מ-${dm(reopen)}.`));
}

function drawHeader() {
    const s = cal.selected;
    const today = israelNow().date;
    const ws = weekStart(s);
    const days = h("div", { class: "days" });
    for (let i = 0; i < 7; i++) {
        const d = addDays(ws, i);
        const hasMine = entriesFor(d).some(l => l.IsMine);
        const cls = ["day", d === s ? "sel" : "", d < today ? "past" : "", i === 6 ? "sat" : "", i !== 6 && vacationOn(d) ? "vac" : ""].join(" ");
        days.append(h("button", { class: cls, onclick: () => { if (d === cal.selected) return; const dir = d > cal.selected ? 1 : -1; cal.selected = d; drawHeader(); draw(); softIn(body, dir); } },
            h("span", { class: "dn" }, HEB_DAY_LETTERS[i]),
            h("span", { class: "dd" }, Number(d.slice(8))),
            hasMine ? h("span", { class: "dot" }) : null));
    }
    monthBtn.replaceChildren(h("h1", {}, monthText(s)), icon("expand_more"));
    // סרגל הימים, ובקצוות חיצים לשבוע קודם/הבא (בעברית "קודם" מימין)
    headEl.replaceChildren(h("div", { class: "cal-week" },
        h("button", { class: "week-arrow", "aria-label": "שבוע קודם", onclick: () => shiftWeek(-7) }, icon("chevron_right")),
        days,
        h("button", { class: "week-arrow", "aria-label": "שבוע הבא", onclick: () => shiftWeek(7) }, icon("chevron_left"))));
}

/** לוח שנה של חודש: היום במסגרת, ימים שעברו ושבתות באפור. בחירה ביום סוגרת את החלון וקופצת אליו. */
function pickDate() {
    const today = israelNow().date;
    let month = cal.selected.slice(0, 7) + "-01";
    const title = h("div", { class: "mp-title" });
    const grid = h("div", { class: "mp-grid" });
    const content = h("div", { class: "month-picker" },
        h("div", { class: "mp-head" },
            h("button", { class: "mp-nav", "aria-label": "חודש קודם", onclick: () => move(-1) }, icon("chevron_right")),
            title,
            h("button", { class: "mp-nav", "aria-label": "חודש הבא", onclick: () => move(1) }, icon("chevron_left"))),
        grid);
    function move(n) {
        const [y, m] = month.split("-").map(Number);
        const dt = new Date(Date.UTC(y, m - 1 + n, 1));
        month = dt.toISOString().slice(0, 10);
        drawMonth();
    }
    function drawMonth() {
        title.textContent = monthText(month);
        grid.replaceChildren(...["א", "ב", "ג", "ד", "ה", "ו", "ש"].map(x => h("span", { class: "mp-h" }, x)));
        for (let i = 0; i < dayOfWeek(month); i++) grid.append(h("span"));
        for (let d = month; d.slice(0, 7) === month.slice(0, 7); d = addDays(d, 1)) {
            const off = d < today || dayOfWeek(d) === 6;
            const cls = ["mp-day", off ? "off" : "", d === today ? "today" : "", d === cal.selected ? "sel" : ""].join(" ");
            const day = d;
            grid.append(off ? h("span", { class: cls }, Number(d.slice(8)))
                : h("button", { class: cls, onclick: () => { content.closest(".sheet").querySelector(".sheet-cancel").click(); goTo(day); } }, Number(d.slice(8))));
        }
    }
    drawMonth();
    sheet("בחירת יום", [], "סגירה", content);
}

/**
 * החלקה הצידה (מגע): על השעות - יום, על סרגל הימים - שבוע.
 * בעברית הבא משמאל: האצבע זזה ימינה = הבא (כמו החצים, וכמו באפליקציה).
 */
function onSwipe(el, fn) {
    let sx = null, sy = 0, st = 0, multi = false;
    el.addEventListener("touchstart", e => {
        multi = e.touches.length > 1;
        const t = e.touches[0];
        sx = t.clientX; sy = t.clientY; st = Date.now();
    }, { passive: true });
    el.addEventListener("touchend", e => {
        if (multi || sx === null || e.touches.length) return;
        const t = e.changedTouches[0], dx = t.clientX - sx, dy = t.clientY - sy;
        sx = null;
        if (Math.abs(dx) > 60 && Math.abs(dx) > 1.7 * Math.abs(dy) && Date.now() - st < 800) fn(dx > 0);
    }, { passive: true });
}

let lastChipToday = null; // האם בציור הקודם היינו על היום (לדהייה של "היום")

// "היום": היומן מצויר מחדש כמה פעמים מיד אחרי הכניסה (מהשמור, מהשרת, עדכון חי), והכפתור מוחלף.
// לחיצה שהתחילה על הכפתור הישן ונגמרה על החדש לא נחשבת "click" - לכן סופרים לחיצה לפי pointerdown/pointerup.
let todayDown = null;
document.addEventListener("pointerdown", e => {
    todayDown = e.target.closest && e.target.closest(".today-chip") ? { x: e.clientX, y: e.clientY, t: Date.now() } : null;
}, { capture: true, passive: true });
function todayTap(e, go) {
    const d = todayDown; todayDown = null;
    if (d && Math.hypot(e.clientX - d.x, e.clientY - d.y) < 14 && Date.now() - d.t < 900) go();
}

/** תחושה של מעבר יום: התוכן נכנס מהצד שאליו החליקו. */
function slideIn(next) {
    body.classList.remove("slide-next", "slide-prev");
    void body.offsetWidth; // מאפס את האנימציה
    body.classList.add(next ? "slide-next" : "slide-prev");
}

/** מעביר את היומן ב-n ימים (7 = שבוע). */
function shiftWeek(n) {
    cal.selected = addDays(cal.selected, n);
    drawHeader();
    ensureWeek(cal.selected);
    softIn(headEl.querySelector(".days"), n > 0 ? 1 : -1);
    softIn(body, n > 0 ? 1 : -1);
}

/** מעבר עדין: התוכן החדש מופיע בדהייה ותזוזה קטנה מהכיוון שאליו עברו (קדימה = משמאל, בעברית). */
function softIn(el, dir) {
    if (!el || !el.animate || matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    el.animate([{ opacity: 0, transform: `translateX(${dir > 0 ? -12 : 12}px)` }, { opacity: 1, transform: "none" }],
        { duration: 200, easing: "cubic-bezier(.3,.7,.2,1)" });
}

/** אורך שיעור (כולל ההפסקה) שמתחיל ב-start לא חופף לאף שיעור/חסימה - אותו חוק כמו בשרת. */
const fits = (busy, start, minutes) => {
    const end = start + minutes + state.rules.breakMinutes;
    return !busy.some(b => start < b.end && b.start < end);
};

function lastSlot(date) {
    const r = state.rules;
    return dayOfWeek(date) === 5 ? Math.min(r.lastStart, r.fridayEnd - 60 - r.breakMinutes) : r.lastStart;
}

function draw() {
    if (!body || !body.isConnected) return; // היומן לא מוצג (למשל עריכת הערה ממסך הבית)
    if (!body) return;
    drawHeader();
    body.replaceChildren();
    const s = cal.selected, r = state.rules;

    // שורת היום מתחת לשבוע: מימין "היום" (כפתור כשנבחר יום אחר, סימון בלי מסגרת כשנמצאים על היום),
    // משמאל היום שנבחר במילים. תמיד באותו גובה, כדי שהשעות לא יזוזו.
    const todayDate = israelNow().date;
    const isToday = s === todayDate;
    const dayWords = `יום ${HEB_DAYS[dayOfWeek(s)]}, ${Number(s.slice(8, 10))} ב${HEB_MONTHS[Number(s.slice(5, 7)) - 1]}`;
    // המסגרת של "היום" מופיעה / נעלמת בדהייה רק כשהמצב השתנה (ולא בכל ציור מחדש של היומן)
    const fade = lastChipToday !== null && lastChipToday !== isToday ? " fade" : "";
    lastChipToday = isToday;
    body.append(h("div", { class: "day-bar" },
        isToday ? h("span", { class: "today-chip is-today" + fade }, icon("today"), "היום")
            : h("button", { class: "today-chip" + fade, onpointerup: e => todayTap(e, () => { slideIn(todayDate > s); goTo(todayDate); }),
                onclick: e => { if (e.detail === 0) { slideIn(todayDate > s); goTo(todayDate); } } }, icon("today"), "היום"),
        h("span", { class: "day-words" }, dayWords)));

    if (cal.moving) {
        body.append(h("div", { class: "banner info" }, icon("swap_horiz"),
            h("span", { style: "flex:1" }, `בחרו זמן חדש ל${lessonTitle(cal.moving)}${cal.moving.IsRecurring ? " (רק לשבוע הזה)" : ""} מ-${dm(cal.moving.DateString)} ${cal.moving.StartTimeString}. אפשר לעבור בין ימים ושבועות.`),
            h("button", { class: "round-btn danger", style: "height:34px", onclick: () => { cal.moving = null; draw(); } }, "ביטול")));
    }

    if (dayOfWeek(s) === 6) {
        body.append(h("div", { class: "empty" }, icon("weekend"), "שבת - אין שיעורים היום"));
        return;
    }
    if (!cal.loadedWeeks.has(weekStart(s))) { body.append(spinner()); return; }

    const now = israelNow();
    let todays = entriesFor(s);
    let movingFrom = null, hasLessonToday;
    const kids = kidList();
    if (cal.moving) {
        movingFrom = (todays.find(l => sameLesson(l, cal.moving)) || {}).StartTimeString || null;
        todays = todays.filter(l => !sameLesson(l, cal.moving));
        hasLessonToday = todays.some(l => l.IsMine && (l.KidId || null) === (cal.moving.KidId || null));
    } else {
        hasLessonToday = isFamily() && kids.length
            ? kids.every(([id]) => todays.some(l => l.IsMine && l.KidId === id))
            : todays.some(l => l.IsMine);
    }
    const pastDay = s < now.date;
    const tooFar = s > addDays(now.date, r.maxDaysAhead);

    if (cal.waitlist.has(s)) {
        const w = cal.waitTimes[s];
        body.append(h("button", { class: "banner warn", onclick: () => leaveWaitlist(s) }, icon("notifications_active"),
            w ? `נרשמת לרשימת ההמתנה לשעה ${w.Start} (${lengthText(w.Duration)}) - נודיע לך כשהיא תתפנה. (לחיצה להסרה)`
              : "נרשמת לרשימת ההמתנה ליום הזה - נודיע לך אם יתפנה מקום. (לחיצה להסרה)"));
    }

    // ---- השיעורים שלי ----
    const mine = todays.filter(l => l.IsMine).sort((a, b) => a.StartTimeString.localeCompare(b.StartTimeString));
    if (mine.length) {
        body.append(h("div", { class: "section-label" }, mine.length === 1 && !mine[0].KidId ? "השיעור שלי" : "השיעורים שלי"));
        for (const l of mine) body.append(lessonCard(l, () => onLessonTapped(l)));
    }

    const vac = !pastDay && vacationOn(s);
    if (vac) { body.append(vacationCard(vac)); return; }

    if (pastDay || tooFar || (hasLessonToday && !cal.moving)) {
        const text = pastDay ? "היום הזה כבר עבר." : tooFar ? `אפשר לקבוע עד ${r.maxDaysAhead} ימים מראש.`
            : isFamily() ? "לכל הילדים כבר יש שיעור ביום הזה." : "כבר יש לך שיעור ביום הזה.";
        body.append(mine.length ? h("p", { style: "color:var(--muted);font-size:14px" }, text)
            : h("div", { class: "empty" }, icon(pastDay ? "history" : "event_busy"), text));
        return;
    }

    // ---- השעות ----
    const busy = todays.map(l => ({ start: toMinutes(l.StartTimeString), end: toMinutes(l.StartTimeString) + l.DurationMinutes + r.breakMinutes }));
    cal.busy = busy;
    // בוקר / צהריים / ערב - כל אחד בשורה משלו, 4 שעות בשורה, רק השעות הפנויות (כל חצי שעה).
    // לחיצה על שעה בוחרת אותה, והכפתור למטה ("קביעת שיעור ב-18:00") ממשיך לקביעה / להעברה.
    const groups = [["בוקר", "wb_sunny", 0, 720], ["צהריים", "light_mode", 720, 1020], ["ערב", "dark_mode", 1020, 1440]];
    const moveLen = 60; // גם בהעברה: כל זמן שנכנס בו שיעור של שעה (את האורך בוחרים מחדש אחרי הלחיצה)
    let free = 0;
    const secs = h("div", { class: "slot-secs" });
    const cta = h("button", { class: "slot-cta", hidden: true });
    let picked = null;
    const pick = (btn, time, shown) => {
        // לחיצה נוספת על אותה שעה מבטלת את הבחירה
        if (picked === time) { btn.classList.remove("sel"); picked = null; cta.hidden = true; cta.parentElement?.classList.remove("has-cta"); return; }
        secs.querySelectorAll(".slot.sel").forEach(b => b.classList.remove("sel"));
        btn.classList.add("sel");
        picked = time;
        cta.hidden = false;
        cta.parentElement?.classList.add("has-cta"); // מקום מתחת לשעות, שהכפתור הצף לא יסתיר אותן
        cta.replaceChildren(icon(cal.moving ? "swap_horiz" : "event_available"), cal.moving ? `העברה ל-${shown}` : `קביעת שיעור ב-${shown}`);
    };
    cta.onclick = () => { if (picked) cal.moving ? onMoveTarget(picked) : onFreeSlot(picked); };
    for (const [title, ic, from, to] of groups) {
        const wrap = h("div", { class: "slot-wrap" });
        let n = 0;
        for (const t of studentSlotTimes(s)) {
            if (t < from || t >= to) continue;
            // היום: רק שעות שעוד לא הגיעו (שיעור לאותו יום הוא בקשה שאופק מאשר)
            if (s === now.date && t <= now.minutes) continue;
            const time = fromMinutes(t), shown = time.replace(/^0/, "");
            if (time === movingFrom) { wrap.append(h("div", { class: "slot here" }, shown)); n++; continue; }
            // שעה תפוסה לא מוצגת - גם אם אפילו שיעור של שעה שמתחיל כאן היה נתקע בשיעור הבא
            if (!fits(busy, t, moveLen)) continue;
            free++; n++;
            const btn = h("button", { class: "slot", onclick: () => pick(btn, time, shown) }, shown);
            wrap.append(btn);
        }
        // כל חלק ביום במסגרת לבנה דקה עם פינות מעוגלות
        secs.append(h("div", { class: "slot-frame" }, h("div", { class: "slot-sec" }, icon(ic), n ? title : `${title} · אין שעות פנויות`), n ? wrap : null));
    }
    // התאריך כבר מופיע בשורת היום שמעל השעות (day-bar), אז כאן רק השעות עצמן
    if (free) body.append(secs);
    else body.append(h("div", { class: "banner info", style: "margin-top:12px" }, icon("event_busy"), "אין שעות פנויות ביום הזה."));
    // מתחת לשעות: "אין שעה מתאימה?" + כניסה לרשימת ההמתנה (לא בזמן העברת שיעור)
    if (!cal.moving) body.append(h("div", { class: "wait-cta" },
        h("div", { class: "wait-cta-q" }, free ? "אין שעה מתאימה?" : "רוצה שנודיע לך כשמשהו מתפנה?"),
        h("button", { class: "wait-cta-btn", onclick: openWaitlist }, icon("notifications"), "כניסה לרשימת המתנה")));
    if (free) body.append(cta);
}

/** השעות שתלמיד רואה: כל חצי שעה (או לפי גודל המשבצת, אם הוא גדול מזה), משעה עגולה או חצי. */
function studentSlotTimes(date) {
    const r = state.rules, step = Math.max(30, r.slotMinutes), out = [];
    for (let t = Math.ceil(r.dayStart / step) * step; t <= lastSlot(date); t += step) out.push(t);
    return out;
}

export function lessonCard(l, onclick, past = false) {
    const meta = [h("span", { class: "meta" }, icon("schedule"), lengthText(l.DurationMinutes))];
    if (l.Pending) meta.unshift(h("span", { class: "meta warn" }, icon("hourglass_top"), l.MoveFrom ? `העברה מ-${l.MoveFrom} · ממתין לאישור` : "ממתין לאישור של אופק"));
    if (l.IsRecurring) meta.push(h("span", { class: "meta" }, icon("repeat"), "קבוע"));
    else if (l.RecurringRequested) meta.push(h("span", { class: "meta" }, icon("hourglass_top"), "בקשה לשיעור קבוע"));
    if (l.IsOnline) meta.push(h("span", { class: "meta" }, icon("videocam"), "אונליין"));
    if (l.Files && l.Files.length) meta.push(h("span", { class: "meta" }, icon("attach_file"), l.Files.length));
    // נקבע עכשיו: אפשר לבטל/לשנות בלי מגבלה עוד כמה דקות (נרשם בטעות)
    if (!past && !l.Pending && graceLeft(l) > 0 && insideNoCancel(l)) meta.push(h("span", { class: "meta" }, icon("undo"), `אפשר לבטל עוד ${graceLeft(l)} דק'`));
    return h(onclick ? "button" : "div", { class: `lesson-card${past ? " past" : ""}${onclick ? "" : " static"}`, onclick },
        h("div", { class: "lc-main" }, h("div", { class: "lc-title" }, lessonTitle(l)), h("div", { class: "meta-row" }, meta)),
        h("div", { class: "lc-time" }, l.StartTimeString));
}

// ---------------- קביעת שיעור ----------------

/** בחירת אורך שיעור שמתחיל ב-time: רק אורכים שנכנסים לפני השיעור הבא (ובשישי - עד הסוף). */
function askDuration(date, time, title) {
    const start = toMinutes(time), r = state.rules;
    let lengths = [60, 90, 120]
        .filter(m => fits(cal.busy || [], start, m))
        .filter(m => dayOfWeek(date) !== 5 || start + m + r.breakMinutes <= r.fridayEnd);
    if (!lengths.length) lengths = [60]; // השרת יסביר למה לא
    return sheet(title, lengths.map(m => ({ text: lengthText(m), value: m })));
}

const SUBJECTS = ["מתמטיקה", "מדעי המחשב"];

/** האורכים שנכנסים לפני השיעור הבא (ובשישי - עד הסוף). תמיד לפחות שעה (השרת יסביר אם לא). */
function availableLengths(date, time) {
    const start = toMinutes(time), r = state.rules;
    const lengths = [60, 90, 120]
        .filter(m => fits(cal.busy || [], start, m))
        .filter(m => dayOfWeek(date) !== 5 || start + m + r.breakMinutes <= r.fridayEnd);
    return lengths.length ? lengths : [60];
}

/** שורת כפתורי בחירה: אחד מסומן, לחיצה מחליפה. */
function choiceRow(options, get, set) {
    const row = h("div", { class: "choice-row" });
    const paint = () => [...row.children].forEach((b, i) => b.classList.toggle("on", options[i].value === get()));
    options.forEach(o => row.append(h("button", { class: "choice", type: "button", onclick: () => { set(o.value); paint(); } }, o.icon ? icon(o.icon) : null, o.text,
        o.sub ? h("small", { class: "choice-sub" }, o.sub) : null)));
    paint();
    return row;
}

/** מסך 1 של הקביעה: ילד (בחשבון משפחתי), משך, מקצוע ופרונטלי/אונליין - בחלון אחד. null אם ביטלו. */
async function bookingOptions(date, time, kids, lengths, current, { title = "קביעת שיעור", showOnline = state.rules.onlineEnabled, showWeekly = false } = {}) {
    const c = { ...current };
    const label = t => h("div", { class: "section-label" }, t);
    const content = h("div", { class: "booking-form" },
        h("div", { class: "center muted", style: "margin-bottom:4px" }, `${dayName(date)} · ${time}`),
        kids.length ? label("עבור מי השיעור") : null,
        kids.length ? choiceRow(kids.map(([id, k]) => ({ text: k.FullName, value: id })), () => c.kidId, v => { c.kidId = v; }) : null,
        label("משך"),
        choiceRow(lengths.map(m => ({ text: lengthText(m), value: m, sub: cal.prices?.[m] ? `${cal.prices[m]} ₪` : null })), () => c.duration, v => { c.duration = v; }),
        label("מקצוע"),
        choiceRow(SUBJECTS.map(s => ({ text: s, value: s, icon: s === "מדעי המחשב" ? "code" : "functions" })), () => c.subject, v => { c.subject = v; }),
        showOnline ? label("איפה") : null,
        showOnline ? choiceRow([{ text: "פרונטלי", value: false, icon: "home" }, { text: "אונליין", value: true, icon: "videocam" }], () => c.online, v => { c.online = v; }) : null,
        showWeekly ? label("תדירות") : null,
        showWeekly ? choiceRow([{ text: "פעם אחת", value: false, icon: "event" }, { text: "כל שבוע באותה שעה", value: true, icon: "event_repeat" }], () => !!c.weekly, v => { c.weekly = v; }) : null);
    if (!await formSheet(title, content, "המשך")) return null;
    c.online = !!(showOnline && c.online);
    c.weekly = !!(showWeekly && c.weekly);
    c.kidName = c.kidId ? (Object.fromEntries(kids)[c.kidId] || {}).FullName || null : null;
    return c;
}

/** מסך 3 של הקביעה: סיכום כל מה שנבחר לפני שקובעים. true = לקבוע. */
function bookingSummary(date, time, c, extras, { title = "סיכום קביעת שיעור", accept = "קביעת השיעור" } = {}) {
    const row = (ic, label, value) => h("div", { class: "detail-row" }, icon(ic), h("span", { class: "detail-label" }, label), h("span", { class: "detail-value" }, value));
    const end = fromMinutes(toMinutes(time) + c.duration);
    const names = [...(extras.kept || []).map(f => f.Name), ...extras.added.map(f => f.name)];
    const n = names.length;
    const content = h("div", {},
        h("div", { class: "detail-list" },
            c.kidName ? row("person", "תלמיד/ה", c.kidName) : null,
            row(c.subject === "מדעי המחשב" ? "code" : "functions", "מקצוע", c.subject),
            row("event", "תאריך", `יום ${HEB_DAYS[dayOfWeek(date)]}, ${dm(date)}`),
            row("schedule", "שעה", h("span", {}, h("bdi", { dir: "ltr" }, `${time}–${end}`), " ", h("span", { class: "detail-sub" }, `(${lengthText(c.duration)})`))),
            row(c.online ? "videocam" : "home", "מיקום", c.online ? "אונליין · Google Meet" : "פרונטלי"),
            c.weekly ? row("event_repeat", "תדירות", "כל שבוע באותה שעה (בקשה לאופק)") : null,
            extras.note ? row("notes", "הערה", extras.note) : null,
            n ? row("attach_file", "קבצים", n === 1 ? names[0] : `${n} קבצים מצורפים`) : null));
    return formSheet(title, content, accept, "חזרה");
}

async function onFreeSlot(time) {
    const date = cal.selected;
    // בחשבון משפחתי: רק ילדים שאין להם עדיין שיעור ביום הזה
    let kids = [];
    if (isFamily()) {
        const all = kidList();
        if (!all.length) { await alertBox("אין ילדים בחשבון", "כדי לקבוע שיעור, הוסיפו את הילדים ב\"פרופיל\" שבתפריט."); return; }
        const busyKids = new Set(entriesFor(date).filter(l => l.IsMine && l.KidId).map(l => l.KidId));
        kids = all.filter(([id]) => !busyKids.has(id));
        if (!kids.length) { await alertBox("לא ניתן לקבוע", "לכל הילדים כבר יש שיעור ביום הזה."); return; }
    }

    // מסומן מראש: מה שנבחר בפעם הקודמת (אם עדיין אפשרי)
    const lengths = availableLengths(date, time);
    const last = (state.profile && state.profile.LastBooking) || {};
    let choice = {
        kidId: kids.length ? kids[0][0] : null,
        duration: lengths.includes(last.Duration) ? last.Duration : lengths[0],
        subject: SUBJECTS.includes(last.Subject) ? last.Subject : SUBJECTS[0],
        online: !!(last.Online && state.rules.onlineEnabled)
    };

    let extras = null;
    options: for (;;) {
        const picked = await bookingOptions(date, time, kids, lengths, choice, { showWeekly: date !== israelNow().date });
        if (!picked) return;
        choice = picked;
        // בדיקה מוקדמת מול השרת בזמן שממלאים הערות
        const check = api.bookLesson({ date, start: time, duration: choice.duration, subject: null, kidId: choice.kidId, dryRun: true }).then(() => null, e => e.message);
        for (;;) {
            // מסך 2: הערה וקבצים ("חזרה" - למסך 1). הקבצים עולים אחרי שהשיעור נקבע.
            const n = await noteAndFilesSheet({ title: "הערות וקבצים (לא חובה)", sub: "יש חומר שתרצו שנעבור עליו? אפשר לכתוב או לצרף דף עבודה",
                note: extras ? extras.note : "", added: extras ? extras.added : [], accept: "המשך", cancel: "חזרה" });
            if (!n) continue options;
            extras = n;
            // מסך 3: סיכום של כל מה שנבחר ("חזרה" - להערות וקבצים)
            if (await bookingSummary(date, time, choice, extras)) break;
        }
        const problem = await withBusy("בודק שהשעה פנויה...", () => check);
        if (problem) { await alertBox("לא ניתן לקבוע", problem); return; }
        break;
    }
    const { duration, subject, online } = choice;
    const kid = { kidId: choice.kidId, kidName: choice.kidName };

    let filesFailed = false, weeklySent = false;
    // מסך טעינה עד שהשיעור נקבע, הקבצים עלו והיומן מתעדכן (אי אפשר ללחוץ על משהו אחר בינתיים)
    const done = busy(extras.added.length ? "קובע את השיעור ומעלה קבצים..." : "קובע את השיעור...");
    try {
        const res = await api.bookLesson({ date, start: time, duration, subject, notes: extras.note, kidId: kid.kidId, online });
        const id = res && res.id;
        if (extras.added.length && id) {
            try { await saveLessonFiles({ DateString: date, StartTimeString: time, Id: id, KidId: kid.kidId }, [], extras.added); }
            catch { filesFailed = true; }
        }
        // "כל שבוע באותה שעה": השיעור הזה נקבע כרגיל, וההמשך נשלח לאופק כבקשה לשיעור קבוע
        if (choice.weekly && id) {
            try { await api.requestRecurring(id); weeklySent = true; } catch { /* מופיע בהודעה למטה */ }
        }
    } catch (e) {
        await reload(); done();
        return alertBox("השיעור לא נקבע", e.message);
    }
    await reload(); done();

    const whose = kid.kidName ? `של ${kid.kidName} ` : "";
    if (date === israelNow().date) {
        // שיעור לאותו יום - בקשה שאופק צריך לאשר
        const lb = { Duration: duration, Subject: subject, Online: online };
        if (state.profile) state.profile.LastBooking = lb;
        saveLastBooking(lb).catch(() => {});
        return alertBox("הבקשה נשלחה", `ביקשת שיעור ${whose}היום בשעה ${time}. שיעור באותו יום צריך אישור של אופק - השעה שמורה לך, ותקבלו הודעה כשהוא יאשר.` +
            (filesFailed ? "\n\nהקבצים לא עלו. אפשר לצרף אותם שוב אחרי האישור." : ""));
    }
    const n = extras.added.length, hasNote = !!extras.note;
    let sent = "";
    if (filesFailed) sent = (hasNote ? "\nההערה נשלחה לאופק." : "") + "\n\nהקבצים לא עלו. אפשר לצרף אותם שוב מהשיעור ב\"קביעת שיעור\" ← \"הערות וקבצים\".";
    else if (hasNote || n) sent = "\n" + (hasNote ? "ההערה" : "") + (hasNote && n ? " ו" : "") +
        (n === 1 ? "הקובץ" : n ? `${n} הקבצים` : "") + (hasNote && !n ? " נשלחה" : " נשלחו") + " לאופק.";
    if (choice.weekly) sent += weeklySent ? "\nביקשת שהשעה הזו תהיה שיעור קבוע כל שבוע. תקבלו הודעה כשאופק יאשר."
        : "\nהבקשה לשיעור קבוע לא נשלחה. אפשר לשלוח אותה שוב מהשיעור.";
    const lastBooking = { Duration: duration, Subject: subject, Online: online };
    if (state.profile) state.profile.LastBooking = lastBooking;
    saveLastBooking(lastBooking).catch(() => {});

    const booked = entriesFor(date).find(l => l.IsMine && l.StartTimeString === time) ||
        { DateString: date, StartTimeString: time, DurationMinutes: duration, Subject: subject, KidId: kid.kidId, StudentName: kid.kidName, IsOnline: online };
    const add = await sheet(`השיעור נקבע\n${kid.kidName ? kid.kidName + " · " : ""}${dayName(date)} בשעה ${time}`,
        [{ text: "הוספה ליומן שלי", icon: "event", value: "add" }], "סגירה",
        sent ? h("div", { class: "pre center muted", style: "margin-bottom:8px" }, sent.trim()) : null);
    if (add === "add") addToCalendar(booked);
}

/** מסך הבית: "הערות וקבצים" לשיעור הבא (אותו חלון כמו ביומן). */
export async function editLessonNote(l) {
    if (!cal.selected) cal.selected = israelNow().date;
    await editNote(l);
}

// ---------------- רשימת המתנה ----------------

/** כפתור "רשימת המתנה": בוחרים שעה תפוסה ואורך שיעור, ומקבלים הודעה כשהיא מתפנה (הבדיקה בשרת). */
async function openWaitlist() {
    const d = cal.selected, now = israelNow(), r = state.rules;
    const entries = entriesFor(d);
    const kids = kidList();
    const hasLesson = isFamily() && kids.length
        ? kids.every(([id]) => entries.some(l => l.IsMine && l.KidId === id))
        : entries.some(l => l.IsMine);
    const problem = cal.moving ? "קודם צריך לסיים את העברת השיעור."
        : dayOfWeek(d) === 6 ? "בשבת אין שיעורים."
        : d < now.date ? "היום הזה כבר עבר."
        : d > addDays(now.date, r.maxDaysAhead) ? `אפשר להירשם עד ${r.maxDaysAhead} ימים מראש.`
        : !cal.loadedWeeks.has(weekStart(d)) ? "היומן עוד נטען, נסו שוב בעוד רגע."
        : hasLesson ? (isFamily() ? "לכל הילדים כבר יש שיעור ביום הזה." : "כבר יש לך שיעור ביום הזה.") : null;
    if (problem) return alertBox("רשימת המתנה", problem);

    const busy = entries.map(l => ({ start: toMinutes(l.StartTimeString), end: toMinutes(l.StartTimeString) + l.DurationMinutes + r.breakMinutes }));
    // זמן שאופק חסם לא יתפנה - אי אפשר לחכות לו, ומציגים אותו בנפרד
    const blocks = entries.filter(l => l.IsBlocked);
    const blockedBusy = blocks.map(l => ({ start: toMinutes(l.StartTimeString), end: toMinutes(l.StartTimeString) + l.DurationMinutes + r.breakMinutes }));
    const blockedText = blocks.map(l => `${l.StartTimeString.replace(/^0/, "")}-${fromMinutes(toMinutes(l.StartTimeString) + l.DurationMinutes).replace(/^0/, "")}`).join(", ");
    const slots = studentSlotTimes(d).filter(t => !(d === now.date && t <= now.minutes) && !fits(busy, t, 60));
    const taken = slots.filter(t => fits(blockedBusy, t, 60)).map(fromMinutes);
    if (!taken.length) return alertBox("רשימת המתנה", slots.length
        ? `השעות התפוסות ביום הזה חסומות אצל אופק ולא יתפנו (${blockedText}).`
        : "כל השעות ביום הזה פנויות - אפשר פשוט לקבוע שיעור.");

    const cur = cal.waitTimes[d];
    let time = cur && taken.includes(cur.Start) ? cur.Start : null;
    let duration = cur ? cur.Duration : 60;
    const choice = (text, on, pick) => h("button", { class: `choice${on ? " on" : ""}`, onclick: pick }, text);
    const timesEl = h("div", { class: "choice-grid" }), lenEl = h("div", { class: "choice-row" });
    const paint = () => {
        timesEl.replaceChildren(...taken.map(t => choice(t.replace(/^0/, ""), t === time, () => { time = t; paint(); })));
        lenEl.replaceChildren(...[60, 90, 120].map(m => choice(lengthText(m), m === duration, () => { duration = m; paint(); })));
    };
    paint();
    const content = h("div", { class: "wait-form" },
        h("div", { class: "wait-label" }, "מאיזו שעה?"), timesEl,
        h("div", { class: "wait-label" }, "לכמה זמן?"), lenEl,
        h("p", { class: "wait-note" }, "הרשימה לפי סדר ההרשמה. כשהשעה שבחרת תתפנה, מי שנרשם ראשון מקבל מייל (והתראה, אם יש לכם את האפליקציה), והשעה שמורה לו לשעה. אם לא קבע, היא עוברת לבא בתור."),
        blocks.length ? h("p", { class: "wait-note" }, `חסום אצל אופק ולא יתפנה: ${blockedText}`) : null);

    const title = `רשימת המתנה · יום ${HEB_DAY_LETTERS[dayOfWeek(d)]} ${Number(d.slice(8))}.${Number(d.slice(5, 7))}`;
    while (true) {
        if (!await formSheet(title, content, "הוסף אותי לרשימה")) return;
        if (time) break;
        await alertBox("רשימת המתנה", "בחרו שעה.");
    }
    try {
        await withBusy("רושם אותך לרשימת ההמתנה...", () => api.joinWaitlist(d, time, duration));
        cal.waitlist.add(d);
        cal.waitTimes[d] = { Start: time, Duration: duration };
        draw();
        await alertBox("נרשמת", `כשהשעה ${time} (${lengthText(duration)}) תתפנה ב-${dm(d)}, נשלח לך מייל (והתראה, אם יש לך את האפליקציה).`, "סגירה");
    } catch (e) { await alertBox("לא נרשמת", e.message); }
}

async function leaveWaitlist(d) {
    if (!await confirmBox("רשימת המתנה", `להסיר אותך מרשימת ההמתנה ל-${dm(d)}?`, "כן, הסר", "לא")) return;
    try { await withBusy("מסיר מרשימת ההמתנה...", () => api.leaveWaitlist(d)); cal.waitlist.delete(d); draw(); }
    catch (e) { await alertBox("לא הוסרת מרשימת ההמתנה", e.message); }
}

// ---------------- פעולות על שיעור ----------------

/** כמה דקות נשארו מרבע השעה לטעויות אחרי שהתלמיד קבע/העביר (0 = נגמר / אין). */
export const graceLeft = l => l.GraceUntil ? Math.max(0, Math.ceil((l.GraceUntil - Date.now()) / 60000)) : 0;

/** פחות מ-cancelMinHours שעות לפני השיעור - חוץ מרבע השעה הראשונה אחרי הקביעה (השרת בודק שוב). */
const minutesUntil = l => {
    const now = israelNow();
    const diffDays = (Date.parse(l.DateString) - Date.parse(now.date)) / 86400000;
    return diffDays * 1440 + toMinutes(l.StartTimeString) - now.minutes;
};
/** נשארו פחות מ-cancelMinHours שעות (לפי ההגדרות) - בלי להתחשב ברבע השעה לטעויות. */
const insideNoCancel = l => minutesUntil(l) < cal.cancelMinHours * 60;
const tooLate = l => {
    if (graceLeft(l) > 0 && minutesUntil(l) > 0) return false;
    return insideNoCancel(l);
};

export async function onLessonTapped(l) {
    const now = israelNow();
    const start = toMinutes(l.StartTimeString);
    if (l.DateString < now.date || (l.DateString === now.date && start < now.minutes)) {
        const happening = l.IsOnline && l.OnlineLink && l.DateString === now.date && start + l.DurationMinutes > now.minutes;
        if (happening) { if (await confirmBox("השיעור מתקיים עכשיו", "להצטרף לשיעור אונליין?", "הצטרפות", "סגירה")) window.open(l.OnlineLink, "_blank"); return; }
        await alertBox("שיעור שהסתיים", "השיעור הזה כבר עבר ולכן אי אפשר לערוך או לבטל אותו.");
        return;
    }

    // בקשה לשיעור היום שעוד לא אושרה: אפשר רק לבטל אותה
    if (l.Pending) {
        const a = await sheet("ממתין לאישור", [{ text: "ביטול הבקשה", icon: "close", danger: true, value: "cancel" }], "סגירה",
            h("div", {}, detailRows(l), h("p", { class: "wait-note" }, l.MoveFrom
                ? `ביקשת להעביר את השיעור מ-${l.MoveFrom} להיום. עד שאופק יאשר, השיעור נשאר בזמן הקודם.`
                : "שיעור באותו יום צריך אישור של אופק. השעה שמורה לך, ותקבלו הודעה כשהוא יאשר.")));
        if (a === "cancel") return cancelLesson(l);
        return;
    }

    const opts = [];
    if (l.IsOnline && l.OnlineLink) opts.push({ text: "הצטרפות לשיעור אונליין", icon: "videocam", value: "join" });
    opts.push({ text: "העברה לזמן אחר", icon: "swap_horiz", value: "move" });
    opts.push({ text: l.IsRecurring ? "שינוי פרטי השיעור לשבוע הזה" : "שינוי פרטי השיעור", icon: "edit", value: "edit" });
    opts.push({ text: "הוספה ליומן שלי", icon: "event", value: "add" });
    // שיעור רגיל: בקשה להפוך אותו לשיעור קבוע כל שבוע (או ביטול בקשה שכבר נשלחה)
    if (!l.IsRecurring && l.Id) opts.push(l.RecurringRequested
        ? { text: "ביטול הבקשה לשיעור קבוע", icon: "event_busy", value: "weekly" }
        : { text: "בקשה לשיעור קבוע", icon: "event_repeat", value: "weekly" });
    opts.push({ text: l.IsRecurring ? "ביטול השיעור לשבוע הזה" : "ביטול השיעור", icon: "close", danger: true, value: "cancel" });

    // "פרטי השיעור" - אותה תצוגה כמו במסך הבית, והפעולות מתחת
    const action = await sheet(detailTitle(l), opts, "סגירה", detailRows(l));
    switch (action) {
        case "join": window.open(l.OnlineLink, "_blank"); break;
        case "move":
            if (tooLate(l)) return alertBox("אי אפשר להעביר", `אפשר להעביר שיעור עד ${cal.cancelMinHours} שעות לפני שהוא מתחיל.\nאם קרה משהו, פנו לאופק.
ביטול מאוחר (דרך אופק) כרוך בתשלום לפי התקנון: פחות מ-6 שעות לפני השיעור - 50 ₪, פחות משעתיים לפני השיעור - 100 ₪, ואם התלמיד לא נמצא כשהמורה מגיע - מחיר מלא.`);
            cal.moving = l; cal.selected = l.DateString; draw(); window.scrollTo(0, 0);
            break;
        case "edit": return editDetails(l);
        case "add": return addToCalendar(l);
        case "weekly": return toggleRecurringRequest(l);
        case "cancel":
            if (tooLate(l)) return alertBox("מועד הביטול חלף", `ניתן לבטל שיעור עד ${cal.cancelMinHours} שעות לפני תחילתו. לביטול שיעור לאחר מועד זה, יש לפנות לאופק.
ביטול מאוחר (דרך אופק) כרוך בתשלום לפי התקנון: פחות מ-6 שעות לפני השיעור - 50 ₪, פחות משעתיים לפני השיעור - 100 ₪, ואם התלמיד לא נמצא כשהמורה מגיע - מחיר מלא.`, "הבנתי");
            return cancelLesson(l);
    }
}

/** שולח (או מבטל) בקשה להפוך את השיעור לשיעור קבוע כל שבוע באותה שעה. */
async function toggleRecurringRequest(l) {
    const when = `כל יום ${HEB_DAYS[dayOfWeek(l.DateString)]} בשעה ${l.StartTimeString}`;
    const cancel = !!l.RecurringRequested;
    if (!cancel && !await confirmBox("בקשה לשיעור קבוע", `לבקש מאופק לשמור לך את השעה הזו ${when}, החל מהשבוע הבא? השיעור הזה נשאר כמו שהוא.`, "שליחת בקשה", "ביטול")) return;
    try {
        await withBusy(cancel ? "מבטל את הבקשה..." : "שולח את הבקשה...", async () => { await api.requestRecurring(l.Id, cancel); await reload(); });
        await alertBox(cancel ? "הבקשה בוטלה" : "הבקשה נשלחה", cancel ? "השיעור נשאר שיעור רגיל." : `ביקשת שיעור קבוע ${when}. תקבלו הודעה כשאופק יאשר.`);
    } catch (e) { await alertBox("הבקשה לא נשלחה", e.message); }
}

/** הערה למורה וקבצים לשיעור - בחלון אחד. שומר רק את מה שהשתנה. */
async function editNote(l) {
    const orig = l.Files || [];
    const r = await noteAndFilesSheet({ title: "הערות וקבצים", sub: `${lessonTitle(l)} · ${l.StartTimeString}`, note: l.StudentNotes || "", files: orig, accept: "שמירה" });
    if (!r) return;
    const noteChanged = r.note !== (l.StudentNotes || "").trim();
    const filesChanged = r.added.length > 0 || r.kept.length !== orig.length;
    if (!noteChanged && !filesChanged) return;

    let noteFailed = false, filesFailed = false;
    await withBusy(r.added.length ? "שומר ומעלה קבצים..." : "שומר...", async () => {
        if (noteChanged) {
            try {
                await saveLessonNote(l, r.note);
                const who = l.KidId ? `${l.StudentName} (${state.profile.FullName})` : state.profile.FullName;
                await emailTeacher(`עדכון הערה: ${who}`, `התלמיד/ה ${who} עדכן/ה את ההערה לשיעור ב-${l.DateString} (${l.StartTimeString}):\n\n"${r.note}"`);
            } catch { noteFailed = true; }
        }
        if (filesChanged) { try { await saveLessonFiles(l, r.kept, r.added); } catch { filesFailed = true; } }
        await reload();
    });
    if (noteFailed || filesFailed) {
        const what = noteFailed && filesFailed ? "ההערה והקבצים לא נשמרו" : noteFailed ? "ההערה לא נשמרה" : "הקבצים לא נשמרו";
        return alertBox(what, "נסו שוב בעוד רגע.");
    }
    toast("נשמר. אופק יקבל הודעה על השינוי");
}
async function cancelLesson(l) {
    const q = l.IsRecurring ? "לבטל את השיעור הקבוע רק לשבוע הזה?" : "לבטל את השיעור הזה?";
    if (!await confirmBox("ביטול שיעור", q, "כן, בטל", "לא, חזרה", true)) return;
    const done = busy("מבטל את השיעור...");
    try { await api.cancelLesson(l); }
    catch (e) { await reload(); done(); return alertBox("השיעור לא בוטל", e.message); }
    await reload(); done();
    toast("השיעור בוטל");
}

/**
 * "שינוי פרטי השיעור": אותם מסכים כמו בקביעה (משך, מקצוע, מיקום ← הערות וקבצים ← סיכום), עם מה שכבר נבחר.
 * נשמר רק מה שהשתנה. שיעור קבוע משתנה רק לשבוע הזה (השרת יוצר במקומו שיעור רגיל). אופק מקבל הודעה.
 */
async function editDetails(l) {
    const r = state.rules, start = toMinutes(l.StartTimeString);
    // משך: רק אורכים שנכנסים לפני השיעור הבא, ואחרי מועד הביטול - רק האורך הנוכחי
    const others = entriesFor(l.DateString).filter(e => !sameLesson(e, l))
        .map(e => ({ start: toMinutes(e.StartTimeString), end: toMinutes(e.StartTimeString) + e.DurationMinutes + r.breakMinutes }));
    const lengths = tooLate(l) ? [l.DurationMinutes] : [60, 90, 120].filter(m => m === l.DurationMinutes ||
        (fits(others, start, m) && (dayOfWeek(l.DateString) !== 5 || start + m + r.breakMinutes <= r.fridayEnd)));
    const orig = { duration: l.DurationMinutes, subject: SUBJECTS.includes(l.Subject) ? l.Subject : SUBJECTS[0], online: !!l.IsOnline };
    let choice = { ...orig, kidId: null, kidName: l.KidId ? l.StudentName : null };
    const origFiles = l.Files || [];
    let extras = { note: l.StudentNotes || "", kept: origFiles, added: [] };
    const editTitle = l.IsRecurring ? "שינוי פרטי השיעור (לשבוע הזה)" : "שינוי פרטי השיעור";
    options: for (;;) {
        const picked = await bookingOptions(l.DateString, l.StartTimeString, [], lengths, choice, { title: editTitle, showOnline: r.onlineEnabled || l.IsOnline });
        if (!picked) return;
        choice = { ...picked, kidName: choice.kidName };
        for (;;) {
            const n = await noteAndFilesSheet({ title: "הערות וקבצים", sub: "יש חומר שתרצו שנעבור עליו? אפשר לכתוב או לצרף דף עבודה",
                note: extras.note, files: extras.kept, added: extras.added, accept: "המשך", cancel: "חזרה" });
            if (!n) continue options;
            extras = n;
            if (await bookingSummary(l.DateString, l.StartTimeString, choice, extras, { title: "סיכום השינויים", accept: "שמירת השינויים" })) break options;
        }
    }

    const changes = {};
    if (choice.duration !== orig.duration) changes.duration = choice.duration;
    if (choice.subject !== orig.subject) changes.subject = choice.subject;
    if (choice.online !== orig.online) changes.online = choice.online;
    const noteChanged = extras.note !== (l.StudentNotes || "").trim();
    const filesChanged = extras.added.length > 0 || extras.kept.length !== origFiles.length;
    if (!Object.keys(changes).length && !noteChanged && !filesChanged) return toast("לא היו שינויים");

    const done = busy(extras.added.length ? "שומר ומעלה קבצים..." : "שומר את השינויים...");
    let target = l, partFailed = false;
    try {
        if (Object.keys(changes).length) {
            const res = await api.updateLessonDetails(l, changes);
            // שיעור קבוע הפך לשיעור רגיל לשבוע הזה: ההערה והקבצים נשמרים בשיעור החדש
            if (l.IsRecurring && res && res.id) target = { ...l, IsRecurring: false, RecurringId: null, Id: res.id };
        }
    } catch (e) { await reload(); done(); return alertBox("השינויים לא נשמרו", e.message); }
    if (noteChanged) {
        try {
            await saveLessonNote(target, extras.note);
            const who = l.KidId ? `${l.StudentName} (${state.profile.FullName})` : state.profile.FullName;
            await emailTeacher(`עדכון הערה: ${who}`, `התלמיד/ה ${who} עדכן/ה את ההערה לשיעור ב-${l.DateString} (${l.StartTimeString}):\n\n"${extras.note}"`);
        } catch { partFailed = true; }
    }
    if (filesChanged) { try { await saveLessonFiles(target, extras.kept, extras.added); } catch { partFailed = true; } }
    await reload(); done();
    if (partFailed) return alertBox("חלק מהשינויים לא נשמרו", "ההערה או הקבצים לא נשמרו. נסו שוב מ\"שינוי פרטי השיעור\".");
    toast("השינויים נשמרו. אופק יקבל הודעה");
}

async function onMoveTarget(time) {
    const l = cal.moving, d = cal.selected;
    if (!l) return;
    // בזמן החדש שואלים מחדש כמה זמן השיעור יהיה
    const duration = await askDuration(d, time, `העברת השיעור ל-${dm(d)} בשעה ${time}\nכמה זמן השיעור יהיה?`);
    if (!duration) return;
    if (!await confirmBox("העברת שיעור", `להעביר את ${lessonTitle(l)}\nמ-${dm(l.DateString)} בשעה ${l.StartTimeString} (${lengthText(l.DurationMinutes)})\nל-${dm(d)} בשעה ${time} (${lengthText(duration)})?`, "כן, העבר", "לא")) return;
    const done = busy("מעביר את השיעור...");
    try { await api.moveLesson(l, d, time, duration); }
    catch (e) { await reload(); done(); return alertBox("השיעור לא הועבר", e.message); }
    cal.moving = null;
    await reload(); done();
    if (d === israelNow().date) return alertBox("הבקשה נשלחה", `ביקשת להעביר את השיעור להיום בשעה ${time}. העברה להיום צריכה אישור של אופק - עד אז השיעור נשאר ב-${dm(l.DateString)} בשעה ${l.StartTimeString}.`);
    toast(`השיעור הועבר ל-${dm(d)} בשעה ${time}`);
}

// ==========================================
// היומן: ימי השבוע, השיעורים שלי, ושעות פנויות/תפוסות. כל החוקים נבדקים שוב בשרת.
// ==========================================
import { api, saveLessonNote, emailTeacher } from "./firebase.js";
import {
    h, icon, alertBox, confirmBox, sheet, toast, spinner, busy, withBusy,
    israelNow, addDays, dayOfWeek, weekStart, toMinutes, fromMinutes, dm, HEB_DAY_LETTERS, lengthText
} from "./ui.js";
import { state, kidList, isFamily, lessonTitle } from "./state.js";
import { screen } from "./main.js";
import { noteAndFilesSheet, saveLessonFiles } from "./lessons.js";

const cal = {
    selected: null,          // "YYYY-MM-DD"
    days: {},                // date -> entries
    loadedWeeks: new Set(),  // תחילת שבוע שנטען
    waitlist: new Set(),
    moving: null,            // שיעור שמעבירים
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
    for (const [d, entries] of Object.entries(result.days || {})) { cal.days[d] = entries; cal.waitlist.delete(d); }
    for (const d of result.waitlistDates || []) cal.waitlist.add(d);
    for (let w = from; w <= to; w = addDays(w, 7)) cal.loadedWeeks.add(w);
}

async function reload() {
    const [from, to] = rangeFor(cal.selected);
    try {
        const result = await api.getSchedule(from, to);
        cal.days = {}; cal.loadedWeeks.clear();
        apply(result, from, to);
    } catch (e) {
        await alertBox("שגיאה", e.message || "לא הצלחנו לטעון את היומן.");
    }
    draw();
}

async function ensureWeek(date) {
    if (cal.loadedWeeks.has(weekStart(date))) return draw();
    draw();
    const [from, to] = rangeFor(date);
    try { apply(await api.getSchedule(from, to), from, to); }
    catch (e) { await alertBox("שגיאה", e.message || "לא הצלחנו לטעון את היומן."); }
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
    screen("יומן", body, { tab: "calendar", header: header() });
    const ready = cal.loadedWeeks.has(weekStart(cal.selected));
    draw();
    const done = ready ? ensureWeek(cal.selected) : reload();
    if (openLesson) done.then(() => {
        const match = entriesFor(openLesson.DateString).find(l => sameLesson(l, openLesson)) || openLesson;
        onLessonTapped(match);
    });
    if (ready) reload(); // מרעננים ברקע (שינויים מאז הטעינה האחרונה)
}

let headEl;
function header() {
    headEl = h("header", { class: "cal-head" });
    onSwipe(headEl, next => shiftWeek(next ? 7 : -7));
    drawHeader();
    return headEl;
}

/** "6.12 – 12.12" - מימין לשמאל: יום ראשון בצד ימין, כמו סרגל הימים והחיצים (RLM שומר על הכיוון). */
function weekRangeText(ws) {
    const we = addDays(ws, 6);
    const [, sm, sd] = ws.split("-").map(Number), [, em, ed] = we.split("-").map(Number);
    const rlm = "‏";
    return `${rlm}${sd}.${sm}${rlm} – ${rlm}${ed}.${em}${rlm}`;
}

function drawHeader() {
    const s = cal.selected;
    const today = israelNow().date;
    const ws = weekStart(s);
    const days = h("div", { class: "days" });
    for (let i = 0; i < 7; i++) {
        const d = addDays(ws, i);
        const hasMine = entriesFor(d).some(l => l.IsMine);
        const cls = ["day", d === s ? "sel" : "", d < today ? "past" : "", i === 6 ? "sat" : ""].join(" ");
        days.append(h("button", { class: cls, onclick: () => { cal.selected = d; drawHeader(); draw(); } },
            h("span", { class: "dn" }, HEB_DAY_LETTERS[i]),
            h("span", { class: "dd" }, Number(d.slice(8))),
            hasMine ? h("span", { class: "dot" }) : null));
    }
    // באמצע: השבוע במספרים בלבד, ומתחת "השבוע" או כפתור "חזרה להיום"; בצדדים חיצים (בעברית "קודם" מימין)
    const thisWeek = ws === weekStart(today);
    headEl.replaceChildren(
        h("div", { class: "cal-top" },
            h("button", { class: "round-btn", "aria-label": "שבוע קודם", onclick: () => shiftWeek(-7) }, icon("chevron_right")),
            h("div", { class: "cal-week" },
                h("h1", {}, weekRangeText(ws)),
                thisWeek
                    ? h("span", { class: "week-chip" }, "השבוע")
                    : h("button", { class: "week-chip back", onclick: () => { cal.selected = today; drawHeader(); ensureWeek(cal.selected); } }, "חזרה להיום")),
            h("button", { class: "round-btn", "aria-label": "שבוע הבא", onclick: () => shiftWeek(7) }, icon("chevron_left"))),
        days);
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
    if (!body) return;
    drawHeader();
    body.replaceChildren();
    const s = cal.selected, r = state.rules;

    if (cal.moving) {
        body.append(h("div", { class: "banner info" }, icon("swap_horiz"),
            h("span", { style: "flex:1" }, `בחרו זמן חדש ל${lessonTitle(cal.moving)}${cal.moving.IsRecurring ? " (רק לשבוע הזה)" : ""} מ-${dm(cal.moving.DateString)} ${cal.moving.StartTimeString}. אפשר לעבור בין ימים ושבועות.`),
            h("button", { class: "round-btn", style: "height:34px", onclick: () => { cal.moving = null; draw(); } }, "ביטול")));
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
        body.append(h("button", { class: "banner warn", onclick: () => leaveWaitlist(s) }, icon("notifications_active"),
            "את/ה ברשימת ההמתנה ליום הזה - נודיע לך אם יתפנה מקום. (לחיצה להסרה)"));
    }

    // ---- השיעורים שלי ----
    const mine = todays.filter(l => l.IsMine).sort((a, b) => a.StartTimeString.localeCompare(b.StartTimeString));
    if (mine.length) {
        body.append(h("div", { class: "section-label" }, mine.length === 1 && !mine[0].KidId ? "השיעור שלי" : "השיעורים שלי"));
        for (const l of mine) body.append(lessonCard(l, () => onLessonTapped(l)));
    }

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
    const groups = [["בוקר", 0, 720], ["צהריים", 720, 1020], ["ערב", 1020, 1440]];
    const moveLen = cal.moving ? cal.moving.DurationMinutes || 60 : 60;
    let free = 0;
    for (const [title, from, to] of groups) {
        const grid = h("div", { class: "slots" });
        for (let t = r.dayStart; t <= lastSlot(s); t += r.slotMinutes) {
            if (t < from || t >= to) continue;
            if (s === now.date && t < now.minutes + r.minMinutesAhead) continue;
            const time = fromMinutes(t);
            if (time === movingFrom) { grid.append(h("div", { class: "slot here" }, time)); continue; }
            // תפוס גם אם אפילו שיעור של שעה שמתחיל כאן היה נתקע בשיעור הבא
            const taken = !fits(busy, t, moveLen);
            if (!taken) free++;
            grid.append(h("button", {
                class: `slot${taken ? " taken" : ""}`,
                onclick: () => taken ? onBusySlot() : cal.moving ? onMoveTarget(time) : onFreeSlot(time)
            }, time));
        }
        if (!grid.children.length) continue;
        body.append(h("div", { class: "section-label" }, title), grid);
    }
    if (!free) body.append(h("div", { class: "banner info", style: "margin-top:12px" }, icon("event_busy"),
        "אין שעות פנויות ביום הזה. לחיצה על שעה תפוסה תאפשר להירשם לרשימת ההמתנה."));
}

export function lessonCard(l, onclick, past = false) {
    const meta = [h("span", { class: "meta" }, icon("schedule"), lengthText(l.DurationMinutes))];
    if (l.IsRecurring) meta.push(h("span", { class: "meta" }, icon("repeat"), "קבוע"));
    if (l.IsOnline) meta.push(h("span", { class: "meta" }, icon("videocam"), "אונליין"));
    if (l.Files && l.Files.length) meta.push(h("span", { class: "meta" }, icon("attach_file"), l.Files.length));
    return h("button", { class: `lesson-card${past ? " past" : ""}`, onclick },
        h("div", { class: "lc-main" }, h("div", { class: "lc-title" }, lessonTitle(l)), h("div", { class: "meta-row" }, meta)),
        h("div", { class: "lc-time" }, l.StartTimeString));
}

// ---------------- קביעת שיעור ----------------

async function pickKid(date) {
    if (!isFamily()) return { ok: true, kidId: null, kidName: null };
    const kids = kidList();
    if (!kids.length) { await alertBox("אין ילדים בחשבון", "כדי לקבוע שיעור, הוסיפו את הילדים ב\"פרופיל\" ← \"הפרטים שלי\"."); return { ok: false }; }
    const busyKids = new Set(entriesFor(date).filter(l => l.IsMine && l.KidId).map(l => l.KidId));
    const free = kids.filter(([id]) => !busyKids.has(id));
    if (!free.length) { await alertBox("לא ניתן לקבוע", "לכל הילדים כבר יש שיעור ביום הזה."); return { ok: false }; }
    if (kids.length === 1) return { ok: true, kidId: free[0][0], kidName: free[0][1].FullName };
    const choice = await sheet("עבור מי השיעור?", free.map(([id, k]) => ({ text: k.FullName, value: id })));
    if (!choice) return { ok: false };
    return { ok: true, kidId: choice, kidName: Object.fromEntries(kids)[choice].FullName };
}

async function onFreeSlot(time) {
    const date = cal.selected;
    const kid = await pickKid(date);
    if (!kid.ok) return;

    const start = toMinutes(time), r = state.rules;
    let lengths = [[60, "שעה"], [90, "שעה וחצי"], [120, "שעתיים"]]
        .filter(([m]) => fits(cal.busy || [], start, m))
        .filter(([m]) => dayOfWeek(date) !== 5 || start + m + r.breakMinutes <= r.fridayEnd);
    if (!lengths.length) lengths = [[60, "שעה"]];
    const duration = await sheet(`קביעת שיעור לשעה ${time}\nבחרו משך שיעור`, lengths.map(([m, t]) => ({ text: t, value: m })));
    if (!duration) return;

    // בדיקה מוקדמת מול השרת במקביל לשאלות
    const check = api.bookLesson({ date, start: time, duration, subject: null, kidId: kid.kidId, dryRun: true }).then(() => null, e => e.message);

    const subject = await sheet("בחרו מקצוע", [{ text: "מתמטיקה" }, { text: "מדעי המחשב" }]);
    if (!subject) return;

    let online = false;
    if (r.onlineEnabled) {
        const where = await sheet("איפה השיעור?", [
            { text: "פרונטלי (אופק מגיע אליך)", icon: "home", value: "home" },
            { text: "אונליין (בגוגל מיט)", icon: "videocam", value: "online" }]);
        if (!where) return;
        online = where === "online";
    }

    const problem = await withBusy("בודק שהשעה פנויה...", () => check);
    if (problem) { await alertBox("לא ניתן לקבוע", problem); return; }

    // הערה וקבצים בחלון אחד, לפני הקביעה (הקבצים עולים אחרי שהשיעור נקבע)
    const extras = await noteAndFilesSheet({ title: "הערות וקבצים (לא חובה)", sub: "יש חומר שתרצו שנעבור עליו? אפשר לכתוב או לצרף דף עבודה", accept: "קביעת השיעור" });
    if (!extras) return;

    let filesFailed = false;
    // מסך טעינה עד שהשיעור נקבע, הקבצים עלו והיומן מתעדכן (אי אפשר ללחוץ על משהו אחר בינתיים)
    const done = busy(extras.added.length ? "קובע את השיעור ומעלה קבצים..." : "קובע את השיעור...");
    try {
        const res = await api.bookLesson({ date, start: time, duration, subject, notes: extras.note, kidId: kid.kidId, online });
        const id = res && res.id;
        if (extras.added.length && id) {
            try { await saveLessonFiles({ DateString: date, StartTimeString: time, Id: id, KidId: kid.kidId }, [], extras.added); }
            catch { filesFailed = true; }
        }
    } catch (e) {
        await reload(); done();
        return alertBox("השיעור לא נקבע", e.message);
    }
    await reload(); done();

    const whose = kid.kidName ? `של ${kid.kidName} ` : "";
    const n = extras.added.length, hasNote = !!extras.note;
    let sent = "";
    if (filesFailed) sent = (hasNote ? "\nההערה נשלחה לאופק." : "") + "\n\nהקבצים לא עלו. אפשר לצרף אותם שוב מהשיעור ביומן ← \"הערות וקבצים\".";
    else if (hasNote || n) sent = "\n" + (hasNote ? "ההערה" : "") + (hasNote && n ? " ו" : "") +
        (n === 1 ? "הקובץ" : n ? `${n} הקבצים` : "") + (hasNote && !n ? " נשלחה" : " נשלחו") + " לאופק.";
    await alertBox("השיעור נקבע", `השיעור ${whose}נקבע ל-${dm(date)} בשעה ${time}.${sent}`, "מעולה");
}

// ---------------- רשימת המתנה ----------------

async function onBusySlot() {
    const d = cal.selected, today = israelNow().date;
    if (cal.moving || d < today || d > addDays(today, state.rules.maxDaysAhead)) { await alertBox("תפוס", "המשבצת הזו תפוסה או לא זמינה."); return; }
    if (cal.waitlist.has(d)) { await alertBox("תפוס", "את/ה כבר ברשימת ההמתנה ליום הזה - נודיע לך אם יתפנה מקום."); return; }
    if (!await confirmBox("תפוס", `המשבצת הזו תפוסה.\nלהודיע לך אם יתפנה מקום ב-${dm(d)}?\n(ההודעה נשלחת לכל מי שברשימה - מי שקובע ראשון מקבל את המקום)`, "הודיעו לי", "לא תודה")) return;
    try {
        await withBusy("רושם אותך לרשימת ההמתנה...", () => api.joinWaitlist(d));
        cal.waitlist.add(d);
        draw();
        await alertBox("נרשמת", "נשלח לך מייל (והתראה, אם יש לך את האפליקציה) אם יתפנה מקום ביום הזה.", "מעולה");
    } catch (e) { await alertBox("לא נרשמת", e.message); }
}

async function leaveWaitlist(d) {
    if (!await confirmBox("רשימת המתנה", `להסיר אותך מרשימת ההמתנה ל-${dm(d)}?`, "כן, הסר", "לא")) return;
    try { await withBusy("מסיר מרשימת ההמתנה...", () => api.leaveWaitlist(d)); cal.waitlist.delete(d); draw(); }
    catch (e) { await alertBox("שגיאה", e.message); }
}

// ---------------- פעולות על שיעור ----------------

const tooLate = l => {
    const now = israelNow();
    const diffDays = (Date.parse(l.DateString) - Date.parse(now.date)) / 86400000;
    return diffDays * 1440 + toMinutes(l.StartTimeString) - now.minutes < cal.cancelMinHours * 60;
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

    const opts = [];
    if (l.IsOnline && l.OnlineLink) opts.push({ text: "הצטרפות לשיעור אונליין", icon: "videocam", value: "join" });
    opts.push({ text: "העברה לזמן אחר", icon: "swap_horiz", value: "move" });
    const nf = (l.Files || []).length;
    opts.push({ text: nf === 0 ? "הערות וקבצים" : nf === 1 ? "הערות וקבצים (קובץ אחד)" : `הערות וקבצים (${nf} קבצים)`, icon: "edit_note", value: "note" });
    if (!l.IsRecurring && l.IsOnline) opts.push({ text: "העברה לשיעור פרונטלי", icon: "home", value: "home" });
    else if (!l.IsRecurring && state.rules.onlineEnabled) opts.push({ text: "העברה לשיעור אונליין", icon: "videocam", value: "online" });
    opts.push({ text: "פרטי השיעור", icon: "info", value: "details" });
    opts.push({ text: l.IsRecurring ? "ביטול השיעור רק לשבוע הזה" : "ביטול השיעור", icon: "close", danger: true, value: "cancel" });

    const action = await sheet(`${lessonTitle(l)} (${l.StartTimeString})`, opts, "סגירה");
    switch (action) {
        case "join": window.open(l.OnlineLink, "_blank"); break;
        case "move":
            if (tooLate(l)) return alertBox("אי אפשר להעביר", `אפשר להעביר שיעור עד ${cal.cancelMinHours} שעות לפני שהוא מתחיל.\nאם קרה משהו, פנו לאופק.`);
            cal.moving = l; cal.selected = l.DateString; draw(); window.scrollTo(0, 0);
            break;
        case "note": return editNote(l);
        case "online": case "home": return switchOnline(l, action === "online");
        case "details": return showDetails(l);
        case "cancel":
            if (tooLate(l)) return alertBox("אי אפשר לבטל", `אפשר לבטל שיעור עד ${cal.cancelMinHours} שעות לפני שהוא מתחיל.\nאם קרה משהו, פנו לאופק.`);
            return cancelLesson(l);
    }
}

function showDetails(l) {
    const end = fromMinutes(toMinutes(l.StartTimeString) + l.DurationMinutes);
    const content = h("div", { class: "center" },
        h("div", { style: "font-size:21px;font-weight:600" }, lessonTitle(l)),
        h("div", { class: "tags" },
            h("span", { class: "tag" }, icon("event"), dm(l.DateString)),
            h("span", { class: "tag" }, icon("schedule"), `${l.StartTimeString}–${end}`),
            h("span", { class: "tag" }, icon(l.IsOnline ? "videocam" : "home"), l.IsOnline ? "אונליין" : "פרונטלי"),
            l.IsRecurring ? h("span", { class: "tag" }, icon("repeat"), "שיעור קבוע") : null),
        h("div", { class: "box mine", style: "text-align:center" }, h("div", { class: "meta", style: "justify-content:center;color:var(--muted)" }, icon("sticky_note_2"), "ההערה שלי"),
            h("div", { class: "pre" }, l.StudentNotes || "אין הערות")),
        l.IsOnline && l.OnlineLink ? h("p", { style: "margin-top:10px" }, h("a", { href: l.OnlineLink, target: "_blank", dir: "ltr" }, l.OnlineLink)) : null);
    return sheet("", [], "סגירה", content);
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
        return alertBox("שגיאה", `${what}. נסו שוב.`);
    }
    toast("נשמר. אופק יקבל הודעה על השינוי");
}
async function switchOnline(l, online) {
    const q = online ? "להעביר את השיעור לאונליין? אופק יקבל הודעה, והקישור יופיע כאן בשיעור."
        : "להחזיר את השיעור לפרונטלי (אופק מגיע אליך)? אופק יקבל הודעה.";
    if (!await confirmBox(online ? "שיעור אונליין" : "שיעור פרונטלי", q, "כן", "לא")) return;
    try { await withBusy("מעדכן את השיעור...", async () => { await api.setLessonOnline(l, online); await reload(); }); }
    catch (e) { await alertBox("לא בוצע", e.message); }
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

async function onMoveTarget(time) {
    const l = cal.moving, d = cal.selected;
    if (!l) return;
    if (!await confirmBox("העברת שיעור", `להעביר את ${lessonTitle(l)}\nמ-${dm(l.DateString)} בשעה ${l.StartTimeString}\nל-${dm(d)} בשעה ${time}?`, "כן, העבר", "לא")) return;
    const done = busy("מעביר את השיעור...");
    try { await api.moveLesson(l, d, time); }
    catch (e) { await reload(); done(); return alertBox("השיעור לא הועבר", e.message); }
    cal.moving = null;
    await reload(); done();
    toast(`השיעור הועבר ל-${dm(d)} בשעה ${time}`);
}

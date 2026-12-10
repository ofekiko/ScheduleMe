// ==========================================
// לוגיקת היומן - מקום אחד לכל החוקים
// ==========================================
// כל החישובים של "מה תפוס ביום מסוים" וכל חוקי קביעת השיעורים נמצאים כאן,
// כדי שהאפליקציה לא תצטרך (ולא תוכל) לאכוף אותם בעצמה.

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1"); // ליד מסד הנתונים
const admin = require("firebase-admin");
const notify = require("./notify");

const { HttpsError } = functions.https;

const TIME_ZONE = "Asia/Jerusalem";
const ADMIN_EMAIL = "ofekiko89@gmail.com";

// חוקי קביעת שיעורים
const RULES = {
    dayStart: 10 * 60,          // 10:00 - המשבצת הראשונה
    lastStart: 21 * 60,         // 21:00 - המשבצת האחרונה שאפשר להתחיל בה
    fridayEnd: 14 * 60,         // בשישי השיעור (כולל ההפסקה) מסתיים עד 14:00
    breakMinutes: 15,           // הפסקה אחרי כל שיעור
    slotMinutes: 15,            // גודל משבצת
    maxDaysAhead: 14,           // עד שבועיים מראש
    minMinutesAhead: 60,        // לא פחות משעה מראש
    durations: [60, 90, 120],
    subjects: ["מתמטיקה", "מדעי המחשב"],
    maxNotesLength: 2000,
    maxRangeDays: 21,           // טווח מקסימלי לבקשת יומן אחת
    cancelMinHours: 4,          // תלמיד יכול לבטל שיעור רק עד 4 שעות לפניו (האפליקציה מקבלת את המספר מכאן)
    graceMinutes: 15,           // ...אבל ברבע השעה הראשונה אחרי שקבע (או העביר) - אפשר תמיד לבטל או להעביר (נרשם בטעות)
    dayBeforeFrom: 19 * 60,     // תזכורת "מחר יש שיעור" נשלחת בערב שלפני, בין 19:00
    dayBeforeUntil: 22 * 60,    // ל-22:00
    noteRetentionMonths: 3,     // סיכומי שיעור (וקבצים שלהם) נמחקים 3 חודשים אחרי השיעור
    attachmentRetentionMonths: 1, // קבצים שתלמיד צירף לשיעור נמחקים חודש אחרי השיעור
    lessonRetentionMonths: 3    // שיעורים נמחקים 3 חודשים אחרי שהתקיימו (שיעור שלא שולם נשאר עד שישולם)
};

// ---------------- חוקים שהמורה משנה מהאפליקציה ----------------
// המורה שומר ב-/Settings/Rules רק את מה ששינה; כל השאר נשאר כמו ב-RULES למעלה.
// כל ערך נבדק כאן (טווח מותר), כך שערך שגוי במסד לא שובר את היומן.

const DEFAULT_RULES = Object.freeze({ ...RULES });

/** השדות שאפשר לשנות, והטווח המותר לכל אחד. */
const EDITABLE_RULES = {
    breakMinutes: [0, 60],
    cancelMinHours: [0, 72],
    dayStart: [6 * 60, 23 * 60],
    lastStart: [6 * 60, 23 * 60],
    fridayEnd: [6 * 60, 23 * 60],
    maxDaysAhead: [1, 60],
    minMinutesAhead: [0, 24 * 60],
    noteRetentionMonths: [1, 24],
    attachmentRetentionMonths: [1, 12],
    lessonRetentionMonths: [3, 24]
};

/** מיזוג ההגדרות השמורות עם ברירות המחדל (ערך לא תקין = ברירת המחדל). */
function mergeRules(saved) {
    const merged = { ...DEFAULT_RULES };
    for (const [key, [min, max]] of Object.entries(EDITABLE_RULES)) {
        const raw = saved && saved[key];
        const value = Number(raw);
        if (raw !== undefined && raw !== null && raw !== "" && Number.isFinite(value) && value >= min && value <= max) {
            merged[key] = Math.round(value);
        }
    }
    // סדר הגיוני: השיעור האחרון לא לפני הראשון, ומשבצות ברבע שעה
    if (merged.lastStart < merged.dayStart) merged.lastStart = merged.dayStart;
    for (const key of ["dayStart", "lastStart"]) merged[key] -= merged[key] % RULES.slotMinutes;
    return merged;
}

const RULES_CACHE_MS = 60 * 1000;
let rulesLoadedAt = 0;

/**
 * טוען את החוקים העדכניים לתוך RULES (עם מטמון של דקה, כדי לא לקרוא מהמסד בכל בקשה).
 * כל פונקציה שמשתמשת בחוקים קוראת לזה בהתחלה. fresh = בלי מטמון (למורה, שרואה מיד מה שינה).
 */
async function loadRules(fresh = false) {
    if (!fresh && Date.now() - rulesLoadedAt < RULES_CACHE_MS) return RULES;
    const [saved, link, vacations] = await Promise.all([
        admin.database().ref("Settings/Rules").once("value").then(snap => snap.val()),
        admin.database().ref("Settings/Online/Link").once("value").then(snap => snap.val()),
        admin.database().ref("Vacations").once("value").then(snap => snap.val())
    ]);
    Object.assign(RULES, mergeRules(saved));
    // חופשות של המורה: בימים האלה אי אפשר לקבוע או להעביר שיעור (vacations.js)
    RULES.vacations = toVacationList(vacations);
    // הקישור הקבוע לשיעורים אונליין (גוגל מיט). בלי קישור - אין אפשרות לקבוע שיעור אונליין.
    RULES.onlineLink = isValidLink(normalizeLink(link)) ? normalizeLink(link) : "";
    rulesLoadedAt = Date.now();
    return RULES;
}

/** /Vacations -> [{ id, From, To, Note }] ממוין לפי תאריך התחלה (רק רשומות תקינות). */
function toVacationList(raw) {
    return Object.entries(raw || {})
        .map(([id, v]) => ({ id, From: v && v.From, To: v && v.To, Note: (v && v.Note) || "" }))
        .filter(v => DATE_RE.test(v.From || "") && DATE_RE.test(v.To || "") && v.From <= v.To)
        .sort((a, b) => a.From.localeCompare(b.From));
}

/** החופשה שהתאריך נופל בה, או null. */
function vacationOn(date, vacations = RULES.vacations) {
    return (vacations || []).find(v => v.From <= date && date <= v.To) || null;
}

/** גוגל מיט נותן קישור בלי https:// (meet.google.com/abc-defg-hij) - מוסיפים אותו; http הופך ל-https. */
function normalizeLink(link) {
    if (typeof link !== "string") return "";
    let s = link.trim();
    if (!s) return "";
    if (/^http:\/\//i.test(s)) s = "https://" + s.slice(7);
    else if (!/^https:\/\//i.test(s)) s = "https://" + s;
    return s;
}

/** קישור לשיעור אונליין: https בלבד, לא ארוך מדי. */
function isValidLink(link) {
    return typeof link === "string" && /^https:\/\/[^\s]+$/.test(link.trim()) && link.trim().length <= 500;
}

/** החוקים שהאפליקציה צריכה כדי לצייר את היומן (מגיעים עם getSchedule). */
function publicRules() {
    const { breakMinutes, cancelMinHours, graceMinutes, dayStart, lastStart, fridayEnd, maxDaysAhead, minMinutesAhead, slotMinutes,
        noteRetentionMonths, attachmentRetentionMonths } = RULES;
    return { breakMinutes, cancelMinHours, graceMinutes, dayStart, lastStart, fridayEnd, maxDaysAhead, minMinutesAhead, slotMinutes,
        noteRetentionMonths, attachmentRetentionMonths, onlineEnabled: !!RULES.onlineLink };
}

// ---------------- עזרי תאריך/שעה ----------------

const DATE_RE = /^\d{4}-\d{2}-\d{2}$/;
const TIME_RE = /^\d{2}:\d{2}$/;

function toMinutes(hhmm) {
    const [h, m] = String(hhmm).split(":").map(Number);
    return h * 60 + m;
}

function fromMinutes(min) {
    return `${String(Math.floor(min / 60)).padStart(2, "0")}:${String(min % 60).padStart(2, "0")}`;
}

function addDays(dateStr, n) {
    const [y, m, d] = dateStr.split("-").map(Number);
    const dt = new Date(Date.UTC(y, m - 1, d + n));
    return dt.toISOString().slice(0, 10);
}

function dayOfWeek(dateStr) {
    const [y, m, d] = dateStr.split("-").map(Number);
    return new Date(Date.UTC(y, m - 1, d)).getUTCDay(); // 0 = ראשון ... 6 = שבת
}

function daysBetween(fromStr, toStr) {
    const [y1, m1, d1] = fromStr.split("-").map(Number);
    const [y2, m2, d2] = toStr.split("-").map(Number);
    return Math.round((Date.UTC(y2, m2 - 1, d2) - Date.UTC(y1, m1 - 1, d1)) / 86400000);
}

/** התאריך והשעה עכשיו בישראל (לא לפי השעון של השרת או של המכשיר). */
/** האם ההרשמה לרשימת ההמתנה כבר לא רלוונטית: היום עבר, או שהשעה שביקשו היום כבר עברה. */
function waitPassed(date, w, now) {
    if (date < now.date) return true;
    return date === now.date && !!(w && w.Start) && toMinutes(w.Start) <= now.minutes;
}

function israelNow() {
    const parts = new Intl.DateTimeFormat("en-CA", {
        timeZone: TIME_ZONE, year: "numeric", month: "2-digit", day: "2-digit",
        hour: "2-digit", minute: "2-digit", hour12: false
    }).formatToParts(new Date());
    const p = {};
    parts.forEach(part => { p[part.type] = part.value; });
    return { date: `${p.year}-${p.month}-${p.day}`, minutes: (Number(p.hour) % 24) * 60 + Number(p.minute) };
}

/** השעה בישראל (HH:MM) של רגע מסוים במילישניות. */
function israelClock(ms) {
    return new Intl.DateTimeFormat("en-GB", { timeZone: TIME_ZONE, hour: "2-digit", minute: "2-digit", hour12: false })
        .format(new Date(Number(ms)));
}

const sameEmail = (a, b) => !!a && !!b && String(a).toLowerCase() === String(b).toLowerCase();

function isActiveOn(item, dateStr) {
    if (item.ValidFromDateString && dateStr < item.ValidFromDateString) return false;
    if (item.ValidUntilDateString && dateStr > item.ValidUntilDateString) return false;
    return true;
}

// ---------------- קריאת נתונים ----------------

/** קורא את כל מה שצריך כדי לחשב את היומן בטווח תאריכים. */
// withHolds: גם השעות ששמורות עכשיו למישהו מרשימת ההמתנה (/WaitlistHolds) - רק בפעולות של תלמידים
async function loadScheduleData(fromStr, toStr, { withHolds = false } = {}) {
    const db = admin.database();
    const [lessonsSnap, recurringSnap, blocksSnap, cancelledSnap, holdsSnap] = await Promise.all([
        db.ref("Lessons").orderByChild("DateString").startAt(fromStr).endAt(toStr).once("value"),
        db.ref("RecurringLessons").once("value"),
        db.ref("RecurringBlocks").once("value"),
        db.ref("CancelledRecurringLessons").orderByChild("DateString").startAt(fromStr).endAt(toStr).once("value"),
        withHolds ? db.ref("WaitlistHolds").orderByKey().startAt(fromStr).endAt(toStr).once("value") : Promise.resolve(null)
    ]);
    return {
        lessons: lessonsSnap.val() || {},
        recurring: recurringSnap.val() || {},
        blocks: blocksSnap.val() || {},
        cancelled: cancelledSnap.val() || {},
        holds: holdsSnap ? holdsSnap.val() || {} : null
    };
}

/**
 * כל מה שתופס זמן ביום מסוים: שיעורים רגילים, שיעורים קבועים (שלא בוטלו השבוע), חסימות.
 * כל פריט: { id, kind, start, durationMinutes, email, ... }.
 * הזמן התפוס בפועל = durationMinutes + הפסקה.
 */
function buildDay(dateStr, data) {
    const dow = dayOfWeek(dateStr);
    const items = [];

    for (const [id, l] of Object.entries(data.lessons)) {
        if (l.DateString !== dateStr || !l.StartTimeString) continue;
        const blocked = l.StudentEmail === "Blocked";
        items.push({
            id, kind: blocked ? "block" : "lesson",
            start: l.StartTimeString, durationMinutes: Number(l.DurationMinutes) || 0,
            email: blocked ? null : l.StudentEmail, name: l.StudentName, kidId: blocked ? null : (l.KidId || null),
            subject: l.Subject, notes: l.StudentNotes || "",
            online: !!l.IsOnline, link: l.OnlineLink || "",
            bookedAt: Number(l.BookedAt) || null,
            pending: !blocked && !!l.Pending, // שיעור לאותו יום שמחכה לאישור של המורה
            moveFrom: (!blocked && l.Pending && l.MoveFrom) || null // בקשה להעביר שיעור קיים להיום
        });
    }

    for (const [id, b] of Object.entries(data.blocks)) {
        if (b.DayOfWeek !== dow || !isActiveOn(b, dateStr) || !b.StartTime || !b.EndTime) continue;
        items.push({
            id, kind: "recurringBlock", start: b.StartTime, endTime: b.EndTime,
            durationMinutes: Math.max(0, toMinutes(b.EndTime) - toMinutes(b.StartTime) - RULES.breakMinutes),
            email: null
        });
    }

    for (const [id, r] of Object.entries(data.recurring)) {
        if (r.DayOfWeek !== dow || !isActiveOn(r, dateStr) || !r.StartTime) continue;
        const cancelled = Object.values(data.cancelled).some(c =>
            c.DateString === dateStr && c.StartTime === r.StartTime && sameEmail(c.StudentEmail, r.StudentEmail));
        if (cancelled) continue;
        items.push({
            id, kind: "recurring", start: r.StartTime, durationMinutes: Number(r.DurationMinutes) || 0,
            email: r.StudentEmail, name: r.StudentName, kidId: r.KidId || null,
            subject: r.Subject, notes: r.StudentNotes || "",
            online: !!r.IsOnline, link: r.OnlineLink || ""
        });
    }

    // שעה ששמורה למי שקיבל הודעה מרשימת ההמתנה (עד Until). לכל השאר היא תפוסה.
    for (const [uid, h] of Object.entries((data.holds && data.holds[dateStr]) || {})) {
        if (!h || !h.Start || !(Number(h.Until) > Date.now())) continue;
        items.push({
            id: uid, kind: "hold", start: h.Start, durationMinutes: Number(h.Duration) || 60,
            email: null, holdEmail: h.Email, name: h.Name, until: Number(h.Until)
        });
    }

    return items.sort((a, b) => toMinutes(a.start) - toMinutes(b.start));
}

const isBlockItem = item => item.kind === "block" || item.kind === "recurringBlock";

/** "12/12 בשעה 18:00" - מאיפה מבקשים להעביר את השיעור. */
const moveFromText = m => `${Number(m.Date.slice(8))}/${Number(m.Date.slice(5, 7))} בשעה ${m.Start}`;

function durationText(minutes) {
    const m = Number(minutes) || 60;
    return m === 60 ? "שעה" : m === 90 ? "שעה וחצי" : m === 120 ? "שעתיים" : `${m} דק'`;
}

/** מה שתלמיד מקבל: את השיעורים שלו עם כל הפרטים, ואת כל השאר רק כ"תפוס". */
function toStudentEntry(dateStr, item, viewerEmail) {
    const mine = sameEmail(item.email, viewerEmail);
    const entry = {
        DateString: dateStr,
        StartTimeString: item.start,
        DurationMinutes: item.durationMinutes,
        IsMine: mine,
        IsRecurring: mine && item.kind === "recurring"
    };
    // זמן שהמורה חסם: לא יתפנה, ולכן אי אפשר לחכות לו ברשימת ההמתנה
    if (isBlockItem(item)) {
        entry.IsBlocked = true;
        entry.EndTime = item.endTime || fromMinutes(toMinutes(item.start) + item.durationMinutes);
    }
    if (mine && item.pending) entry.Pending = true;
    if (mine && item.moveFrom) entry.MoveFrom = moveFromText(item.moveFrom);
    if (mine) {
        entry.Subject = item.subject || "";
        entry.StudentNotes = item.notes || "";
        if (item.online) {
            entry.IsOnline = true;
            entry.OnlineLink = item.link || RULES.onlineLink || "";
        }
        if (item.kidId) {
            // חשבון משפחתי: לאיזה ילד השיעור
            entry.KidId = item.kidId;
            entry.StudentName = item.name || "";
        }
        if (item.kind === "recurring") entry.RecurringId = item.id;
        else entry.Id = item.id;
        // עד מתי אפשר לבטל/להעביר בלי מגבלת השעות (רבע שעה אחרי הקביעה), במילישניות
        const graceUntil = graceEnd(item);
        if (graceUntil && graceUntil > Date.now()) entry.GraceUntil = graceUntil;
    }
    return entry;
}

/**
 * מה שהמורה מקבל: כל הפרטים של כל פריט, כולל המפתח שלו במסד (כדי לבטל/למחוק ישירות),
 * ופרטי התלמיד מהפרופיל העדכני שלו (students = מפה מאימייל לפרופיל): שם, טלפון, כתובת, כיתה.
 * בחשבון משפחתי השם, הכיתה והיחידות הם של הילד, והטלפון והכתובת של החשבון.
 */
function toAdminEntry(dateStr, item, students) {
    const isBlock = item.kind === "block" || item.kind === "recurringBlock";
    const entry = {
        DateString: dateStr,
        StartTimeString: item.start,
        DurationMinutes: item.durationMinutes,
        Kind: item.kind,
        Id: item.id,
        IsRecurring: item.kind === "recurring" || item.kind === "recurringBlock"
    };
    if (item.pending) entry.Pending = true;
    if (item.moveFrom) entry.MoveFrom = moveFromText(item.moveFrom);
    if (item.kind === "hold") {
        // שעה ששמורה למי שקיבל הודעה מרשימת ההמתנה
        entry.StudentName = item.name || item.holdEmail || "";
        entry.StudentEmail = item.holdEmail || "";
        entry.HoldUntil = israelClock(item.until);
        return entry;
    }
    if (isBlock) {
        entry.EndTime = item.endTime || fromMinutes(toMinutes(item.start) + item.durationMinutes + RULES.breakMinutes);
    } else {
        const student = students[String(item.email || "").toLowerCase()] || null;
        const kid = item.kidId && student && student.Kids ? student.Kids[item.kidId] : null;
        const learner = kid || (item.kidId ? null : student);

        entry.StudentEmail = item.email || "";
        entry.StudentName = (learner && learner.FullName) || item.name || item.email || "";
        entry.Subject = item.subject || "";
        entry.StudentNotes = item.notes || "";
        if (item.online) {
            entry.IsOnline = true;
            entry.OnlineLink = item.link || RULES.onlineLink || "";
        }
        if (item.kidId) {
            entry.KidId = item.kidId;
            entry.ParentName = (student && student.FullName) || "";
        }
        if (student) {
            entry.StudentPhone = student.Phone || "";
            entry.StudentAddress = student.Address || "";
        }
        if (learner) {
            entry.Grade = learner.Grade || "";
            entry.Units = learner.Units || "";
        }
    }
    return entry;
}

/** מפה מאימייל (באותיות קטנות) לפרופיל העדכני של התלמיד. */
async function loadStudentsByEmail() {
    const snap = await admin.database().ref("Students").once("value");
    const byEmail = {};
    Object.values(snap.val() || {}).forEach(s => {
        if (s && s.Email) byEmail[String(s.Email).toLowerCase()] = s;
    });
    return byEmail;
}

/**
 * מי לומד בשיעור. בחשבון רגיל - בעל החשבון. בחשבון משפחתי (IsParent) חובה לבחור ילד מהרשימה שלו.
 * מחזיר { kidId, name } (kidId = null בחשבון רגיל).
 */
function resolveLearner(student, kidId) {
    if (student && student.IsParent) {
        const kid = typeof kidId === "string" && kidId && student.Kids ? student.Kids[kidId] : null;
        if (!kid || !kid.FullName) {
            throw new HttpsError("invalid-argument", "צריך לבחור עבור איזה ילד/ה השיעור.");
        }
        return { kidId, name: kid.FullName };
    }
    return { kidId: null, name: (student && (student.FullName || student.Email)) || "" };
}

/** שם לתצוגה במיילים למורה: "נועה (ילד/ה של רינה)" בחשבון משפחתי. */
function displayName(learner, student, email) {
    if (learner.kidId) return `${learner.name} (${(student && student.FullName) || email})`;
    return learner.name || email;
}

const isAdminEmail = email => sameEmail(email, ADMIN_EMAIL);

function requireAuth(context) {
    if (!context.auth || !context.auth.token || !context.auth.token.email) {
        throw new HttpsError("unauthenticated", "צריך להתחבר כדי לגשת ליומן.");
    }
    return { uid: context.auth.uid, email: String(context.auth.token.email).toLowerCase() };
}

// ==========================================
// getSchedule - היומן לטווח תאריכים
// ==========================================

/** כמה ימים אחורה מוצגת היסטוריית השיעורים ("השיעורים שלי"). */
const HISTORY_DAYS = 92;
const MAX_HISTORY = 80;

/**
 * השיעורים של התלמיד/ההורה שכבר הסתיימו ב-3 החודשים האחרונים - רגילים ומופעים של שיעורים קבועים
 * (בלי מופעים שבוטלו), מהחדש לישן. לכל שיעור: HasNote (יש סיכום) ו-Files (קבצים שהתלמיד צירף).
 */
async function loadStudentHistory(email, now) {
    const from = addDays(now.date, -HISTORY_DAYS);
    const [data, attachments, notesSnap] = await Promise.all([
        loadScheduleData(from, now.date),
        loadAttachments(from, now.date),
        admin.database().ref("LessonNotes").orderByChild("StudentEmail").equalTo(email).once("value")
    ]);
    const notes = notesSnap.val() || {};
    const past = [];
    for (let d = now.date; d >= from; d = addDays(d, -1)) {
        for (const item of buildDay(d, data)) {
            if (item.kind !== "lesson" && item.kind !== "recurring") continue;
            if (!sameEmail(item.email, email)) continue;
            // היום: רק שיעורים שכבר נגמרו
            if (d === now.date && toMinutes(item.start) + item.durationMinutes > now.minutes) continue;
            const entry = toStudentEntry(d, item, email);
            const key = lessonNoteKey(d, item.kind, item.id);
            entry.HasNote = !!notes[key];
            if (attachments[key]) entry.Files = attachmentsForEntry(attachments[key], true);
            past.push(entry);
        }
        if (past.length >= MAX_HISTORY) break;
    }
    return past
        .sort((a, b) => (b.DateString + b.StartTimeString).localeCompare(a.DateString + a.StartTimeString))
        .slice(0, MAX_HISTORY);
}
// קלט: { from: "YYYY-MM-DD", to: "YYYY-MM-DD", includeHistory?: bool }
// פלט: { today, nowMinutes, days: { "YYYY-MM-DD": [entries] }, history?: [entries] }
exports.getSchedule = regional.https.onCall(async (data, context) => {
    const { uid, email } = requireAuth(context);
    await loadRules(isAdminEmail(email));
    const from = data && data.from;
    const to = data && data.to;

    if (!DATE_RE.test(from || "") || !DATE_RE.test(to || "")) {
        throw new HttpsError("invalid-argument", "טווח תאריכים לא תקין.");
    }
    const span = daysBetween(from, to);
    if (span < 0 || span > RULES.maxRangeDays) {
        throw new HttpsError("invalid-argument", "טווח תאריכים ארוך מדי.");
    }

    const now = israelNow();
    const isAdmin = isAdminEmail(email);
    const [scheduleData, students, attachments, waitlist] = await Promise.all([
        loadScheduleData(from, to, { withHolds: true }),
        isAdmin ? loadStudentsByEmail() : Promise.resolve(null),
        loadAttachments(from, to),
        admin.database().ref("Waitlist").orderByKey().startAt(from).endAt(to).once("value").then(snap => snap.val() || {})
    ]);

    // הרשמות לרשימת ההמתנה ששעתן כבר עברה - לא מציגים (גם לא למורה). המחיקה עצמה ב-releaseExpiredHolds
    for (const [date, entries] of Object.entries(waitlist)) {
        for (const [id, w] of Object.entries(entries || {})) if (waitPassed(date, w, now)) delete entries[id];
        if (!Object.keys(entries || {}).length) delete waitlist[date];
    }
    const days = {};
    for (let i = 0; i <= span; i++) {
        const dateStr = addDays(from, i);
        // שעה ששמורה מרשימת ההמתנה: המורה רואה אותה ברשימת ההמתנה של היום, ומי שהיא שמורה לו - כפנויה
        days[dateStr] = buildDay(dateStr, scheduleData)
            .filter(item => item.kind !== "hold" || isAdmin || !sameEmail(item.holdEmail, email))
            .map(item => {
            const entry = isAdmin ? toAdminEntry(dateStr, item, students) : toStudentEntry(dateStr, item, email);
            const record = (item.kind === "lesson" || item.kind === "recurring") && (isAdmin || entry.IsMine)
                ? attachments[lessonNoteKey(dateStr, item.kind, item.id)] : null;
            if (record) entry.Files = attachmentsForEntry(record, !isAdmin);
            return entry;
        });
    }

    // שיעורים שהתלמיד ביקש להפוך לקבועים (מחכים לאישור של המורה)
    if (!isAdmin) {
        const requests = (await admin.database().ref("RecurringRequests").once("value")).val() || {};
        for (const list of Object.values(days)) {
            for (const e of list) if (e.IsMine && e.Id && requests[e.Id]) e.RecurringRequested = true;
        }
    }

    const result = { today: now.date, nowMinutes: now.minutes, cancelMinHours: RULES.cancelMinHours, rules: publicRules(), days };
    // מחירים לתלמיד: לפי משך, עם המחיר המיוחד שלו אם יש (רק אם המורה הגדיר מחירים)
    if (!isAdmin) {
        const pay = (await admin.database().ref("Settings/Payments").once("value")).val() || {};
        const special = Number((pay.StudentPrices || {})[uid]) || 0;
        const { defaultPrice } = require("./payments")._internal;
        const prices = {};
        for (const d of RULES.durations) {
            const p = defaultPrice(d, pay, special);
            if (p > 0) prices[d] = p;
        }
        if (Object.keys(prices).length) result.prices = prices;
    }
    // חופשות שנוגעות בטווח (גם למורה וגם לתלמיד)
    result.vacations = (RULES.vacations || []).filter(v => v.From <= to && v.To >= from)
        .map(v => ({ From: v.From, To: v.To })); // בלי ההערה - היא רק למורה

    // רשימת ההמתנה: המורה רואה מי מחכה לכל יום; תלמיד - לאילו ימים הוא נרשם
    if (isAdmin) {
        result.waitlistByDate = {};
        for (const [date, entries] of Object.entries(waitlist)) {
            result.waitlistByDate[date] = Object.values(entries || {})
                .sort((a, b) => (Number(a.CreatedAt) || 0) - (Number(b.CreatedAt) || 0))
                .map(w => (w.Name || w.Email) + (w.Start ? ` · ${w.Start} (${durationText(w.Duration)})` : ""));
        }
        for (const [date, holds] of Object.entries(scheduleData.holds || {})) {
            const lines = Object.values(holds || {}).filter(h => h && Number(h.Until) > Date.now())
                .map(h => `${h.Name || h.Email} · ${h.Start} (${durationText(h.Duration)}) · קיבל/ה הודעה, שמור עד ${israelClock(h.Until)}`);
            if (lines.length) result.waitlistByDate[date] = [...lines, ...(result.waitlistByDate[date] || [])];
        }
    } else {
        result.waitlistDates = Object.keys(waitlist).filter(date => waitlist[date] && waitlist[date][uid]);
        // השעה והאורך שהתלמיד ביקש (הרשמות ישנות ליום שלם - בלי)
        result.waitlistTimes = {};
        for (const date of result.waitlistDates) {
            const w = waitlist[date][uid];
            if (w.Start) result.waitlistTimes[date] = { Start: w.Start, Duration: Number(w.Duration) || 60 };
        }
    }

    if (data.includeHistory && !isAdmin) {
        result.history = await loadStudentHistory(email, now);
    }

    return result;
});

// ==========================================
// bookLesson - קביעת שיעור ע"י תלמיד
// ==========================================
// קלט: { date, start, duration, subject, notes, dryRun? }
// dryRun=true בודק את החוקים בלי לשמור (כדי להודיע על התנגשות מוקדם).

/** בודק שהתלמיד רשאי לקבוע את השיעור הזה. זורק HttpsError עם הסבר בעברית אם לא. */
function validateBooking(req, now, dayItems, email, kidId = null) {
    const { date, start, duration } = req;
    const startMin = toMinutes(start);
    const endWithBreak = startMin + duration + RULES.breakMinutes;
    const dow = dayOfWeek(date);

    if (dow === 6) throw new HttpsError("failed-precondition", "בשבת אין שיעורים.");
    if (vacationOn(date)) throw new HttpsError("failed-precondition", "לא ניתן לקבוע שיעורים בתאריך הזה.");
    if (startMin % RULES.slotMinutes !== 0 || startMin < RULES.dayStart || startMin > RULES.lastStart) {
        throw new HttpsError("failed-precondition", "השעה שנבחרה מחוץ לשעות הפעילות.");
    }
    if (dow === 5 && endWithBreak > RULES.fridayEnd) {
        throw new HttpsError("failed-precondition", "בשישי לא ניתן לסיים אחרי 14:00.");
    }

    // לאותו יום אפשר לקבוע כל שעה שעוד לא הגיעה - כבקשה שהמורה צריך לאשר (bookLesson)
    const daysAhead = daysBetween(now.date, date);
    if (daysAhead < 0 || (daysAhead === 0 && startMin <= now.minutes)) {
        throw new HttpsError("failed-precondition", "השעה הזאת כבר עברה.");
    }
    if (daysAhead > RULES.maxDaysAhead) {
        throw new HttpsError("failed-precondition", "לא ניתן לקבוע שיעור יותר משבועיים מראש.");
    }

    // שיעור אחד ביום לכל תלמיד (בחשבון משפחתי - לכל ילד בנפרד)
    if (dayItems.some(item => sameEmail(item.email, email) && (item.kidId || null) === (kidId || null))) {
        throw new HttpsError("failed-precondition", kidId ? "לילד/ה הזה/ו כבר יש שיעור ביום הזה." : "ניתן לקבוע רק שיעור אחד ביום.");
    }

    const conflict = dayItems.some(item => {
        if (item.kind === "hold" && sameEmail(item.holdEmail, email)) return false; // השעה שמורה בשבילו
        const s = toMinutes(item.start);
        const e = s + item.durationMinutes + RULES.breakMinutes;
        return startMin < e && endWithBreak > s;
    });
    if (conflict) {
        throw new HttpsError("failed-precondition", "הזמן מתנגש עם שיעור אחר או זמן חסום.");
    }
}

/**
 * מריץ את fn כשהיום "נעול", כך ששתי בקשות לאותו יום לא ירוצו במקביל
 * (ושני תלמידים לא יוכלו לקבוע את אותה משבצת באותו רגע).
 */
async function withDayLock(date, fn) {
    const ref = admin.database().ref(`BookingLocks/${date}`);
    for (let attempt = 0; attempt < 15; attempt++) {
        const { committed } = await ref.transaction(current => {
            const nowMs = Date.now();
            if (current && current.expiresAt > nowMs) return; // נעול - מבטלים את הטרנזקציה
            return { expiresAt: nowMs + 20000 };
        });
        if (committed) {
            try {
                return await fn();
            } finally {
                await ref.remove();
            }
        }
        await new Promise(resolve => setTimeout(resolve, 300));
    }
    throw new HttpsError("aborted", "המערכת עמוסה כרגע, נסה שוב בעוד רגע.");
}

exports.bookLesson = regional.https.onCall(async (data, context) => {
    const { uid, email } = requireAuth(context);
    await loadRules();
    if (sameEmail(email, ADMIN_EMAIL)) {
        throw new HttpsError("permission-denied", "המורה קובע שיעורים מלוח הבקרה.");
    }

    const req = {
        date: data && data.date,
        start: data && data.start,
        duration: Number(data && data.duration),
        subject: data && data.subject,
        notes: (data && typeof data.notes === "string") ? data.notes : "",
        kidId: data && data.kidId,
        online: !!(data && data.online),
        dryRun: !!(data && data.dryRun)
    };
    if (req.online && !RULES.onlineLink) {
        throw new HttpsError("failed-precondition", "שיעורים אונליין לא זמינים כרגע.");
    }

    if (!DATE_RE.test(req.date || "") || !TIME_RE.test(req.start || "")) {
        throw new HttpsError("invalid-argument", "תאריך או שעה לא תקינים.");
    }
    if (!RULES.durations.includes(req.duration)) {
        throw new HttpsError("invalid-argument", "משך שיעור לא תקין.");
    }
    if (!req.dryRun && !RULES.subjects.includes(req.subject)) {
        throw new HttpsError("invalid-argument", "מקצוע לא תקין.");
    }
    if (req.notes.length > RULES.maxNotesLength) {
        throw new HttpsError("invalid-argument", "ההערה ארוכה מדי.");
    }

    const db = admin.database();
    const student = (await db.ref(`Students/${uid}`).once("value")).val();
    const learner = resolveLearner(student, req.kidId);

    const check = async () => {
        const scheduleData = await loadScheduleData(req.date, req.date, { withHolds: true });
        validateBooking(req, israelNow(), buildDay(req.date, scheduleData), email, learner.kidId);
    };
    // שיעור לאותו יום הוא בקשה: הזמן נתפס, והמורה מאשר או דוחה (adminRespondPending)
    const pending = req.date === israelNow().date;

    if (req.dryRun) {
        await check();
        return { ok: true };
    }

    const result = await withDayLock(req.date, async () => {
        await check();

        const studentName = displayName(learner, student, email);
        const lessonRef = await db.ref("Lessons").push({
            DateString: req.date,
            StartTimeString: req.start,
            DurationMinutes: req.duration,
            StudentEmail: email,
            StudentName: learner.name || email,
            ...(learner.kidId ? { KidId: learner.kidId } : {}),
            Subject: req.subject,
            StudentNotes: req.notes,
            ...(req.online ? { IsOnline: true } : {}), // הקישור תמיד מההגדרות (Settings/Online/Link)
            IsRecurring: false,
            ...(pending ? { Pending: true } : {}),
            BookedAt: Date.now() // לרבע השעה שבה אפשר לבטל/להעביר בלי מגבלה
        });

        if (pending) {
            // התראה לטלפון של המורה + מייל
            await notify.notifyTeacher({
                title: "בקשה לשיעור היום",
                body: `${studentName} מבקש/ת שיעור היום ב-${req.start} (${durationText(req.duration)}). צריך לאשר ביומן.`,
                emailBody: `${studentName} ביקש/ה שיעור${req.online ? " אונליין" : ""} ב${req.subject} היום (${req.date}) ב-${req.start} למשך ${req.duration} דקות.\nהערות: ${req.notes || "אין"}\n\nהשיעור מחכה לאישור שלך ביומן באפליקציה (לחיצה על השיעור). אם לא יאושר עד שעת השיעור - הוא יבוטל.`
            });
        } else {
            // מייל התראה למורה (נשלח ע"י sendQueuedEmail)
            await notify.queueEmail({
                subject: `שיעור חדש נקבע: ${studentName}`,
                body: `התלמיד/ה ${studentName} קבע/ה שיעור${req.online ? " אונליין" : ""} ב${req.subject} לתאריך ${req.date} ב-${req.start} למשך ${req.duration} דקות.\nהערות: ${req.notes || "אין"}`
            });
        }

        return { ok: true, id: lessonRef.key, ...(pending ? { pending: true } : {}) };
    });

    // השעה הייתה שמורה לו מרשימת ההמתנה - השמירה נגמרת (והבא בתור מקבל את מה שנשאר פנוי)
    await db.ref(`WaitlistHolds/${req.date}/${uid}`).remove();

    const when = notify.formatDateHe(req.date, true);
    if (pending) {
        await notify.notifyStudent(email, {
            emailSubject: `הבקשה לשיעור היום נשלחה: ${req.start}`,
            emailBody: name => notify.studentEmail(name, [
                `ביקשת שיעור ב${req.subject} היום בשעה ${req.start} (${req.duration} דקות).`,
                "שיעור באותו יום צריך אישור של אופק. השעה שמורה לך, ותקבל/י הודעה כשהוא יאשר."
            ])
        });
        return result;
    }

    // מייל אישור לתלמיד (אחרי שחרור הנעילה, כדי לא לעכב הזמנות אחרות לאותו יום)
    await notify.notifyStudent(email, {
        emailSubject: `השיעור נקבע: ${when} בשעה ${req.start}`,
        emailBody: name => notify.studentEmail(name, [
            `${notify.whose(learner.kidId && learner.name)} ב${req.subject} נקבע ל${when} בשעה ${req.start} (${req.duration} דקות).`,
            ...(req.online ? ["", `השיעור אונליין. הקישור לשיעור: ${RULES.onlineLink}`] : []),
            "",
            `אפשר לבטל דרך האפליקציה עד ${RULES.cancelMinHours} שעות לפני תחילת השיעור.`,
            "נתראה!"
        ])
    });

    return result;
});

// ==========================================
// adminRespondPending - המורה מאשר או דוחה בקשה לשיעור באותו יום
// ==========================================
// קלט: { id, approve }. אישור - השיעור נשאר (בלי Pending). דחייה - השיעור נמחק.

/** מוחק את השיעור וכל מה שנקשר אליו (קבצים שהתלמיד צירף). */
async function deleteLessonRecord(date, id) {
    await removeAttachments(lessonNoteKey(date, "lesson", id));
    await admin.database().ref(`Lessons/${id}`).remove();
}

exports.adminRespondPending = regional.https.onCall(async (data, context) => {
    const { email } = requireAuth(context);
    if (!isAdminEmail(email)) throw new HttpsError("permission-denied", "רק המורה יכול לאשר שיעורים.");
    const id = data && data.id;
    const approve = !!(data && data.approve);
    if (typeof id !== "string" || !id || /[.#$\[\]\/]/.test(id)) throw new HttpsError("invalid-argument", "בקשה לא תקינה.");

    const ref = admin.database().ref(`Lessons/${id}`);
    const l = (await ref.once("value")).val();
    if (!l || !l.Pending) throw new HttpsError("not-found", "הבקשה כבר לא מחכה לאישור. ייתכן שהתלמיד ביטל אותה.");

    const kidName = l.KidId ? l.StudentName : null;
    const what = `${notify.whose(kidName)} היום בשעה ${l.StartTimeString}`;
    const move = l.MoveFrom || null;
    const from = move ? moveFromText(move) : "";
    if (approve) {
        const db = admin.database();
        const update = { [`Lessons/${id}/Pending`]: null, [`Lessons/${id}/MoveFrom`]: null };
        if (move) {
            // מבצעים את ההעברה: השיעור המקורי יורד (שיעור קבוע - רק בשבוע הזה), והקבצים שצורפו עוברים איתו
            const oldKey = lessonNoteKey(move.Date, move.Kind, move.Id);
            const attached = (await db.ref(`LessonAttachments/${oldKey}`).once("value")).val();
            if (attached) {
                update[`LessonAttachments/${oldKey}`] = null;
                update[`LessonAttachments/${lessonNoteKey(l.DateString, "lesson", id)}`] = attached;
            }
            if (move.Kind === "lesson") update[`Lessons/${move.Id}`] = null;
            else update[`CancelledRecurringLessons/${db.ref("CancelledRecurringLessons").push().key}`] =
                { DateString: move.Date, StartTime: move.Start, StudentEmail: l.StudentEmail };
        }
        await db.ref().update(update);
        await notify.notifyStudent(l.StudentEmail, move ? {
            pushTitle: "ההעברה אושרה",
            pushBody: name => `היי ${name}, אופק אישר להעביר את השיעור מ-${from} להיום ב-${l.StartTimeString}. נתראה!`,
            emailSubject: `ההעברה אושרה: היום בשעה ${l.StartTimeString}`,
            emailBody: name => notify.studentEmail(name, [`אופק אישר להעביר את ${notify.whose(kidName)} מ-${from} להיום בשעה ${l.StartTimeString} (${l.DurationMinutes} דקות).`, "נתראה!"])
        } : {
            pushTitle: "השיעור אושר",
            pushBody: name => `היי ${name}, אופק אישר את ${what}. נתראה!`,
            emailSubject: `השיעור אושר: היום בשעה ${l.StartTimeString}`,
            emailBody: name => notify.studentEmail(name, [`אופק אישר את ${what} (${l.DurationMinutes} דקות).`, "נתראה!"])
        });
    } else {
        await deleteLessonRecord(l.DateString, id);
        await notify.notifyStudent(l.StudentEmail, move ? {
            pushTitle: "ההעברה לא אושרה",
            pushBody: name => `היי ${name}, אופק לא יכול היום ב-${l.StartTimeString}. השיעור נשאר כמו שהיה (${from}).`,
            emailSubject: `ההעברה להיום לא אושרה`,
            emailBody: name => notify.studentEmail(name, [`אופק לא יכול היום בשעה ${l.StartTimeString}, ולכן ${notify.whose(kidName)} נשאר כמו שהיה: ${from}.`])
        } : {
            pushTitle: "השיעור לא אושר",
            pushBody: name => `היי ${name}, אופק לא יכול היום בשעה ${l.StartTimeString}. אפשר לבחור יום אחר.`,
            emailSubject: `השיעור היום בשעה ${l.StartTimeString} לא אושר`,
            emailBody: name => notify.studentEmail(name, [`אופק לא יכול לקיים את ${what}, והבקשה בוטלה.`, "אפשר לקבוע יום אחר דרך האפליקציה."])
        });
    }
    return { ok: true };
});

/** בקשות להיום שלא אושרו עד שעת השיעור - נמחקות, והתלמיד מקבל הודעה. רץ עם התזכורות (כל 15 דקות). */
async function expirePendingLessons(now) {
    const snap = await admin.database().ref("Lessons").orderByChild("DateString").endAt(now.date).once("value");
    const expired = Object.entries(snap.val() || {}).filter(([, l]) => l && l.Pending &&
        (l.DateString < now.date || toMinutes(l.StartTimeString) <= now.minutes));
    for (const [id, l] of expired) {
        await deleteLessonRecord(l.DateString, id);
        if (l.DateString !== now.date) continue;
        await notify.notifyStudent(l.StudentEmail, {
            pushTitle: "השיעור לא אושר",
            pushBody: name => l.MoveFrom
                ? `היי ${name}, אופק לא הספיק לאשר את ההעברה להיום ב-${l.StartTimeString}, אז השיעור נשאר כמו שהיה (${moveFromText(l.MoveFrom)}).`
                : `היי ${name}, אופק לא הספיק לאשר את השיעור היום ב-${l.StartTimeString}, והבקשה בוטלה.`
        });
    }
    return expired.length;
}

// ==========================================
// cancelLesson - ביטול שיעור (ע"י התלמיד או ע"י המורה)
// ==========================================
// שיעור רגיל נמחק; שיעור קבוע מבוטל רק לתאריך הזה (רשומה ב-CancelledRecurringLessons).
// תלמיד: רק שיעור שלו, ולא פחות מ-RULES.cancelMinHours שעות לפניו. מקבל מייל אישור; המורה מקבל מייל.
// מורה: כל שיעור, בלי מגבלת זמן. התלמיד מקבל התראת פוש + מייל שהשיעור בוטל.
//
// קלט: { date: "YYYY-MM-DD", kind: "lesson" | "recurring", id }

/** כמה דקות נשארו עד תחילת השיעור (שלילי = כבר התחיל/עבר). */
function minutesUntilLesson(date, start, now) {
    return daysBetween(now.date, date) * 24 * 60 + toMinutes(start) - now.minutes;
}

/** זורק HttpsError אם כבר מאוחר מדי לבטל (או להעביר: verb = "להעביר") את השיעור. */
/** סוף "רבע השעה לטעויות" של שיעור שתלמיד קבע/העביר (מילישניות), או null לשיעור בלי זמן קביעה. */
function graceEnd(item) {
    return item.bookedAt ? item.bookedAt + RULES.graceMinutes * 60000 : null;
}

function validateCancel(date, item, now, verb = "לבטל") {
    const minutesLeft = minutesUntilLesson(date, item.start, now);
    if (minutesLeft <= 0) {
        throw new HttpsError("failed-precondition", `השיעור הזה כבר התחיל או הסתיים, ולכן אי אפשר ${verb} אותו.`);
    }
    // ברבע השעה הראשונה אחרי הקביעה - מותר גם פחות מ-cancelMinHours לפני השיעור
    // ברבע השעה הראשונה, או שיעור שעוד מחכה לאישור - מותר לבטל עד שהוא מתחיל
    const inGrace = item.pending || (graceEnd(item) !== null && (now.ms ?? Date.now()) < graceEnd(item));
    if (!inGrace && minutesLeft < RULES.cancelMinHours * 60) {
        throw new HttpsError("failed-precondition",
            `אי אפשר ${verb} שיעור פחות מ-${RULES.cancelMinHours} שעות לפני שהוא מתחיל. אם קרה משהו, צור קשר עם אופק.`);
    }
}

exports.cancelLesson = regional.https.onCall(async (data, context) => {
    const { uid, email } = requireAuth(context);
    await loadRules();
    const date = data && data.date;
    const kind = data && data.kind;
    const id = data && data.id;

    if (!DATE_RE.test(date || "") || (kind !== "lesson" && kind !== "recurring") || typeof id !== "string" || !id) {
        throw new HttpsError("invalid-argument", "בקשת ביטול לא תקינה.");
    }

    const byTeacher = isAdminEmail(email);
    const item = buildDay(date, await loadScheduleData(date, date))
        .find(i => i.kind === kind && i.id === id && (byTeacher || sameEmail(i.email, email)));
    if (!item) {
        throw new HttpsError("not-found", "השיעור לא נמצא. ייתכן שהוא כבר בוטל.");
    }

    const now = israelNow();
    if (!byTeacher) validateCancel(date, item, now);

    const db = admin.database();
    // כל מה שקשור לשיעור הזה נמחק איתו: קבצים שהתלמיד צירף, סיכום (וקבציו) ורישום התשלום
    const key = lessonNoteKey(date, kind, id);
    await Promise.all([
        removeAttachments(key),
        deleteNoteFiles(key),
        db.ref().update({ [`LessonNotes/${key}`]: null, [`Payments/${key}`]: null })
    ]);
    // רישום הביטול לסיכום החודשי של המורה: כמה זמן לפני השיעור בוטל, ומי ביטל
    await db.ref("CancelLog").push({
        Date: date, Start: item.start, Kind: kind, ByTeacher: byTeacher,
        MinutesBefore: minutesUntilLesson(date, item.start, now),
        StudentEmail: item.email || "", StudentName: item.name || "", Subject: item.subject || "", At: Date.now()
    }).catch(e => console.error("CancelLog failed:", e.message));
    if (kind === "lesson") {
        await db.ref(`Lessons/${id}`).remove();
    } else {
        await db.ref("CancelledRecurringLessons").push({
            DateString: date,
            StartTime: item.start,
            StudentEmail: item.email
        });
    }

    const when = notify.formatDateHe(date, true);
    const subject = item.subject || "שיעור";
    const kidName = item.kidId ? item.name : null;

    if (byTeacher) {
        // מודיעים לתלמיד רק על שיעור שעוד לא התחיל (אין טעם להודיע על ביטול של שיעור שעבר)
        if (minutesUntilLesson(date, item.start, now) > 0) {
            await notify.notifyStudent(item.email, {
                pushTitle: "השיעור בוטל",
                pushBody: name => `היי ${name}, אופק ביטל את השיעור${kidName ? ` של ${kidName}` : ""} ב${subject} שנקבע ל${notify.formatDateHe(date)} בשעה ${item.start}.`,
                emailSubject: `השיעור בוטל: ${when} בשעה ${item.start}`,
                emailBody: name => notify.studentEmail(name, [
                    `${notify.whose(kidName)} ב${subject} שנקבע ל${when} בשעה ${item.start} בוטל.`,
                    ...(kind === "recurring" ? [`${notify.whose(kidName, true)} ממשיך כרגיל בשבועות הבאים.`] : []),
                    "",
                    "אפשר לקבוע שיעור אחר דרך האפליקציה. לשאלות אפשר להשיב למייל הזה."
                ])
            });
        }
        return { ok: true };
    }

    const student = (await db.ref(`Students/${uid}`).once("value")).val();
    const studentName = displayName({ kidId: item.kidId, name: kidName || (student && student.FullName) }, student, email);

    await Promise.all([
        notify.queueEmail(kind === "lesson"
            ? {
                subject: `ביטול שיעור: ${studentName}`,
                body: `התלמיד/ה ${studentName} ביטל/ה שיעור רגיל בתאריך ${date} בשעה ${item.start}.`
            }
            : {
                subject: `ביטול שיעור קבוע: ${studentName}`,
                body: `התלמיד/ה ${studentName} ביטל/ה באופן נקודתי את השיעור הקבוע שנקבע לתאריך ${date} בשעה ${item.start}.`
            }),
        notify.notifyStudent(email, {
            emailSubject: `השיעור בוטל: ${when} בשעה ${item.start}`,
            emailBody: name => notify.studentEmail(name, [
                `ביטלת את השיעור${kidName ? ` של ${kidName}` : ""} ב${subject} שנקבע ל${when} בשעה ${item.start}.`,
                ...(kind === "recurring" ? [`${notify.whose(kidName, true)} ממשיך כרגיל בשבועות הבאים.`] : []),
                "",
                "אפשר לקבוע שיעור אחר באפליקציה."
            ])
        })
    ]);

    return { ok: true };
});

// ==========================================
// adminStopRecurring - הפסקת שיעור קבוע / חסימה קבועה מתאריך מסוים והלאה (מורה בלבד)
// ==========================================
// מגדיר תאריך סיום = יום לפני fromDate. אם הם עוד לא התחילו לפני fromDate - נמחקים לגמרי
// (אין היסטוריה לשמור). על שיעור קבוע התלמיד מקבל פוש + מייל.
//
// קלט: { kind: "recurring" | "recurringBlock", id, fromDate: "YYYY-MM-DD" }
exports.adminStopRecurring = regional.https.onCall(async (data, context) => {
    const { email } = requireAuth(context);
    if (!isAdminEmail(email)) {
        throw new HttpsError("permission-denied", "רק המורה יכול לבצע פעולה זו.");
    }

    const kind = data && data.kind;
    const id = data && data.id;
    const fromDate = data && data.fromDate;
    if ((kind !== "recurring" && kind !== "recurringBlock") || typeof id !== "string" || !id || !DATE_RE.test(fromDate || "")) {
        throw new HttpsError("invalid-argument", "בקשה לא תקינה.");
    }

    const ref = admin.database().ref(`${kind === "recurring" ? "RecurringLessons" : "RecurringBlocks"}/${id}`);
    const record = (await ref.once("value")).val();
    if (!record) throw new HttpsError("not-found", "הפריט לא נמצא. ייתכן שכבר הופסק.");

    const newUntil = addDays(fromDate, -1);
    if (record.ValidFromDateString && newUntil < record.ValidFromDateString) {
        await ref.remove();
    } else {
        await ref.update({ ValidUntilDateString: newUntil });
    }

    if (kind === "recurring" && record.StudentEmail) {
        const day = notify.HEBREW_DAYS[record.DayOfWeek] || "";
        const subject = record.Subject || "שיעור";
        const from = notify.formatDateHe(fromDate, true);
        const kidName = record.KidId ? record.StudentName : null;
        await notify.notifyStudent(record.StudentEmail, {
            pushTitle: "השיעור הקבוע הופסק",
            pushBody: name => `היי ${name}, ${notify.whose(kidName, true)} ב${subject} בימי ${day} בשעה ${record.StartTime} הופסק החל מ${notify.formatDateHe(fromDate)}.`,
            emailSubject: `${notify.whose(kidName, true)} בימי ${day} הופסק`,
            emailBody: name => notify.studentEmail(name, [
                `${notify.whose(kidName, true)} ב${subject} בימי ${day} בשעה ${record.StartTime} הופסק החל מ${from}.`,
                "",
                "אפשר להמשיך לקבוע שיעורים דרך האפליקציה. לשאלות אפשר להשיב למייל הזה."
            ])
        });
    }

    return { ok: true };
});

// ==========================================
// adminCreate - יצירת שיעור / שיעור קבוע / חסימה ע"י המורה
// ==========================================
// המורה לא כפוף לחוקי התלמידים (שבועיים מראש, שיעור אחד ביום וכו'),
// אבל עדיין נבדקת חפיפה ביום שנבחר, עם אותו חישוב יום כמו אצל התלמידים.
//
// קלט: { type: "lesson" | "recurringLesson" | "block" | "recurringBlock",
//         date, start, duration? (שיעורים), endTime? (חסימות), subject?, studentUid? }

const ADMIN_TYPES = ["lesson", "recurringLesson", "block", "recurringBlock"];

/** האם הטווח [startMin, endMin) חופף לאחד הפריטים ביום (כל פריט תופס גם את ההפסקה שאחריו). */
function findConflict(startMin, endMin, dayItems) {
    return dayItems.find(item => {
        const s = toMinutes(item.start);
        const e = s + item.durationMinutes + RULES.breakMinutes;
        return startMin < e && endMin > s;
    });
}

/** בודק בקשה של המורה. זורק HttpsError עם הסבר אם אי אפשר. */
function validateAdminCreate(req, dayItems) {
    const { type, date, start } = req;
    const startMin = toMinutes(start);
    const isLesson = type === "lesson" || type === "recurringLesson";
    const dow = dayOfWeek(date);

    if (dow === 6) throw new HttpsError("failed-precondition", "בשבת אין שיעורים.");

    let endMin;
    if (isLesson) {
        endMin = startMin + req.duration + RULES.breakMinutes;
        if (dow === 5 && endMin > RULES.fridayEnd) {
            throw new HttpsError("failed-precondition", "בימי שישי לא ניתן לסיים שיעור אחרי השעה 14:00.");
        }
    } else {
        endMin = toMinutes(req.endTime);
        if (endMin <= startMin) {
            throw new HttpsError("failed-precondition", "שעת הסיום חייבת להיות מאוחרת מההתחלה.");
        }
    }

    if (findConflict(startMin, endMin, dayItems)) {
        throw new HttpsError("failed-precondition", isLesson
            ? "לא ניתן לקבוע את השיעור מכיוון שהוא מתנגש עם שיעור קיים או חסימה."
            : "אי אפשר לחסום את הזמן הזה כי כבר יש בו שיעור או חסימה. קודם צריך לפנות אותו.");
    }
}

exports.adminCreate = regional.https.onCall(async (data, context) => {
    const { email } = requireAuth(context);
    await loadRules();
    if (!isAdminEmail(email)) {
        throw new HttpsError("permission-denied", "רק המורה יכול לבצע פעולה זו.");
    }

    const req = {
        type: data && data.type,
        date: data && data.date,
        start: data && data.start,
        duration: Number(data && data.duration),
        endTime: data && data.endTime,
        subject: data && data.subject,
        studentUid: data && data.studentUid,
        kidId: data && data.kidId
    };
    const isLesson = req.type === "lesson" || req.type === "recurringLesson";

    if (!ADMIN_TYPES.includes(req.type)) throw new HttpsError("invalid-argument", "סוג פעולה לא תקין.");
    if (!DATE_RE.test(req.date || "") || !TIME_RE.test(req.start || "")) {
        throw new HttpsError("invalid-argument", "תאריך או שעה לא תקינים.");
    }
    if (isLesson) {
        if (!RULES.durations.includes(req.duration)) throw new HttpsError("invalid-argument", "משך שיעור לא תקין.");
        if (!RULES.subjects.includes(req.subject)) throw new HttpsError("invalid-argument", "מקצוע לא תקין.");
        if (typeof req.studentUid !== "string" || !req.studentUid) throw new HttpsError("invalid-argument", "לא נבחר תלמיד.");
    } else if (!TIME_RE.test(req.endTime || "")) {
        throw new HttpsError("invalid-argument", "שעת סיום לא תקינה (לדוגמה 18:30).");
    }

    const db = admin.database();
    let student = null;
    let learner = null;
    if (isLesson) {
        student = (await db.ref(`Students/${req.studentUid}`).once("value")).val();
        if (!student || !student.Email) throw new HttpsError("not-found", "התלמיד לא נמצא.");
        learner = resolveLearner(student, req.kidId);
    }

    const result = await withDayLock(req.date, async () => {
        const scheduleData = await loadScheduleData(req.date, req.date);
        validateAdminCreate(req, buildDay(req.date, scheduleData));

        const dow = dayOfWeek(req.date);
        let ref;
        switch (req.type) {
            case "lesson":
                ref = await db.ref("Lessons").push({
                    DateString: req.date, StartTimeString: req.start,
                    StudentName: learner.name, StudentEmail: String(student.Email).toLowerCase(),
                    ...(learner.kidId ? { KidId: learner.kidId } : {}),
                    Subject: req.subject, DurationMinutes: req.duration, StudentNotes: "", IsRecurring: false
                });
                break;
            case "recurringLesson":
                ref = await db.ref("RecurringLessons").push({
                    DayOfWeek: dow, StartTime: req.start,
                    StudentName: learner.name, StudentEmail: String(student.Email).toLowerCase(),
                    ...(learner.kidId ? { KidId: learner.kidId } : {}),
                    Subject: req.subject, DurationMinutes: req.duration,
                    ValidFromDateString: req.date, StudentNotes: ""
                });
                break;
            case "block":
                ref = await db.ref("Lessons").push({
                    DateString: req.date, StartTimeString: req.start,
                    StudentName: `זמן חסום עד ${req.endTime}`, StudentEmail: "Blocked", Subject: "-",
                    DurationMinutes: Math.max(0, toMinutes(req.endTime) - toMinutes(req.start) - RULES.breakMinutes),
                    StudentNotes: ""
                });
                break;
            case "recurringBlock":
                ref = await db.ref("RecurringBlocks").push({
                    DayOfWeek: dow, StartTime: req.start, EndTime: req.endTime, ValidFromDateString: req.date
                });
                break;
        }
        return { ok: true, id: ref.key };
    });

    // התלמיד מקבל פוש + מייל על שיעור שהמורה קבע לו
    if (isLesson) {
        const when = notify.formatDateHe(req.date, true);
        const day = notify.HEBREW_DAYS[dayOfWeek(req.date)];
        const recurring = req.type === "recurringLesson";
        const forWhom = learner.kidId ? `ל${learner.name}` : "לך";
        await notify.notifyStudent(student.Email, {
            pushTitle: recurring ? `נקבע ${forWhom} שיעור קבוע` : `נקבע ${forWhom} שיעור`,
            pushBody: name => recurring
                ? `היי ${name}, אופק קבע ${forWhom} שיעור קבוע ב${req.subject} בכל יום ${day} בשעה ${req.start}.`
                : `היי ${name}, אופק קבע ${forWhom} שיעור ב${req.subject} ל${notify.formatDateHe(req.date)} בשעה ${req.start}.`,
            emailSubject: recurring
                ? `נקבע ${forWhom} שיעור קבוע בימי ${day} בשעה ${req.start}`
                : `נקבע ${forWhom} שיעור: ${when} בשעה ${req.start}`,
            emailBody: name => notify.studentEmail(name, [
                recurring
                    ? `קבעתי ${forWhom} שיעור קבוע ב${req.subject} בכל יום ${day} בשעה ${req.start} (${req.duration} דקות), החל מ${when}.`
                    : `קבעתי ${forWhom} שיעור ב${req.subject} ל${when} בשעה ${req.start} (${req.duration} דקות).`,
                "",
                "אפשר לראות את השיעור באפליקציה. נתראה!"
            ])
        });
    }

    return result;
});

// ==========================================
// moveLesson - העברת שיעור לזמן אחר (ע"י התלמיד או ע"י המורה)
// ==========================================
// שיעור רגיל: התאריך והשעה מתעדכנים באותה רשומה (והאירוע ביומן Google זז איתה).
// שיעור קבוע: זז רק המופע של התאריך הזה - הוא מבוטל לתאריך הזה, ובמקומו נוצר שיעור רגיל בזמן החדש.
// תלמיד: עד cancelMinHours שעות לפני השיעור המקורי (כמו ביטול), והזמן החדש לפי כל חוקי הקביעה.
// מורה: בלי מגבלת שעות, רק בלי חפיפה ולא לזמן שכבר עבר.
// שיעור שכבר התחיל אי אפשר להעביר (יכולים להיות לו כבר תשלום וסיכום).
//
// קלט: { date, kind: "lesson" | "recurring", id, newDate, newStart, dryRun? }

/** מוחק את הקבצים שהתלמיד צירף לשיעור (כשהשיעור מבוטל). */
async function removeAttachments(key) {
    const ref = admin.database().ref(`LessonAttachments/${key}`);
    const record = (await ref.once("value")).val();
    if (!record) return;
    await ref.remove();
    await deleteStoragePaths(filesOf(record).map(f => f.Path).filter(Boolean));
}

/** פריטי היום בלי השיעור שמעבירים, כדי שלא "יתנגש" עם עצמו. */
function withoutItem(dayItems, item) {
    return dayItems.filter(i => !(i.kind === item.kind && i.id === item.id));
}

/** בודק שאפשר להעביר את item לזמן החדש. newDayItems = כל הפריטים ביום החדש. זורק HttpsError אם לא. */
/** אורך השיעור אחרי ההעברה: מה שנבחר מחדש, או האורך הקודם. */
const moveDuration = (item, req) => req.duration || item.durationMinutes;

function validateMove(item, req, now, newDayItems, byTeacher) {
    if (req.date === req.newDate && item.start === req.newStart && moveDuration(item, req) === item.durationMinutes) {
        throw new HttpsError("invalid-argument", "השיעור כבר נמצא בשעה הזו.");
    }
    const others = withoutItem(newDayItems, item);

    if (byTeacher) {
        if (minutesUntilLesson(req.date, item.start, now) <= 0) {
            throw new HttpsError("failed-precondition", "השיעור הזה כבר התחיל או הסתיים, ולכן אי אפשר להעביר אותו.");
        }
        if (minutesUntilLesson(req.newDate, req.newStart, now) <= 0) {
            throw new HttpsError("failed-precondition", "אי אפשר להעביר שיעור לזמן שכבר עבר.");
        }
        validateAdminCreate({ type: "lesson", date: req.newDate, start: req.newStart, duration: moveDuration(item, req) }, others);
    } else {
        if (item.pending) throw new HttpsError("failed-precondition", "השיעור עוד מחכה לאישור של אופק. אפשר לבטל אותו ולבקש שעה אחרת.");
        // העברה להיום = בקשה שאופק מאשר (moveLesson). אי אפשר לבקש פעמיים לאותו שיעור.
        if (req.newDate === now.date && newDayItems.some(i => i.moveFrom && i.moveFrom.Id === item.id && i.moveFrom.Date === req.date)) {
            throw new HttpsError("failed-precondition", "כבר ביקשת להעביר את השיעור הזה להיום. אפשר לבטל את הבקשה ולבחור שעה אחרת.");
        }
        validateCancel(req.date, item, now, "להעביר");
        validateBooking({ date: req.newDate, start: req.newStart, duration: moveDuration(item, req) }, now, others, item.email, item.kidId);
    }
}

/** השינויים במסד להעברה (עדכון רב-נתיבי). newLessonKey = מפתח לשיעור החדש כשמעבירים מופע של שיעור קבוע. */
// bookedAt = כשתלמיד מעביר: השיעור בזמן החדש מקבל רבע שעה משלו לטעויות (null = המורה העביר, בלי שינוי)
function planMove(item, req, newLessonKey, cancelKey, bookedAt = null) {
    if (item.kind === "lesson") {
        return {
            [`Lessons/${item.id}/DateString`]: req.newDate,
            [`Lessons/${item.id}/StartTimeString`]: req.newStart,
            [`Lessons/${item.id}/DurationMinutes`]: moveDuration(item, req),
            ...(bookedAt ? { [`Lessons/${item.id}/BookedAt`]: bookedAt } : {})
        };
    }
    return {
        [`CancelledRecurringLessons/${cancelKey}`]: { DateString: req.date, StartTime: item.start, StudentEmail: item.email },
        [`Lessons/${newLessonKey}`]: {
            DateString: req.newDate,
            StartTimeString: req.newStart,
            DurationMinutes: moveDuration(item, req),
            StudentEmail: item.email,
            StudentName: item.name || item.email,
            ...(item.kidId ? { KidId: item.kidId } : {}),
            Subject: item.subject || "",
            StudentNotes: item.notes || "",
            ...(item.online ? { IsOnline: true, ...(item.link ? { OnlineLink: item.link } : {}) } : {}),
            IsRecurring: false,
            ...(bookedAt ? { BookedAt: bookedAt } : {})
        }
    };
}

exports.moveLesson = regional.https.onCall(async (data, context) => {
    const { uid, email } = requireAuth(context);
    await loadRules();

    const req = {
        date: data && data.date,
        kind: data && data.kind,
        id: data && data.id,
        newDate: data && data.newDate,
        newStart: data && data.newStart,
        // אורך חדש (לא חובה): התלמיד בוחר שוב כמה זמן השיעור יהיה בזמן החדש
        duration: data && data.duration ? Number(data.duration) : null,
        dryRun: !!(data && data.dryRun)
    };
    if (req.duration !== null && !RULES.durations.includes(req.duration)) {
        throw new HttpsError("invalid-argument", "אורך שיעור לא תקין.");
    }
    if (!DATE_RE.test(req.date || "") || !DATE_RE.test(req.newDate || "") || !TIME_RE.test(req.newStart || "") ||
        (req.kind !== "lesson" && req.kind !== "recurring") || typeof req.id !== "string" || !req.id) {
        throw new HttpsError("invalid-argument", "בקשת העברה לא תקינה.");
    }

    const byTeacher = isAdminEmail(email);
    const db = admin.database();

    /** טוען את שני הימים, מוצא את השיעור ובודק. מחזיר את השיעור. */
    const check = async () => {
        const from = req.date < req.newDate ? req.date : req.newDate;
        const to = req.date < req.newDate ? req.newDate : req.date;
        const scheduleData = await loadScheduleData(from, to, { withHolds: !byTeacher });
        const item = buildDay(req.date, scheduleData)
            .find(i => i.kind === req.kind && i.id === req.id && (byTeacher || sameEmail(i.email, email)));
        if (!item) throw new HttpsError("not-found", "השיעור לא נמצא. ייתכן שהוא בוטל או כבר הועבר.");
        validateMove(item, req, israelNow(), buildDay(req.newDate, scheduleData), byTeacher);
        return item;
    };

    if (req.dryRun) {
        await check();
        return { ok: true };
    }

    // תלמיד מעביר להיום: נוצרת בקשה (שיעור Pending עם MoveFrom). השיעור המקורי נשאר עד שאופק מאשר.
    if (!byTeacher && req.newDate === israelNow().date) {
        const request = await withDayLock(req.newDate, async () => {
            const found = await check();
            const ref = await db.ref("Lessons").push({
                DateString: req.newDate,
                StartTimeString: req.newStart,
                DurationMinutes: moveDuration(found, req),
                StudentEmail: found.email,
                StudentName: found.name || found.email,
                ...(found.kidId ? { KidId: found.kidId } : {}),
                Subject: found.subject || "",
                StudentNotes: found.notes || "",
                ...(found.online ? { IsOnline: true, ...(found.link ? { OnlineLink: found.link } : {}) } : {}),
                IsRecurring: false,
                Pending: true,
                MoveFrom: { Date: req.date, Kind: found.kind, Id: found.id, Start: found.start },
                BookedAt: Date.now()
            });
            return { found, id: ref.key };
        });
        const who = request.found.name || request.found.email;
        await notify.notifyTeacher({
            title: "בקשה להעביר שיעור להיום",
            body: `${who} מבקש/ת להעביר את השיעור מ-${moveFromText({ Date: req.date, Start: request.found.start })} להיום ב-${req.newStart}. צריך לאשר ביומן.`,
            emailBody: `${who} ביקש/ה להעביר את השיעור ב${request.found.subject || "שיעור"} מ-${req.date} ב-${request.found.start} להיום (${req.newDate}) ב-${req.newStart} למשך ${moveDuration(request.found, req)} דקות.\n\nהבקשה מחכה לאישור שלך ביומן באפליקציה (לחיצה על השיעור). עד האישור השיעור נשאר בזמן הקודם. אם לא יאושר עד שעת השיעור החדשה - הבקשה תבוטל.`
        });
        return { ok: true, id: request.id, pending: true };
    }

    const { item, newId } = await withDayLock(req.newDate, async () => {
        const found = await check();
        const lessonKey = found.kind === "recurring" ? db.ref("Lessons").push().key : null;
        const cancelKey = found.kind === "recurring" ? db.ref("CancelledRecurringLessons").push().key : null;
        const update = planMove(found, req, lessonKey, cancelKey, byTeacher ? null : Date.now());
        // הקבצים שהתלמיד צירף עוברים עם השיעור (המפתח שלהם כולל את התאריך)
        const oldKey = lessonNoteKey(req.date, found.kind, found.id);
        const attached = (await db.ref(`LessonAttachments/${oldKey}`).once("value")).val();
        if (attached) {
            update[`LessonAttachments/${oldKey}`] = null;
            update[`LessonAttachments/${lessonNoteKey(req.newDate, "lesson", lessonKey || found.id)}`] = attached;
        }
        await db.ref().update(update);
        return { item: found, newId: lessonKey || found.id };
    });

    const oldWhen = `${notify.formatDateHe(req.date)} בשעה ${item.start}`;
    const newDur = moveDuration(item, req);
    const newWhen = `${notify.formatDateHe(req.newDate, true)} בשעה ${req.newStart}` +
        (newDur !== item.durationMinutes ? ` (${durationText(newDur)})` : "");
    const subject = item.subject || "שיעור";
    const kidName = item.kidId ? item.name : null;
    const recurringNote = item.kind === "recurring" ? [`${notify.whose(kidName, true)} ממשיך כרגיל בשבועות הבאים.`] : [];

    // רק שינוי משך (אותו יום ואותה שעה): הודעה מתאימה במקום "הועבר"
    if (req.date === req.newDate && req.newStart === item.start) {
        const when = `${notify.formatDateHe(req.date)} בשעה ${item.start}`;
        const change = `מ${durationText(item.durationMinutes)} ל${durationText(newDur)}`;
        if (byTeacher) {
            await notify.notifyStudent(item.email, {
                pushTitle: "משך השיעור השתנה",
                pushBody: name => `היי ${name}, אופק שינה את משך השיעור${kidName ? ` של ${kidName}` : ""} ב${when} ${change}.`,
                emailSubject: `משך השיעור השתנה: ${when}`,
                emailBody: name => notify.studentEmail(name, [`משך ${notify.whose(kidName)} ב${subject} ב${when} השתנה ${change}.`, ...recurringNote])
            });
        } else {
            const student = (await db.ref(`Students/${uid}`).once("value")).val();
            const studentName = displayName({ kidId: item.kidId, name: kidName || (student && student.FullName) }, student, email);
            await Promise.all([
                notify.queueEmail({
                    subject: `משך שיעור שונה: ${studentName}`,
                    body: `התלמיד/ה ${studentName} שינה/תה את משך השיעור${item.kind === "recurring" ? " הקבוע (רק לשבוע הזה)" : ""} ב${subject}
` +
                        `ב-${req.date} בשעה ${item.start}: ${change}`
                }),
                notify.notifyStudent(email, {
                    emailSubject: `משך השיעור השתנה: ${when}`,
                    emailBody: name => notify.studentEmail(name, [`שינית את משך השיעור${kidName ? ` של ${kidName}` : ""} ב${subject} ב${when} ${change}.`, ...recurringNote])
                })
            ]);
        }
        return { ok: true, id: newId };
    }

    if (byTeacher) {
        await notify.notifyStudent(item.email, {
            pushTitle: "השיעור הועבר",
            pushBody: name => `היי ${name}, אופק העביר את השיעור${kidName ? ` של ${kidName}` : ""} מ${oldWhen} ל${notify.formatDateHe(req.newDate)} בשעה ${req.newStart}.`,
            emailSubject: `השיעור הועבר ל${newWhen}`,
            emailBody: name => notify.studentEmail(name, [
                `${notify.whose(kidName)} ב${subject} הועבר מ${oldWhen} ל${newWhen}.`,
                ...recurringNote,
                "",
                "אם הזמן החדש לא מתאים, אפשר פשוט להשיב למייל הזה."
            ])
        });
    } else {
        const student = (await db.ref(`Students/${uid}`).once("value")).val();
        const studentName = displayName({ kidId: item.kidId, name: kidName || (student && student.FullName) }, student, email);
        await Promise.all([
            notify.queueEmail({
                subject: `שיעור הועבר: ${studentName}`,
                body: `התלמיד/ה ${studentName} העביר/ה את השיעור${item.kind === "recurring" ? " הקבוע (רק לשבוע הזה)" : ""} ב${subject}\n` +
                    `מ: ${req.date} בשעה ${item.start} (${durationText(item.durationMinutes)})\nל: ${req.newDate} בשעה ${req.newStart} (${durationText(newDur)})`
            }),
            notify.notifyStudent(email, {
                emailSubject: `השיעור הועבר ל${newWhen}`,
                emailBody: name => notify.studentEmail(name, [
                    `העברת את השיעור${kidName ? ` של ${kidName}` : ""} ב${subject} מ${oldWhen} ל${newWhen}.`,
                    ...recurringNote
                ])
            })
        ]);
    }

    return { ok: true, id: newId };
});

// ==========================================
// setLessonOnline - שיעור אונליין / פרונטלי
// ==========================================
// מורה: כל שיעור שעוד לא התחיל; בשיעור קבוע - כל הסדרה. אפשר קישור מיוחד לשיעור (נשמר בשיעור);
// בלי קישור מיוחד השיעור משתמש תמיד בקישור הקבוע מההגדרות, כך ששינוי שם חל על כל השיעורים.
// תלמיד: רק שיעור רגיל שלו שעוד לא התחיל, ורק עם הקישור הקבוע. הצד השני מקבל הודעה.
//
// קלט: { date, kind: "lesson" | "recurring", id, online: bool, link? }

/**
 * השינוי במסד (null = מחיקת השדה). נשמר רק קישור מיוחד לשיעור;
 * בלעדיו השיעור משתמש תמיד בקישור הקבוע מההגדרות (גם אם המורה משנה אותו אחר כך).
 */
function planOnline(item, online, customLink) {
    const base = item.kind === "lesson" ? `Lessons/${item.id}` : `RecurringLessons/${item.id}`;
    return {
        [`${base}/IsOnline`]: online ? true : null,
        [`${base}/OnlineLink`]: online && customLink ? customLink : null
    };
}

exports.setLessonOnline = regional.https.onCall(async (data, context) => {
    const { uid, email } = requireAuth(context);
    await loadRules();
    const date = data && data.date;
    const kind = data && data.kind;
    const id = data && data.id;
    const online = !!(data && data.online);
    if (!DATE_RE.test(date || "") || (kind !== "lesson" && kind !== "recurring") || typeof id !== "string" || !id || id.includes("/")) {
        throw new HttpsError("invalid-argument", "בקשה לא תקינה.");
    }

    const byTeacher = isAdminEmail(email);
    if (!byTeacher && kind !== "lesson") {
        throw new HttpsError("permission-denied", "שיעור קבוע אפשר להעביר לאונליין רק דרך אופק.");
    }
    let link = "";
    let custom = "";
    if (online) {
        custom = byTeacher && data ? normalizeLink(data.link) : "";
        if (custom && !isValidLink(custom)) throw new HttpsError("invalid-argument", "הקישור לא תקין.");
        link = custom || RULES.onlineLink;
        if (!link) throw new HttpsError("failed-precondition", byTeacher ? "אין קישור לשיעור. הגדר קישור קבוע בהגדרות או כתוב קישור." : "שיעורים אונליין לא זמינים כרגע.");
    }

    const item = buildDay(date, await loadScheduleData(date, date))
        .find(i => i.kind === kind && i.id === id && (byTeacher || sameEmail(i.email, email)));
    if (!item) throw new HttpsError("not-found", "השיעור לא נמצא.");
    if (minutesUntilLesson(date, item.start, israelNow()) <= 0 && kind === "lesson") {
        throw new HttpsError("failed-precondition", "השיעור כבר התחיל.");
    }

    await admin.database().ref().update(planOnline(item, online, custom));

    const when = `${notify.formatDateHe(date)} בשעה ${item.start}`;
    const kidName = item.kidId ? item.name : null;
    const what = kind === "recurring" ? notify.whose(kidName, true) : `${notify.whose(kidName)} ב${when}`;
    if (byTeacher) {
        await notify.notifyStudent(item.email, {
            pushTitle: online ? "השיעור יהיה אונליין" : "השיעור יהיה פרונטלי",
            pushBody: name => `היי ${name}, ${what} ${online ? "יתקיים אונליין. הקישור נמצא באפליקציה." : "יתקיים פרונטלית, כרגיל."}`,
            emailSubject: online ? `${what} יתקיים אונליין` : `${what} יתקיים פרונטלית`,
            emailBody: name => notify.studentEmail(name, online
                ? [`${what} יתקיים אונליין.`, "", `הקישור לשיעור: ${link}`]
                : [`${what} יתקיים פרונטלית, כרגיל.`])
        });
    } else {
        const student = (await admin.database().ref(`Students/${uid}`).once("value")).val();
        const name = displayName({ kidId: item.kidId, name: kidName || (student && student.FullName) }, student, email);
        await notify.queueEmail({
            subject: `${online ? "שיעור עבר לאונליין" : "שיעור חזר לפרונטלי"}: ${name}`,
            body: `${name} ${online ? "העביר/ה לאונליין" : "החזיר/ה לפרונטלי"} את השיעור ב-${date} בשעה ${item.start}.`
        });
    }

    return { ok: true, link };
});

// ==========================================
// updateLessonDetails - "שינוי פרטי השיעור": משך, מקצוע ופרונטלי/אונליין בבת אחת
// ==========================================
// אותו יום ואותה שעה. שינוי משך נבדק כמו העברה (עד cancelMinHours לפני, ושנכנס לפני השיעור הבא);
// מקצוע ומיקום - כל עוד השיעור לא התחיל. שיעור קבוע משתנה רק לשבוע הזה: המופע של התאריך מבוטל
// ובמקומו נוצר שיעור רגיל עם הפרטים החדשים (כמו בהעברה). המורה מקבל מייל על כל שינוי.
//
// קלט: { date, kind: "lesson" | "recurring", id, duration?, subject?, online? }
// פלט: { ok, id, changed } - id = מזהה השיעור אחרי השינוי (חדש אם זה היה שיעור קבוע)
exports.updateLessonDetails = regional.https.onCall(async (data, context) => {
    const { uid, email } = requireAuth(context);
    await loadRules();
    const date = data && data.date, kind = data && data.kind, id = data && data.id;
    const duration = data && data.duration ? Number(data.duration) : null;
    const subject = data && typeof data.subject === "string" ? data.subject : null;
    const online = data && typeof data.online === "boolean" ? data.online : null;
    if (!DATE_RE.test(date || "") || (kind !== "lesson" && kind !== "recurring") || typeof id !== "string" || !id || id.includes("/")) {
        throw new HttpsError("invalid-argument", "בקשה לא תקינה.");
    }
    if (duration !== null && !RULES.durations.includes(duration)) throw new HttpsError("invalid-argument", "אורך שיעור לא תקין.");
    if (subject !== null && !RULES.subjects.includes(subject)) throw new HttpsError("invalid-argument", "מקצוע לא תקין.");
    if (online === true && !RULES.onlineLink) throw new HttpsError("failed-precondition", "שיעורים אונליין לא זמינים כרגע.");

    const byTeacher = isAdminEmail(email);
    const db = admin.database();

    const { item, newId, changes } = await withDayLock(date, async () => {
        const dayItems = buildDay(date, await loadScheduleData(date, date));
        const found = dayItems.find(i => i.kind === kind && i.id === id && (byTeacher || sameEmail(i.email, email)));
        if (!found) throw new HttpsError("not-found", "השיעור לא נמצא. ייתכן שהוא בוטל או הועבר.");
        const ch = {
            duration: duration !== null && duration !== found.durationMinutes ? duration : null,
            subject: subject !== null && subject !== (found.subject || "") ? subject : null,
            online: online !== null && online !== !!found.online ? online : null
        };
        if (ch.duration === null && ch.subject === null && ch.online === null) return { item: found, newId: found.id, changes: null };
        const now = israelNow();
        if (minutesUntilLesson(date, found.start, now) <= 0) {
            throw new HttpsError("failed-precondition", "השיעור הזה כבר התחיל או הסתיים, ולכן אי אפשר לשנות אותו.");
        }
        if (ch.duration !== null) {
            validateMove(found, { date, newDate: date, newStart: found.start, duration: ch.duration }, now, dayItems, byTeacher);
        }

        let update, lessonKey = null;
        if (found.kind === "lesson") {
            const base = `Lessons/${found.id}`;
            update = {};
            if (ch.duration !== null) update[`${base}/DurationMinutes`] = ch.duration;
            if (ch.subject !== null) update[`${base}/Subject`] = ch.subject;
            if (ch.online !== null) Object.assign(update, planOnline(found, ch.online, ""));
        } else {
            lessonKey = db.ref("Lessons").push().key;
            const cancelKey = db.ref("CancelledRecurringLessons").push().key;
            update = planMove(found, { date, newDate: date, newStart: found.start, duration: ch.duration || found.durationMinutes }, lessonKey, cancelKey, null);
            const lessonPath = `Lessons/${lessonKey}`;
            if (ch.subject !== null) update[lessonPath].Subject = ch.subject;
            if (ch.online === true) update[lessonPath].IsOnline = true;
            if (ch.online === false) { delete update[lessonPath].IsOnline; delete update[lessonPath].OnlineLink; }
            // הקבצים שהתלמיד צירף עוברים לשיעור החדש
            const oldKey = lessonNoteKey(date, "recurring", found.id);
            const attached = (await db.ref(`LessonAttachments/${oldKey}`).once("value")).val();
            if (attached) {
                update[`LessonAttachments/${oldKey}`] = null;
                update[`LessonAttachments/${lessonNoteKey(date, "lesson", lessonKey)}`] = attached;
            }
        }
        await db.ref().update(update);
        return { item: found, newId: lessonKey || found.id, changes: ch };
    });
    if (!changes) return { ok: true, id: newId, changed: false };

    const when = `${notify.formatDateHe(date)} בשעה ${item.start}`;
    const kidName = item.kidId ? item.name : null;
    const parts = [];
    if (changes.duration !== null) parts.push(`משך: מ${durationText(item.durationMinutes)} ל${durationText(changes.duration)}`);
    if (changes.subject !== null) parts.push(`מקצוע: מ${item.subject || "שיעור"} ל${changes.subject}`);
    if (changes.online !== null) parts.push(`מיקום: ${changes.online ? "אונליין" : "פרונטלי"}`);
    const recurringNote = item.kind === "recurring" ? [`${notify.whose(kidName, true)} ממשיך כרגיל בשבועות הבאים.`] : [];

    if (byTeacher) {
        await notify.notifyStudent(item.email, {
            pushTitle: "פרטי השיעור השתנו",
            pushBody: name => `היי ${name}, אופק עדכן את השיעור${kidName ? ` של ${kidName}` : ""} ב${when}: ${parts.join(", ")}.`,
            emailSubject: `פרטי השיעור השתנו: ${when}`,
            emailBody: name => notify.studentEmail(name, [`אופק עדכן את ${notify.whose(kidName)} ב${when}:`, ...parts, ...recurringNote])
        });
    } else {
        const student = (await db.ref(`Students/${uid}`).once("value")).val();
        const studentName = displayName({ kidId: item.kidId, name: kidName || (student && student.FullName) }, student, email);
        await Promise.all([
            notify.queueEmail({
                subject: `שינוי פרטי שיעור: ${studentName}`,
                body: `התלמיד/ה ${studentName} שינה/תה את פרטי השיעור${item.kind === "recurring" ? " הקבוע (רק לשבוע הזה)" : ""} ב-${date} בשעה ${item.start}:\n` + parts.join("\n")
            }),
            notify.notifyStudent(email, {
                emailSubject: `פרטי השיעור השתנו: ${when}`,
                emailBody: name => notify.studentEmail(name, [`עדכנת את השיעור${kidName ? ` של ${kidName}` : ""} ב${when}:`, ...parts, ...recurringNote])
            })
        ]);
    }
    return { ok: true, id: newId, changed: true };
});

// ==========================================
// סיכום שיעור ושיעורי בית
// ==========================================
// נשמר ב-/LessonNotes/{date}_{kind}_{id} (אותו מפתח כמו בתשלומים).
// המורה כותב (saveLessonNote) לשיעור שכבר התחיל; התלמיד/ההורה קורא את שלו (myLessonNotes).
// בשמירה הראשונה התלמיד מקבל פוש + מייל (לפי ההעדפות שלו), וכשמצרפים קבצים חדשים - הודעה קצרה.

const MAX_LESSON_NOTE = 3000;
const MAX_NOTE_FILES = 5;

// קבצים מצורפים (דפי עבודה וכו') נשמרים ב-Firebase Storage תחת LessonFiles/{מפתח הסיכום}/.
// רק המורה מעלה (חוקי Storage); התלמיד מקבל קישור עם טוקן רק לקבצים של הסיכומים שלו.
const STORAGE_BUCKET = "ofeks-app.firebasestorage.app";
const bucket = () => admin.storage().bucket(STORAGE_BUCKET);

function lessonNoteKey(date, kind, id) {
    return `${date}_${kind}_${id}`;
}

function lessonFilesPrefix(key) {
    return `LessonFiles/${key}/`;
}

/**
 * בודק את רשימת הקבצים שהאפליקציה שלחה: עד MAX_NOTE_FILES, כל אחד בתיקייה של הסיכום הזה.
 * מחזיר [{ path, name }] (בלי כפילויות). זורק HttpsError אם משהו לא תקין.
 */
function validateNoteFiles(files, key) {
    if (files === undefined || files === null) return [];
    if (!Array.isArray(files) || files.length > MAX_NOTE_FILES) {
        throw new HttpsError("invalid-argument", `אפשר לצרף עד ${MAX_NOTE_FILES} קבצים.`);
    }
    const prefix = lessonFilesPrefix(key);
    const seen = new Set();
    const result = [];
    for (const f of files) {
        const path = f && typeof f.path === "string" ? f.path : "";
        const name = f && typeof f.name === "string" ? f.name.trim().slice(0, 150) : "";
        if (!path.startsWith(prefix) || path.length > 400 || path.slice(prefix.length).includes("/") || path.includes("..") || !name) {
            throw new HttpsError("invalid-argument", "קובץ לא תקין.");
        }
        if (seen.has(path)) continue;
        seen.add(path);
        result.push({ path, name });
    }
    return result;
}

/** קישור הורדה (עם הטוקן של הקובץ) - עובד בלי התחברות, אבל אי אפשר לנחש אותו. */
function downloadUrl(path, token) {
    return `https://firebasestorage.googleapis.com/v0/b/${STORAGE_BUCKET}/o/${encodeURIComponent(path)}?alt=media&token=${token}`;
}

/** הפרטים של הקבצים מ-Storage (גודל, סוג, קישור). קובץ שלא קיים - שגיאה. */
async function resolveNoteFiles(files) {
    return Promise.all(files.map(async ({ path, name }) => {
        const file = bucket().file(path);
        let [meta] = await file.getMetadata().catch(() => [null]);
        if (!meta) throw new HttpsError("not-found", `הקובץ "${name}" לא הועלה. נסה לצרף אותו שוב.`);
        let token = meta.metadata && meta.metadata.firebaseStorageDownloadTokens;
        token = token ? String(token).split(",")[0] : null;
        if (!token) {
            token = require("crypto").randomUUID();
            await file.setMetadata({ metadata: { firebaseStorageDownloadTokens: token } });
        }
        return { Name: name, Path: path, Url: downloadUrl(path, token), Size: Number(meta.size) || 0, ContentType: meta.contentType || "" };
    }));
}

/** מוחק מתיקיית הסיכום כל קובץ שלא ברשימה keep (קבצים שהוסרו, או שהועלו ולא נשמרו). */
async function deleteNoteFiles(key, keep = []) {
    try {
        const [files] = await bucket().getFiles({ prefix: lessonFilesPrefix(key) });
        const keepSet = new Set(keep);
        await Promise.all(files.filter(f => !keepSet.has(f.name)).map(f => f.delete().catch(() => {})));
    } catch (e) {
        console.error(`deleteNoteFiles(${key}) failed:`, e.message);
    }
}

const MAX_NOTE_WORKSHEETS = 3;

/**
 * דפי עבודה מהספרייה שהמורה צירף לשיעורי הבית: רשימת מזהים → [{ Id, Title, Level, Url, AnswersUrl }].
 * נשמר עותק של הפרטים, כדי שהסיכום יישאר תקין גם אם הדף ישתנה בספרייה.
 */
async function resolveNoteWorksheets(ids) {
    if (ids === undefined || ids === null) return [];
    if (!Array.isArray(ids) || ids.length > MAX_NOTE_WORKSHEETS || ids.some(id => typeof id !== "string" || !id || id.length > 100 || /[.#$\[\]\/]/.test(id))) {
        throw new HttpsError("invalid-argument", `אפשר לצרף עד ${MAX_NOTE_WORKSHEETS} דפי עבודה.`);
    }
    const unique = [...new Set(ids)];
    return Promise.all(unique.map(async id => {
        const w = (await admin.database().ref(`Worksheets/Items/${id}`).once("value")).val();
        if (!w || !w.Url) throw new HttpsError("not-found", "דף העבודה לא נמצא בספרייה.");
        return { Id: id, Title: w.Title || "", ...(w.Level ? { Level: w.Level } : {}), Url: w.Url, ...(w.AnswersUrl ? { AnswersUrl: w.AnswersUrl } : {}) };
    }));
}

/** הרשומה שנשמרת (או null = למחוק, כשאין סיכום, שיעורי בית, קבצים או דפי עבודה). */
function buildLessonNote(date, item, summary, homework, files = [], worksheets = []) {
    if (!summary && !homework && files.length === 0 && worksheets.length === 0) return null;
    return {
        DateString: date,
        StartTime: item.start,
        Subject: item.subject || "",
        StudentEmail: String(item.email || "").toLowerCase(),
        StudentName: item.name || "",
        ...(item.kidId ? { KidId: item.kidId } : {}),
        Summary: summary,
        Homework: homework,
        ...(files.length ? { Files: files } : {}),
        ...(worksheets.length ? { Worksheets: worksheets } : {})
    };
}

/** מה שהתלמיד מקבל: הסיכומים שלו, מהחדש לישן (בלי הנתיב הפנימי של הקבצים). */
function toStudentNotes(notes, email, limit = 50) {
    return Object.values(notes || {})
        .filter(n => n && sameEmail(n.StudentEmail, email))
        .sort((a, b) => (b.DateString + b.StartTime).localeCompare(a.DateString + a.StartTime))
        .slice(0, limit)
        .map(n => ({
            DateString: n.DateString,
            StartTime: n.StartTime,
            Subject: n.Subject || "",
            Summary: n.Summary || "",
            Homework: n.Homework || "",
            Files: (Array.isArray(n.Files) ? n.Files : Object.values(n.Files || {}))
                .map(f => ({ Name: f.Name, Url: f.Url, Size: f.Size || 0, ContentType: f.ContentType || "" })),
            ...(Array.isArray(n.Worksheets) && n.Worksheets.length ? { Worksheets: n.Worksheets } : {}),
            ...(n.KidId ? { KidId: n.KidId, StudentName: n.StudentName || "" } : {})
        }));
}

/** שורה במייל על הקבצים: "מצורפים 2 קבצים (דף עבודה.pdf, תרגול.pdf) - אפשר לפתוח אותם באפליקציה." */
function filesLine(files) {
    if (!files.length) return [];
    const names = files.map(f => f.Name).join(", ");
    return ["", files.length === 1 ? `מצורף קובץ: ${names} - אפשר לפתוח אותו באפליקציה.` : `מצורפים ${files.length} קבצים: ${names} - אפשר לפתוח אותם באפליקציה.`];
}

exports.saveLessonNote = regional.https.onCall(async (data, context) => {
    const { email } = requireAuth(context);
    if (!isAdminEmail(email)) {
        throw new HttpsError("permission-denied", "רק המורה יכול לכתוב סיכום שיעור.");
    }

    const date = data && data.date;
    const kind = data && data.kind;
    const id = data && data.id;
    const summary = typeof (data && data.summary) === "string" ? data.summary.trim() : "";
    const homework = typeof (data && data.homework) === "string" ? data.homework.trim() : "";
    if (!DATE_RE.test(date || "") || (kind !== "lesson" && kind !== "recurring") || typeof id !== "string" || !id || id.includes("/")) {
        throw new HttpsError("invalid-argument", "בקשה לא תקינה.");
    }
    if (summary.length > MAX_LESSON_NOTE || homework.length > MAX_LESSON_NOTE) {
        throw new HttpsError("invalid-argument", "הטקסט ארוך מדי.");
    }
    const key = lessonNoteKey(date, kind, id);
    const requestedFiles = validateNoteFiles(data && data.files, key);

    await loadRules();
    const item = buildDay(date, await loadScheduleData(date, date)).find(i => i.kind === kind && i.id === id);
    if (!item || !item.email) throw new HttpsError("not-found", "השיעור לא נמצא.");
    if (minutesUntilLesson(date, item.start, israelNow()) > 0) {
        throw new HttpsError("failed-precondition", "אפשר לכתוב סיכום רק לשיעור שכבר התחיל.");
    }

    const ref = admin.database().ref(`LessonNotes/${key}`);
    const existing = (await ref.once("value")).val();
    const files = await resolveNoteFiles(requestedFiles);
    const worksheets = await resolveNoteWorksheets(data && data.worksheets);
    const note = buildLessonNote(date, item, summary, homework, files, worksheets);

    // קבצים שהוסרו (או שהועלו ולא נשמרו) נמחקים מ-Storage
    await deleteNoteFiles(key, files.map(f => f.Path));

    if (!note) {
        await ref.remove();
        return { ok: true, deleted: true };
    }
    await ref.set({ ...note, UpdatedAt: admin.database.ServerValue.TIMESTAMP });

    const oldPaths = new Set(Object.values((existing && existing.Files) || {}).map(f => f.Path));
    const addedFiles = files.filter(f => !oldPaths.has(f.Path));
    const kidName = item.kidId ? item.name : null;
    const forWhom = kidName ? ` של ${kidName}` : "";
    const when = notify.formatDateHe(date);

    if (!existing) {
        await notify.notifyStudent(item.email, {
            pushTitle: homework ? "סיכום ושיעורי בית" : "סיכום השיעור",
            pushBody: name => `היי ${name}, אופק כתב סיכום לשיעור${forWhom} מ${when}. אפשר לראות אותו באפליקציה.`,
            emailSubject: `סיכום השיעור${forWhom} מ${when}`,
            emailBody: name => notify.studentEmail(name, [
                `סיכום השיעור${forWhom} ב${item.subject || ""} מ${notify.formatDateHe(date, true)}:`,
                "",
                summary || "-",
                ...(homework ? ["", "שיעורי בית:", homework] : []),
                ...(worksheets.length ? ["", `דף עבודה: ${worksheets.map(w => w.Title).join(", ")} - אפשר לפתוח אותו באפליקציה.`] : []),
                ...filesLine(files),
                "",
                "הסיכום נמצא גם באפליקציה, בלוח השיעורים, בלחיצה על השיעור."
            ])
        });
    } else if (addedFiles.length) {
        // קבצים חדשים לסיכום קיים - הודעה קצרה (עריכת טקסט בלבד לא שולחת הודעה)
        await notify.notifyStudent(item.email, {
            pushTitle: "קובץ חדש בסיכום",
            pushBody: name => `היי ${name}, אופק צירף ${addedFiles.length === 1 ? "קובץ" : `${addedFiles.length} קבצים`} לסיכום השיעור${forWhom} מ${when}.`,
            emailSubject: `קבצים חדשים בסיכום השיעור${forWhom} מ${when}`,
            emailBody: name => notify.studentEmail(name, [
                `צירפתי לסיכום השיעור${forWhom} מ${notify.formatDateHe(date, true)}:`,
                ...addedFiles.map(f => `• ${f.Name}`),
                "",
                "אפשר לפתוח את הקבצים באפליקציה, בלוח השיעורים, בלחיצה על השיעור."
            ])
        });
    }

    return { ok: true };
});

exports.myLessonNotes = regional.https.onCall(async (data, context) => {
    const { email } = requireAuth(context);
    const snap = await admin.database().ref("LessonNotes").orderByChild("StudentEmail").equalTo(email).once("value");
    return { notes: toStudentNotes(snap.val(), email) };
});

// ==========================================
// קבצים שהתלמיד מצרף לשיעור (דף עבודה שירצה לעבור עליו, שאלה וכו')
// ==========================================
// הקבצים עצמם ב-Storage תחת StudentFiles/{uid}/ (התלמיד מעלה רק לתיקייה שלו).
// הרשימה לכל שיעור ב-/LessonAttachments/{date}_{kind}_{id} (אותו מפתח כמו בסיכומים ובתשלומים),
// כך שגם למופע של שיעור קבוע יש קבצים משלו. המורה רואה אותם ביומן; כשמוסיפים קבצים הוא מקבל מייל.

const MAX_LESSON_ATTACHMENTS = 5;

function studentFilesPrefix(uid) {
    return `StudentFiles/${uid}/`;
}

/** בודק את רשימת הקבצים של התלמיד: עד 5, כולם בתיקייה שלו. מחזיר [{ path, name }]. */
function validateStudentFiles(files, uid) {
    if (!Array.isArray(files) || files.length > MAX_LESSON_ATTACHMENTS) {
        throw new HttpsError("invalid-argument", `אפשר לצרף עד ${MAX_LESSON_ATTACHMENTS} קבצים לשיעור.`);
    }
    const prefix = studentFilesPrefix(uid);
    const seen = new Set();
    const result = [];
    for (const f of files) {
        const path = f && typeof f.path === "string" ? f.path : "";
        const name = f && typeof f.name === "string" ? f.name.trim().slice(0, 150) : "";
        if (!path.startsWith(prefix) || path.length > 400 || path.slice(prefix.length).includes("/") || path.includes("..") || !name) {
            throw new HttpsError("invalid-argument", "קובץ לא תקין.");
        }
        if (seen.has(path)) continue;
        seen.add(path);
        result.push({ path, name });
    }
    return result;
}

/** רשימת הקבצים של רשומה (ב-RTDB מערך יכול לחזור כאובייקט). */
function filesOf(record) {
    const files = record && record.Files;
    return Array.isArray(files) ? files.filter(Boolean) : Object.values(files || {});
}

async function deleteStoragePaths(paths) {
    await Promise.all(paths.map(p => bucket().file(p).delete().catch(() => {})));
}

/** מפה ממפתח שיעור לרשימת הקבצים, לטווח תאריכים (המפתחות מתחילים בתאריך). */
async function loadAttachments(fromStr, toStr) {
    const snap = await admin.database().ref("LessonAttachments")
        .orderByKey().startAt(fromStr).endAt(`${toStr}`).once("value");
    return snap.val() || {};
}

/** הקבצים כפי שהם נשלחים לאפליקציה (Path רק למי שמותר לו לערוך: התלמיד עצמו). */
function attachmentsForEntry(record, withPath) {
    return filesOf(record).map(f => ({
        Name: f.Name, Url: f.Url, Size: f.Size || 0, ContentType: f.ContentType || "",
        ...(withPath ? { Path: f.Path } : {})
    }));
}

exports.setLessonAttachments = regional.https.onCall(async (data, context) => {
    const { uid, email } = requireAuth(context);
    const date = data && data.date;
    const kind = data && data.kind;
    const id = data && data.id;
    if (!DATE_RE.test(date || "") || (kind !== "lesson" && kind !== "recurring") || typeof id !== "string" || !id || id.includes("/")) {
        throw new HttpsError("invalid-argument", "בקשה לא תקינה.");
    }
    const requested = validateStudentFiles(data && data.files, uid);

    await loadRules();
    const item = buildDay(date, await loadScheduleData(date, date))
        .find(i => i.kind === kind && i.id === id && sameEmail(i.email, email));
    if (!item) throw new HttpsError("not-found", "השיעור לא נמצא. ייתכן שהוא בוטל או הועבר.");
    if (minutesUntilLesson(date, item.start, israelNow()) + item.durationMinutes <= 0) {
        throw new HttpsError("failed-precondition", "השיעור כבר הסתיים.");
    }

    const key = lessonNoteKey(date, kind, id);
    const ref = admin.database().ref(`LessonAttachments/${key}`);
    const existing = (await ref.once("value")).val();
    const oldFiles = filesOf(existing);
    const files = await resolveNoteFiles(requested);

    const keep = new Set(files.map(f => f.Path));
    await deleteStoragePaths(oldFiles.map(f => f.Path).filter(p => p && !keep.has(p)));

    if (files.length === 0) {
        await ref.remove();
        return { ok: true, files: [] };
    }
    await ref.set({ StudentEmail: email, StudentUid: uid, Files: files });

    const oldPaths = new Set(oldFiles.map(f => f.Path));
    const added = files.filter(f => !oldPaths.has(f.Path));
    if (added.length) {
        const student = (await admin.database().ref(`Students/${uid}`).once("value")).val();
        const name = displayName({ kidId: item.kidId, name: item.kidId ? item.name : (student && student.FullName) }, student, email);
        await notify.queueEmail({
            subject: `קבצים לשיעור: ${name}`,
            body: `${name} צירף/ה ${added.length === 1 ? "קובץ" : `${added.length} קבצים`} לשיעור ב-${date} בשעה ${item.start}:\n\n` +
                added.map(f => `• ${f.Name}\n${f.Url}`).join("\n\n") +
                "\n\nהקבצים מופיעים גם באפליקציה, בפרטי השיעור."
        });
    }

    return { ok: true, files: attachmentsForEntry({ Files: files }, true) };
});

// ==========================================
// ניקוי אוטומטי - סיכומים וקבצים ישנים
// ==========================================
// פעם ביום: סיכומי שיעור (והקבצים שלהם) ששמורים יותר מ-noteRetentionMonths, וקבצים שתלמידים צירפו
// לשיעורים ששמורים יותר מ-attachmentRetentionMonths, נמחקים. התשלומים לא נמחקים (רישום הכנסות).

/** התאריך שלפניו נמחק: היום פחות months חודשים (31/05 פחות 3 חודשים = 28/02). */
function retentionCutoff(today, months) {
    const [y, m, d] = today.split("-").map(Number);
    const target = new Date(Date.UTC(y, m - 1 - months, 1));
    const lastDay = new Date(Date.UTC(target.getUTCFullYear(), target.getUTCMonth() + 1, 0)).getUTCDate();
    target.setUTCDate(Math.min(d, lastDay));
    return target.toISOString().slice(0, 10);
}

/** המפתחות (שמתחילים בתאריך השיעור) של רשומות מלפני cutoff. */
async function keysBefore(path, cutoff, limit = 500) {
    const snap = await admin.database().ref(path).orderByKey().endAt(cutoff).limitToFirst(limit).once("value");
    return Object.entries(snap.val() || {}).filter(([key]) => key.slice(0, 10) < cutoff);
}

/**
 * מה למחוק בניקוי השיעורים הישנים (מלפני cutoff). שיעור שעדיין נספר כחוב (לא שולם) נשאר עד שישולם,
 * כדי שהחובות בדף התשלומים לא ייעלמו.
 * data = { lessons: שיעורים רגילים מלפני cutoff, recurring: כל השיעורים הקבועים, recurringBlocks: כל החסימות הקבועות,
 *          cancelled: ביטולים של שיעורים קבועים מלפני cutoff }
 * payments = /Payments (לפחות מה שלפני cutoff); settings = /Settings/Payments.
 */
function planLessonCleanup(cutoff, data, payments, settings) {
    settings = settings || {};
    const hasPrices = [settings.price60, settings.price90, settings.price120].some(p => Number(p) > 0) ||
        Object.values(settings.StudentPrices || {}).some(p => Number(p) > 0);
    // חוב = יש מחירים, השיעור אחרי תחילת המעקב, לא סומן כשולם, ולא קיבל מחיר 0
    const isDebt = (date, key) => {
        if (!hasPrices || (settings.startDate && date < settings.startDate)) return false;
        const p = payments[key] || {};
        if (p.Paid === true) return false;
        if (p.Price !== undefined && p.Price !== null && Number(p.Price) === 0) return false;
        return true;
    };

    // archive = מפתחות התשלום של השיעורים שנמחקים (שהתקיימו), בשביל ארכיון ההכנסות
    const plan = { lessons: [], payments: [], archive: [], recurringFrom: {}, recurringDelete: [], recurringBlocksDelete: [], cancelled: [] };

    for (const [id, l] of Object.entries(data.lessons || {})) {
        if (!l || !l.DateString || l.DateString >= cutoff) continue;
        if (l.StudentEmail === "Blocked") { plan.lessons.push(id); continue; }
        const key = `${l.DateString}_lesson_${id}`;
        if (isDebt(l.DateString, key)) continue;
        plan.lessons.push(id);
        plan.archive.push(key);
        if (payments[key]) plan.payments.push(key);
    }

    const cancelled = Object.values(data.cancelled || {});
    const isCancelled = (r, date) => cancelled.some(c =>
        c && c.DateString === date && c.StartTime === r.StartTime && sameEmail(c.StudentEmail, r.StudentEmail));

    // שיעור קבוע: מזיזים את תחילת התוקף שלו קדימה, עד המופע הראשון שלא שולם (או עד cutoff).
    // אם הוא כבר הסתיים לפני כן - מוחקים אותו.
    const newFrom = {};
    for (const [id, r] of Object.entries(data.recurring || {})) {
        const from = r && r.ValidFromDateString;
        if (!from || from >= cutoff || typeof r.DayOfWeek !== "number") continue;
        let firstUnpaid = null;
        const paidKeys = [];
        const doneKeys = [];
        let d = addDays(from, (r.DayOfWeek - dayOfWeek(from) + 7) % 7);
        for (; d < cutoff && (!r.ValidUntilDateString || d <= r.ValidUntilDateString); d = addDays(d, 7)) {
            const key = `${d}_recurring_${id}`;
            if (isCancelled(r, d)) { if (payments[key]) paidKeys.push(key); continue; }
            if (isDebt(d, key)) { firstUnpaid = d; break; }
            doneKeys.push(key);
            if (payments[key]) paidKeys.push(key);
        }
        const target = firstUnpaid || cutoff;
        if (target <= from) continue;
        plan.payments.push(...paidKeys);
        plan.archive.push(...doneKeys);
        if (r.ValidUntilDateString && target > r.ValidUntilDateString) plan.recurringDelete.push(id);
        else plan.recurringFrom[id] = target;
        newFrom[id] = target;
    }

    // ביטול ישן נמחק רק אם אין יותר שיעור קבוע שהוא חל עליו (אחרת השיעור "יחזור" לאותו יום)
    const stillCovers = (c) => Object.entries(data.recurring || {}).some(([id, r]) => {
        if (!r || plan.recurringDelete.includes(id)) return false;
        if (r.StartTime !== c.StartTime || !sameEmail(r.StudentEmail, c.StudentEmail)) return false;
        return isActiveOn({ ...r, ValidFromDateString: newFrom[id] || r.ValidFromDateString }, c.DateString);
    });
    for (const [id, c] of Object.entries(data.cancelled || {})) {
        if (c && c.DateString && c.DateString < cutoff && !stillCovers(c)) plan.cancelled.push(id);
    }

    for (const [id, b] of Object.entries(data.recurringBlocks || {})) {
        if (b && b.ValidUntilDateString && b.ValidUntilDateString < cutoff) plan.recurringBlocksDelete.push(id);
    }
    return plan;
}

/**
 * מוחק שיעורים מלפני יותר מ-RULES.lessonRetentionMonths (ראו planLessonCleanup).
 * לא נוגע ביומן גוגל: הרשומה מסומנת RetentionCleanup לפני המחיקה, והטריגרים של היומן מדלגים עליה.
 */
async function cleanupOldLessons(today) {
    const db = admin.database();
    const cutoff = retentionCutoff(today, RULES.lessonRetentionMonths);
    const before = addDays(cutoff, -1);
    const [lessonsSnap, recurringSnap, blocksSnap, cancelledSnap, paymentsSnap, settingsSnap] = await Promise.all([
        db.ref("Lessons").orderByChild("DateString").endAt(before).limitToFirst(500).once("value"),
        db.ref("RecurringLessons").once("value"),
        db.ref("RecurringBlocks").once("value"),
        db.ref("CancelledRecurringLessons").orderByChild("DateString").endAt(before).limitToFirst(500).once("value"),
        db.ref("Payments").orderByKey().endAt(cutoff).once("value"),
        db.ref("Settings/Payments").once("value")
    ]);
    const plan = planLessonCleanup(cutoff, {
        lessons: lessonsSnap.val() || {},
        recurring: recurringSnap.val() || {},
        recurringBlocks: blocksSnap.val() || {},
        cancelled: cancelledSnap.val() || {}
    }, paymentsSnap.val() || {}, settingsSnap.val() || {});

    // ארכיון ההכנסות: סיכום חודשי של מה שנמחק (כמה התקבל, כמה שיעורים, לפי תלמיד)
    const payments = require("./payments");
    let archiveUpdate = {};
    if (plan.archive.length) {
        const keys = new Set(plan.archive);
        const first = plan.archive.map(k => k.slice(0, 10)).sort()[0];
        const rows = payments.buildPaymentRows(first, before, {
            lessons: lessonsSnap.val() || {},
            recurring: recurringSnap.val() || {},
            blocks: blocksSnap.val() || {},
            cancelled: cancelledSnap.val() || {}
        }, paymentsSnap.val() || {}, settingsSnap.val() || {}, await payments.loadStudentsWithUid());
        archiveUpdate = payments.earningsUpdatePaths(payments.buildEarningsArchive(rows.filter(r => keys.has(r.Key))));
    }

    // קודם מסמנים (כדי שהטריגרים של יומן גוגל ידלגו), ואז הכל בעדכון אחד: המחיקה והארכיון יחד או כלום
    const marks = {};
    for (const id of plan.lessons) marks[`Lessons/${id}/RetentionCleanup`] = true;
    for (const id of plan.recurringDelete) marks[`RecurringLessons/${id}/RetentionCleanup`] = true;
    if (Object.keys(marks).length) await db.ref().update(marks);

    const update = { ...archiveUpdate };
    for (const id of plan.lessons) update[`Lessons/${id}`] = null;
    for (const id of plan.recurringDelete) update[`RecurringLessons/${id}`] = null;
    for (const [id, from] of Object.entries(plan.recurringFrom)) update[`RecurringLessons/${id}/ValidFromDateString`] = from;
    for (const id of plan.recurringBlocksDelete) update[`RecurringBlocks/${id}`] = null;
    for (const id of plan.cancelled) update[`CancelledRecurringLessons/${id}`] = null;
    for (const key of plan.payments) update[`Payments/${key}`] = null;
    if (Object.keys(update).length) await db.ref().update(update);

    console.log(`lesson cleanup before ${cutoff}: ${plan.lessons.length} lessons, ${plan.recurringDelete.length} recurring deleted, ` +
        `${Object.keys(plan.recurringFrom).length} recurring trimmed, ${plan.cancelled.length} cancellations, ${plan.payments.length} payment records, ${plan.archive.length} archived`);
}

exports.cleanupOldLessonFiles = regional.pubsub.schedule("every day 03:30").timeZone(TIME_ZONE).onRun(async () => {
    await loadRules(true);
    const today = israelNow().date;
    const db = admin.database();

    const notesCutoff = retentionCutoff(today, RULES.noteRetentionMonths);
    const oldNotes = await keysBefore("LessonNotes", notesCutoff);
    for (const [key] of oldNotes) {
        await deleteNoteFiles(key);
        await db.ref(`LessonNotes/${key}`).remove();
    }

    const attachCutoff = retentionCutoff(today, RULES.attachmentRetentionMonths);
    const oldAttachments = await keysBefore("LessonAttachments", attachCutoff);
    for (const [key, record] of oldAttachments) {
        await deleteStoragePaths(filesOf(record).map(f => f.Path).filter(Boolean));
        await db.ref(`LessonAttachments/${key}`).remove();
    }

    // רשימות המתנה לימים שעברו
    const oldWaitlist = await db.ref("Waitlist").orderByKey().endAt(addDays(today, -1)).once("value");
    const waitlistCleanup = {};
    Object.keys(oldWaitlist.val() || {}).forEach(date => { waitlistCleanup[date] = null; });
    if (Object.keys(waitlistCleanup).length) await db.ref("Waitlist").update(waitlistCleanup);

    // חופשות שנגמרו
    const endedVacations = {};
    for (const v of RULES.vacations || []) if (v.To < today) endedVacations[v.id] = null;
    if (Object.keys(endedVacations).length) await db.ref("Vacations").update(endedVacations);

    // הודעות והתראות ישנות מחודש
    try { await require("./messages").cleanupMessages(); } catch (e) { console.error("cleanupMessages", e); }

    // שיעורים ישנים (חוץ ממה שעוד לא שולם)
    try { await cleanupOldLessons(today); } catch (e) { console.error("cleanupOldLessons", e); }

    console.log(`cleanup: ${oldNotes.length} notes before ${notesCutoff}, ${oldAttachments.length} attachments before ${attachCutoff}`);
    return null;
});

// ==========================================
// תזכורות - אילו שיעורים צריכים תזכורת עכשיו
// ==========================================

/** כל כמה זמן לפני השיעור התזכורת יוצאת (הפונקציה רצה כל 15 דקות, אז בפועל 55-70 דקות לפני). */
const REMINDER_WINDOW_MINUTES = 70;

/** מפתח ייחודי לתזכורת של שיעור מסוים ביום מסוים (כדי לא לשלוח פעמיים). */
function reminderKey(item) {
    return `${item.kind}_${item.id}`;
}

/**
 * השיעורים (רגילים וקבועים, בלי חסימות) שמתחילים בחלון הקרוב ועוד לא נשלחה עליהם תזכורת.
 * now = { date, minutes } בשעון ישראל; alreadySent = { [reminderKey]: true } להיום.
 */
function lessonsNeedingReminder(now, dayItems, alreadySent) {
    return dayItems.filter(item => {
        if (item.kind !== "lesson" && item.kind !== "recurring") return false;
        if (!item.email || item.pending) return false;
        const minutesUntil = toMinutes(item.start) - now.minutes;
        if (minutesUntil <= 0 || minutesUntil > REMINDER_WINDOW_MINUTES) return false;
        return !alreadySent[reminderKey(item)];
    });
}

/** מפתח לתזכורת "מחר יש שיעור" (נשמר תחת התאריך של היום שבו נשלחה). */
function dayBeforeKey(item) {
    return `dayBefore_${reminderKey(item)}`;
}

/**
 * השיעורים של מחר שצריכים תזכורת "מחר יש שיעור" עכשיו.
 * נשלחת רק בערב (RULES.dayBeforeFrom עד dayBeforeUntil), פעם אחת לכל שיעור.
 * alreadySent = הרישומים של היום (SentReminders/{today}).
 */
function lessonsNeedingDayBeforeReminder(now, tomorrowItems, alreadySent) {
    if (now.minutes < RULES.dayBeforeFrom || now.minutes >= RULES.dayBeforeUntil) return [];
    return tomorrowItems.filter(item =>
        (item.kind === "lesson" || item.kind === "recurring") && item.email && !alreadySent[dayBeforeKey(item)]);
}

exports.israelNow = israelNow;
exports.waitPassed = waitPassed;
exports.withDayLock = withDayLock;
exports.expirePendingLessons = expirePendingLessons;
exports.fromMinutes = fromMinutes;
exports.israelClock = israelClock;
exports.loadRules = loadRules;
exports.requireAuth = requireAuth;
exports.isAdminEmail = isAdminEmail;
exports.daysBetween = daysBetween;
exports.toMinutes = toMinutes;
exports.DATE_RE = DATE_RE;
exports.loadScheduleData = loadScheduleData;
exports.buildDay = buildDay;
exports.lessonsNeedingReminder = lessonsNeedingReminder;
exports.lessonsNeedingDayBeforeReminder = lessonsNeedingDayBeforeReminder;
exports.reminderKey = reminderKey;
exports.dayBeforeKey = dayBeforeKey;
exports.sameEmail = sameEmail;
exports.findConflict = findConflict;
exports.vacationOn = vacationOn;
exports.toVacationList = toVacationList;
exports.removeAttachments = removeAttachments;
exports.deleteNoteFiles = deleteNoteFiles;
exports.lessonNoteKey = lessonNoteKey;
exports.minutesUntilLesson = minutesUntilLesson;
exports.addDays = addDays;
exports.invalidateRules = () => { rulesLoadedAt = 0; };
exports.durationText = durationText;
exports.addDays = addDays;
exports.dayOfWeek = dayOfWeek;

// לבדיקות
exports._internal = {
    buildDay, validateBooking, validateAdminCreate, validateCancel, minutesUntilLesson, toAdminEntry, toStudentEntry, resolveLearner,
    lessonsNeedingReminder, lessonsNeedingDayBeforeReminder, reminderKey, dayBeforeKey,
    toMinutes, fromMinutes, addDays, dayOfWeek, daysBetween, RULES, mergeRules, DEFAULT_RULES,
    validateMove, planMove, buildLessonNote, toStudentNotes, lessonNoteKey, validateNoteFiles, lessonFilesPrefix, validateStudentFiles, attachmentsForEntry, filesOf, retentionCutoff, planLessonCleanup, planOnline, isValidLink, normalizeLink, publicRules
};
exports.studentFilesPrefix = studentFilesPrefix;
exports.deleteStoragePaths = deleteStoragePaths;
exports.bucket = bucket;
exports.deleteNoteFiles = deleteNoteFiles;

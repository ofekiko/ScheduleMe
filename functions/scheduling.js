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
    durations: [60, 120],
    subjects: ["מתמטיקה", "מדעי המחשב"],
    maxNotesLength: 2000,
    maxRangeDays: 21,           // טווח מקסימלי לבקשת יומן אחת
    cancelMinHours: 4,          // תלמיד יכול לבטל שיעור רק עד 4 שעות לפניו (האפליקציה מקבלת את המספר מכאן)
    dayBeforeFrom: 19 * 60,     // תזכורת "מחר יש שיעור" נשלחת בערב שלפני, בין 19:00
    dayBeforeUntil: 22 * 60     // ל-22:00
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
    minMinutesAhead: [0, 24 * 60]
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
    const saved = (await admin.database().ref("Settings/Rules").once("value")).val();
    Object.assign(RULES, mergeRules(saved));
    rulesLoadedAt = Date.now();
    return RULES;
}

/** החוקים שהאפליקציה צריכה כדי לצייר את היומן (מגיעים עם getSchedule). */
function publicRules() {
    const { breakMinutes, cancelMinHours, dayStart, lastStart, fridayEnd, maxDaysAhead, minMinutesAhead, slotMinutes } = RULES;
    return { breakMinutes, cancelMinHours, dayStart, lastStart, fridayEnd, maxDaysAhead, minMinutesAhead, slotMinutes };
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
function israelNow() {
    const parts = new Intl.DateTimeFormat("en-CA", {
        timeZone: TIME_ZONE, year: "numeric", month: "2-digit", day: "2-digit",
        hour: "2-digit", minute: "2-digit", hour12: false
    }).formatToParts(new Date());
    const p = {};
    parts.forEach(part => { p[part.type] = part.value; });
    return { date: `${p.year}-${p.month}-${p.day}`, minutes: (Number(p.hour) % 24) * 60 + Number(p.minute) };
}

const sameEmail = (a, b) => !!a && !!b && String(a).toLowerCase() === String(b).toLowerCase();

function isActiveOn(item, dateStr) {
    if (item.ValidFromDateString && dateStr < item.ValidFromDateString) return false;
    if (item.ValidUntilDateString && dateStr > item.ValidUntilDateString) return false;
    return true;
}

// ---------------- קריאת נתונים ----------------

/** קורא את כל מה שצריך כדי לחשב את היומן בטווח תאריכים. */
async function loadScheduleData(fromStr, toStr) {
    const db = admin.database();
    const [lessonsSnap, recurringSnap, blocksSnap, cancelledSnap] = await Promise.all([
        db.ref("Lessons").orderByChild("DateString").startAt(fromStr).endAt(toStr).once("value"),
        db.ref("RecurringLessons").once("value"),
        db.ref("RecurringBlocks").once("value"),
        db.ref("CancelledRecurringLessons").orderByChild("DateString").startAt(fromStr).endAt(toStr).once("value")
    ]);
    return {
        lessons: lessonsSnap.val() || {},
        recurring: recurringSnap.val() || {},
        blocks: blocksSnap.val() || {},
        cancelled: cancelledSnap.val() || {}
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
            subject: l.Subject, notes: l.StudentNotes || ""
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
            subject: r.Subject, notes: r.StudentNotes || ""
        });
    }

    return items.sort((a, b) => toMinutes(a.start) - toMinutes(b.start));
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
    if (mine) {
        entry.Subject = item.subject || "";
        entry.StudentNotes = item.notes || "";
        if (item.kidId) {
            // חשבון משפחתי: לאיזה ילד השיעור
            entry.KidId = item.kidId;
            entry.StudentName = item.name || "";
        }
        if (item.kind === "recurring") entry.RecurringId = item.id;
        else entry.Id = item.id;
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
// קלט: { from: "YYYY-MM-DD", to: "YYYY-MM-DD", includeHistory?: bool }
// פלט: { today, nowMinutes, days: { "YYYY-MM-DD": [entries] }, history?: [entries] }
exports.getSchedule = regional.https.onCall(async (data, context) => {
    const { email } = requireAuth(context);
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
    const [scheduleData, students] = await Promise.all([
        loadScheduleData(from, to),
        isAdmin ? loadStudentsByEmail() : Promise.resolve(null)
    ]);

    const days = {};
    for (let i = 0; i <= span; i++) {
        const dateStr = addDays(from, i);
        days[dateStr] = buildDay(dateStr, scheduleData).map(item => isAdmin
            ? toAdminEntry(dateStr, item, students)
            : toStudentEntry(dateStr, item, email));
    }

    const result = { today: now.date, nowMinutes: now.minutes, cancelMinHours: RULES.cancelMinHours, rules: publicRules(), days };

    if (data.includeHistory) {
        // 10 השיעורים הרגילים האחרונים של התלמיד שכבר עברו
        const pastSnap = await admin.database().ref("Lessons")
            .orderByChild("DateString").endAt(addDays(now.date, -1)).limitToLast(1000).once("value");
        const past = Object.entries(pastSnap.val() || {})
            .filter(([, l]) => sameEmail(l.StudentEmail, email))
            .map(([id, l]) => ({
                DateString: l.DateString, StartTimeString: l.StartTimeString,
                DurationMinutes: Number(l.DurationMinutes) || 0, IsMine: true, IsRecurring: false,
                Subject: l.Subject || "", StudentNotes: l.StudentNotes || "", Id: id,
                ...(l.KidId ? { KidId: l.KidId, StudentName: l.StudentName || "" } : {})
            }))
            .sort((a, b) => (b.DateString + b.StartTimeString).localeCompare(a.DateString + a.StartTimeString))
            .slice(0, 10);
        result.history = past;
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
    if (startMin % RULES.slotMinutes !== 0 || startMin < RULES.dayStart || startMin > RULES.lastStart) {
        throw new HttpsError("failed-precondition", "השעה שנבחרה מחוץ לשעות הפעילות.");
    }
    if (dow === 5 && endWithBreak > RULES.fridayEnd) {
        throw new HttpsError("failed-precondition", "בשישי לא ניתן לסיים אחרי 14:00.");
    }

    const daysAhead = daysBetween(now.date, date);
    if (daysAhead < 0 || (daysAhead === 0 && startMin < now.minutes + RULES.minMinutesAhead)) {
        throw new HttpsError("failed-precondition", "אפשר לקבוע שיעור לפחות שעה מראש.");
    }
    if (daysAhead > RULES.maxDaysAhead) {
        throw new HttpsError("failed-precondition", "לא ניתן לקבוע שיעור יותר משבועיים מראש.");
    }

    // שיעור אחד ביום לכל תלמיד (בחשבון משפחתי - לכל ילד בנפרד)
    if (dayItems.some(item => sameEmail(item.email, email) && (item.kidId || null) === (kidId || null))) {
        throw new HttpsError("failed-precondition", kidId ? "לילד/ה הזה/ו כבר יש שיעור ביום הזה." : "ניתן לקבוע רק שיעור אחד ביום.");
    }

    const conflict = dayItems.some(item => {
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
        dryRun: !!(data && data.dryRun)
    };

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
        const scheduleData = await loadScheduleData(req.date, req.date);
        validateBooking(req, israelNow(), buildDay(req.date, scheduleData), email, learner.kidId);
    };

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
            IsRecurring: false
        });

        // מייל התראה למורה (נשלח ע"י sendQueuedEmail)
        await notify.queueEmail({
            subject: `שיעור חדש נקבע: ${studentName}`,
            body: `התלמיד/ה ${studentName} קבע/ה שיעור ב${req.subject} לתאריך ${req.date} ב-${req.start} למשך ${req.duration} דקות.\nהערות: ${req.notes || "אין"}`
        });

        return { ok: true, id: lessonRef.key };
    });

    // מייל אישור לתלמיד (אחרי שחרור הנעילה, כדי לא לעכב הזמנות אחרות לאותו יום)
    const when = notify.formatDateHe(req.date, true);
    await notify.notifyStudent(email, {
        emailSubject: `השיעור נקבע: ${when} בשעה ${req.start}`,
        emailBody: name => notify.studentEmail(name, [
            `${notify.whose(learner.kidId && learner.name)} ב${req.subject} נקבע ל${when} בשעה ${req.start} (${req.duration} דקות).`,
            "",
            `אפשר לבטל דרך האפליקציה עד ${RULES.cancelMinHours} שעות לפני תחילת השיעור.`,
            "נתראה!"
        ])
    });

    return result;
});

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

/** זורק HttpsError אם כבר מאוחר מדי לבטל את השיעור. */
function validateCancel(date, item, now) {
    const minutesLeft = minutesUntilLesson(date, item.start, now);
    if (minutesLeft <= 0) {
        throw new HttpsError("failed-precondition", "השיעור הזה כבר התחיל או הסתיים, ולכן אי אפשר לבטל אותו.");
    }
    if (minutesLeft < RULES.cancelMinHours * 60) {
        throw new HttpsError("failed-precondition",
            `אי אפשר לבטל שיעור פחות מ-${RULES.cancelMinHours} שעות לפני שהוא מתחיל. אם קרה משהו, צור קשר עם אופק.`);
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
                pushTitle: "השיעור בוטל ❌",
                pushBody: name => `היי ${name}, אופק ביטל את השיעור${kidName ? ` של ${kidName}` : ""} ב${subject} שנקבע ל${notify.formatDateHe(date)} בשעה ${item.start}.`,
                emailSubject: `השיעור בוטל: ${when} בשעה ${item.start}`,
                emailBody: name => notify.studentEmail(name, [
                    `${notify.whose(kidName)} ב${subject} שנקבע ל${when} בשעה ${item.start} בוטל.`,
                    ...(kind === "recurring" ? [`${notify.whose(kidName, true)} ממשיך כרגיל בשבועות הבאים.`] : []),
                    "",
                    "אפשר לקבוע שיעור אחר דרך האפליקציה. אם יש שאלות, אפשר פשוט להשיב למייל הזה."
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
                "מוזמן/ת לקבוע שיעור אחר דרך האפליקציה."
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
                "אפשר להמשיך לקבוע שיעורים דרך האפליקציה. אם יש שאלות, אפשר פשוט להשיב למייל הזה."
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
            : "לא ניתן לחסום את הזמן הזה כי כבר יש בו שיעור או חסימה. אנא פנה את המשבצת קודם.");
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
            pushTitle: recurring ? `נקבע ${forWhom} שיעור קבוע 🔁` : `נקבע ${forWhom} שיעור 📚`,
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
        if (!item.email) return false;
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
exports.addDays = addDays;
exports.dayOfWeek = dayOfWeek;

// לבדיקות
exports._internal = {
    buildDay, validateBooking, validateAdminCreate, validateCancel, minutesUntilLesson, toAdminEntry, toStudentEntry, resolveLearner,
    lessonsNeedingReminder, lessonsNeedingDayBeforeReminder, reminderKey, dayBeforeKey,
    toMinutes, fromMinutes, addDays, dayOfWeek, daysBetween, RULES, mergeRules, DEFAULT_RULES
};

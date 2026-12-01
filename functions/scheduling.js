// ==========================================
// לוגיקת היומן - מקום אחד לכל החוקים
// ==========================================
// כל החישובים של "מה תפוס ביום מסוים" וכל חוקי קביעת השיעורים נמצאים כאן,
// כדי שהאפליקציה לא תצטרך (ולא תוכל) לאכוף אותם בעצמה.

const functions = require("firebase-functions/v1");
const admin = require("firebase-admin");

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
    maxRangeDays: 21            // טווח מקסימלי לבקשת יומן אחת
};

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
            email: blocked ? null : l.StudentEmail, name: l.StudentName,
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
            email: r.StudentEmail, name: r.StudentName, subject: r.Subject, notes: r.StudentNotes || ""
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
        if (item.kind === "recurring") entry.RecurringId = item.id;
        else entry.Id = item.id;
    }
    return entry;
}

/**
 * מה שהמורה מקבל: כל הפרטים של כל פריט, כולל המפתח שלו במסד (כדי לבטל/למחוק ישירות).
 * שם התלמיד נלקח מהפרופיל העדכני שלו (studentNames), ואם אין - מהשם ששמור בשיעור.
 */
function toAdminEntry(dateStr, item, studentNames) {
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
        entry.StudentEmail = item.email || "";
        entry.StudentName = studentNames[String(item.email || "").toLowerCase()] || item.name || item.email || "";
        entry.Subject = item.subject || "";
        entry.StudentNotes = item.notes || "";
    }
    return entry;
}

/** מפה מאימייל (באותיות קטנות) לשם המלא העדכני של התלמיד. */
async function loadStudentNames() {
    const snap = await admin.database().ref("Students").once("value");
    const names = {};
    Object.values(snap.val() || {}).forEach(s => {
        if (s && s.Email) names[String(s.Email).toLowerCase()] = s.FullName || s.Email;
    });
    return names;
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
exports.getSchedule = functions.https.onCall(async (data, context) => {
    const { email } = requireAuth(context);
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
    const [scheduleData, studentNames] = await Promise.all([
        loadScheduleData(from, to),
        isAdmin ? loadStudentNames() : Promise.resolve(null)
    ]);

    const days = {};
    for (let i = 0; i <= span; i++) {
        const dateStr = addDays(from, i);
        days[dateStr] = buildDay(dateStr, scheduleData).map(item => isAdmin
            ? toAdminEntry(dateStr, item, studentNames)
            : toStudentEntry(dateStr, item, email));
    }

    const result = { today: now.date, nowMinutes: now.minutes, days };

    if (data.includeHistory) {
        // 10 השיעורים הרגילים האחרונים של התלמיד שכבר עברו
        const pastSnap = await admin.database().ref("Lessons")
            .orderByChild("DateString").endAt(addDays(now.date, -1)).limitToLast(1000).once("value");
        const past = Object.entries(pastSnap.val() || {})
            .filter(([, l]) => sameEmail(l.StudentEmail, email))
            .map(([id, l]) => ({
                DateString: l.DateString, StartTimeString: l.StartTimeString,
                DurationMinutes: Number(l.DurationMinutes) || 0, IsMine: true, IsRecurring: false,
                Subject: l.Subject || "", StudentNotes: l.StudentNotes || "", Id: id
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
function validateBooking(req, now, dayItems, email) {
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

    if (dayItems.some(item => sameEmail(item.email, email))) {
        throw new HttpsError("failed-precondition", "ניתן לקבוע רק שיעור אחד ביום.");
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

exports.bookLesson = functions.https.onCall(async (data, context) => {
    const { uid, email } = requireAuth(context);
    if (sameEmail(email, ADMIN_EMAIL)) {
        throw new HttpsError("permission-denied", "המורה קובע שיעורים מלוח הבקרה.");
    }

    const req = {
        date: data && data.date,
        start: data && data.start,
        duration: Number(data && data.duration),
        subject: data && data.subject,
        notes: (data && typeof data.notes === "string") ? data.notes : "",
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

    const check = async () => {
        const scheduleData = await loadScheduleData(req.date, req.date);
        validateBooking(req, israelNow(), buildDay(req.date, scheduleData), email);
    };

    if (req.dryRun) {
        await check();
        return { ok: true };
    }

    return withDayLock(req.date, async () => {
        await check();

        const db = admin.database();
        const studentSnap = await db.ref(`Students/${uid}`).once("value");
        const studentName = (studentSnap.val() && studentSnap.val().FullName) || email;

        const lessonRef = await db.ref("Lessons").push({
            DateString: req.date,
            StartTimeString: req.start,
            DurationMinutes: req.duration,
            StudentEmail: email,
            StudentName: studentName,
            Subject: req.subject,
            StudentNotes: req.notes,
            IsRecurring: false
        });

        // מייל התראה למורה (נשלח ע"י sendQueuedEmail)
        await db.ref("EmailQueue").push({
            Subject: `שיעור חדש נקבע: ${studentName}`,
            Body: `התלמיד/ה ${studentName} קבע/ה שיעור ב${req.subject} לתאריך ${req.date} ב-${req.start} למשך ${req.duration} דקות.\nהערות: ${req.notes || "אין"}`
        });

        return { ok: true, id: lessonRef.key };
    });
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

exports.adminCreate = functions.https.onCall(async (data, context) => {
    const { email } = requireAuth(context);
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
        studentUid: data && data.studentUid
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
    if (isLesson) {
        student = (await db.ref(`Students/${req.studentUid}`).once("value")).val();
        if (!student || !student.Email) throw new HttpsError("not-found", "התלמיד לא נמצא.");
    }

    return withDayLock(req.date, async () => {
        const scheduleData = await loadScheduleData(req.date, req.date);
        validateAdminCreate(req, buildDay(req.date, scheduleData));

        const dow = dayOfWeek(req.date);
        let ref;
        switch (req.type) {
            case "lesson":
                ref = await db.ref("Lessons").push({
                    DateString: req.date, StartTimeString: req.start,
                    StudentName: student.FullName || student.Email, StudentEmail: String(student.Email).toLowerCase(),
                    Subject: req.subject, DurationMinutes: req.duration, StudentNotes: "", IsRecurring: false
                });
                break;
            case "recurringLesson":
                ref = await db.ref("RecurringLessons").push({
                    DayOfWeek: dow, StartTime: req.start,
                    StudentName: student.FullName || student.Email, StudentEmail: String(student.Email).toLowerCase(),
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

exports.israelNow = israelNow;
exports.loadScheduleData = loadScheduleData;
exports.buildDay = buildDay;
exports.lessonsNeedingReminder = lessonsNeedingReminder;
exports.reminderKey = reminderKey;
exports.sameEmail = sameEmail;
exports.addDays = addDays;

// לבדיקות
exports._internal = { buildDay, validateBooking, validateAdminCreate, toAdminEntry, lessonsNeedingReminder, reminderKey, toMinutes, fromMinutes, addDays, dayOfWeek, daysBetween, RULES };

const functions = require("firebase-functions/v1");
// כל הפונקציות רצות באירופה, ליד מסד הנתונים (europe-west1) - חוסך הלוך-חזור מעבר לאוקיינוס.
const REGION = "europe-west1";
const regional = functions.region(REGION);
const admin = require("firebase-admin");
const { google } = require("googleapis");
const nodemailer = require("nodemailer");

admin.initializeApp();

const TEACHER_EMAIL = 'ofekiko89@gmail.com';

// יומן וקביעת שיעורים (כל החוקים בקובץ scheduling.js)
const scheduling = require("./scheduling");
const notify = require("./notify");
exports.getSchedule = scheduling.getSchedule;
exports.bookLesson = scheduling.bookLesson;
exports.cancelLesson = scheduling.cancelLesson;
exports.adminCreate = scheduling.adminCreate;
exports.adminStopRecurring = scheduling.adminStopRecurring;
exports.moveLesson = scheduling.moveLesson;
exports.saveLessonNote = scheduling.saveLessonNote;
exports.myLessonNotes = scheduling.myLessonNotes;
exports.setLessonAttachments = scheduling.setLessonAttachments;
exports.cleanupOldLessonFiles = scheduling.cleanupOldLessonFiles;
exports.setLessonOnline = scheduling.setLessonOnline;
exports.updateLessonDetails = scheduling.updateLessonDetails;
exports.adminRespondPending = scheduling.adminRespondPending;

// תחזוקה: גיבוי יומי וסיכום שגיאות מהאפליקציה
const maintenance = require("./maintenance");
exports.dailyBackup = maintenance.dailyBackup;
exports.dailyErrorDigest = maintenance.dailyErrorDigest;

// בקשות לשיעור קבוע וסיכום חודשי למורה
Object.assign(exports, (({ requestRecurring, adminRecurringRequests, adminRespondRecurring }) => ({ requestRecurring, adminRecurringRequests, adminRespondRecurring }))(require("./recurringRequests")));
Object.assign(exports, (({ adminMonthSummary, monthlyReport }) => ({ adminMonthSummary, monthlyReport }))(require("./summary")));

// "היומן השתנה" - האפליקציה והאתר מתרעננים לבד
const scheduleStamp = require("./scheduleStamp");
Object.assign(exports, scheduleStamp);

// רשימת המתנה
const waitlist = require("./waitlist");
exports.joinWaitlist = waitlist.joinWaitlist;
exports.leaveWaitlist = waitlist.leaveWaitlist;
exports.waitlistOnLessonDeleted = waitlist.waitlistOnLessonDeleted;
exports.waitlistOnLessonMoved = waitlist.waitlistOnLessonMoved;
exports.waitlistOnRecurringCancelled = waitlist.waitlistOnRecurringCancelled;
exports.waitlistOnHoldReleased = waitlist.waitlistOnHoldReleased;
exports.releaseExpiredHolds = waitlist.releaseExpiredHolds;

const payments = require("./payments");
exports.adminPayments = payments.adminPayments;
exports.adminEarnings = payments.adminEarnings;

// חופשות של המורה
const vacations = require("./vacations");
exports.adminVacations = vacations.adminVacations;
exports.adminVacationPreview = vacations.adminVacationPreview;
exports.adminAddVacation = vacations.adminAddVacation;
exports.adminDeleteVacation = vacations.adminDeleteVacation;
// הודעות לכל התלמידים
const messages = require("./messages");
exports.onBroadcastCreated = messages.onBroadcastCreated;
exports.onDirectMessageCreated = messages.onDirectMessageCreated;
exports.onDirectMessageDeleted = messages.onDirectMessageDeleted;

const accounts = require("./accounts");
exports.deleteMyAccount = accounts.deleteMyAccount;
exports.adminDeleteStudent = accounts.adminDeleteStudent;
exports.onStudentCreated = accounts.onStudentCreated; // מייל למורה על הרשמה חדשה

// משוב מהתלמידים (נשמר ל-/Feedback ונשלח במייל למורה)
const feedback = require("./feedback");
exports.submitFeedback = feedback.submitFeedback;
const registration = require("./registration");
exports.completeRegistration = registration.completeRegistration;

const auth = new google.auth.GoogleAuth({
    scopes: ['https://www.googleapis.com/auth/calendar']
});
const calendar = google.calendar({ version: 'v3', auth });
const CALENDAR_ID = 'ofekiko89@gmail.com'; 

// ==========================================
// פונקציה 1: תזכורות
// ==========================================
// רצה כל 15 דקות ושולחת שני סוגי תזכורות:
//   1. "השיעור מתחיל היום ב-..." לכל שיעור שמתחיל בעוד 0-70 דקות.
//   2. "מחר יש לנו שיעור ב-..." בערב שלפני (19:00-22:00, ראה RULES ב-scheduling.js).
// התזכורות שנשלחו נרשמות ב-/SentReminders/{date}, כדי שלא יישלחו פעמיים.
exports.sendLessonReminders = regional.pubsub.schedule("every 15 minutes").onRun(async (context) => {
    const db = admin.database();
    const rules = await scheduling.loadRules();
    const now = scheduling.israelNow();
    const tomorrow = scheduling.addDays(now.date, 1);
    // בקשות לשיעור היום שלא אושרו עד שעת השיעור - מתבטלות
    await scheduling.expirePendingLessons(now).catch(e => console.error("expirePendingLessons failed:", e));

    const [scheduleData, studentsSnap, sentSnap] = await Promise.all([
        scheduling.loadScheduleData(now.date, tomorrow),
        db.ref("Students").once("value"),
        db.ref(`SentReminders/${now.date}`).once("value")
    ]);

    const alreadySent = sentSnap.val() || {};
    const students = Object.entries(studentsSnap.val() || {});
    const tomorrowLabel = notify.formatDateHe(tomorrow);
    // בשיעור אונליין - הקישור בסוף התזכורת
    const linkSuffix = lesson => {
        const link = lesson.online ? (lesson.link || rules.onlineLink) : "";
        return link ? ` הקישור: ${link}` : "";
    };

    const jobs = [
        ...scheduling.lessonsNeedingReminder(now, scheduling.buildDay(now.date, scheduleData), alreadySent).map(lesson => ({
            lesson,
            key: scheduling.reminderKey(lesson),
            title: "תזכורת לשיעור",
            body: name => lesson.kidId
                ? `היי ${name}, השיעור של ${lesson.name} ב${lesson.subject || "שיעור"} מתחיל היום ב-${lesson.start}. נתראה!${linkSuffix(lesson)}`
                : `היי ${name}, השיעור שלנו ב${lesson.subject || "שיעור"} מתחיל היום ב-${lesson.start}. מחכה לך!${linkSuffix(lesson)}`
        })),
        ...scheduling.lessonsNeedingDayBeforeReminder(now, scheduling.buildDay(tomorrow, scheduleData), alreadySent).map(lesson => ({
            lesson,
            key: scheduling.dayBeforeKey(lesson),
            title: "תזכורת: מחר יש שיעור",
            body: name => lesson.kidId
                ? `היי ${name}, מחר (${tomorrowLabel}) יש ל${lesson.name} שיעור ב${lesson.subject || "שיעור"} בשעה ${lesson.start}. נתראה!`
                : `היי ${name}, מחר (${tomorrowLabel}) יש לנו שיעור ב${lesson.subject || "שיעור"} בשעה ${lesson.start}. נתראה!`
        }))
    ];

    let sent = 0;
    for (const job of jobs) {
        const { lesson } = job;
        // מסמנים קודם, כך שגם אם השליחה נכשלת לא ננסה שוב ושוב כל 15 דקות
        await db.ref(`SentReminders/${now.date}/${job.key}`).set(true);

        const studentEntry = students.find(([, s]) => s && scheduling.sameEmail(s.Email, lesson.email));
        if (!studentEntry) {
            console.warn(`Reminder: no student profile for ${lesson.email}`);
            continue;
        }
        const [studentUid, student] = studentEntry;
        const name = student.FullName || lesson.name || "";
        if (await notify.sendPush(studentUid, student, job.title, job.body(name))) {
            sent++;
        } else if (!notify.hasPushTarget(student) && student.WantsEmails !== false) {
            // לתלמיד אין את האפליקציה (למשל אייפון, ואופק קובע לו שיעורים) - התזכורת נשלחת במייל
            await notify.queueEmail({
                to: student.Email,
                subject: job.title.replace(/\s*[\u{1F300}-\u{1FAFF}☀-➿]+/gu, "").trim(),
                body: [job.body(name), "", "אופק"].join("\n") // הטקסט כבר פותח ב"היי {שם},"
            });
            sent++;
        }
    }

    // ניקוי רישומי תזכורות מימים קודמים
    const oldDays = await db.ref("SentReminders").orderByKey().endAt(scheduling.addDays(now.date, -1)).once("value");
    const cleanup = {};
    Object.keys(oldDays.val() || {}).forEach(day => { cleanup[day] = null; });
    if (Object.keys(cleanup).length) await db.ref("SentReminders").update(cleanup);

    if (jobs.length) console.log(`Reminders: ${jobs.length} due, ${sent} sent`);
    return null;
});

/** המיקום באירוע ביומן: הקישור בשיעור אונליין, אחרת הכתובת של התלמיד. */
async function lessonLocation(record) {
    if (!record || record.StudentEmail === "Blocked") return undefined;
    if (record.IsOnline) {
        // קישור מיוחד לשיעור, אחרת הקישור הקבוע מההגדרות
        if (record.OnlineLink) return record.OnlineLink;
        const link = (await admin.database().ref("Settings/Online/Link").once("value")).val();
        return link || undefined;
    }
    return studentAddress(record.StudentEmail);
}

/** " (אונליין)" לשיעור אונליין (בכותרת האירוע ביומן). */
const onlineMark = record => (record && record.IsOnline ? " (אונליין)" : "");

/** הכתובת של התלמיד (לשדה "מיקום" באירוע ביומן גוגל, כדי שאפשר יהיה לנווט אליה). */
async function studentAddress(email) {
    try {
        const found = await notify.findStudentByEmail(email);
        return (found && found.student.Address) || undefined;
    } catch (e) {
        console.error("studentAddress failed:", e);
        return undefined;
    }
}

// ==========================================
// פונקציה 2: שיעורים רגילים
// ==========================================
exports.addLessonToCalendar = regional.database.ref('/Lessons/{lessonId}')
    .onCreate(async (snapshot, context) => {
        const lesson = snapshot.val();
        const [startHour, startMin] = lesson.StartTimeString.split(':').map(Number);
        let endMin = startMin + lesson.DurationMinutes;
        let endHour = startHour + Math.floor(endMin / 60);
        endMin = endMin % 60;

        const event = {
            summary: `שיעור ${lesson.Subject} עם ${lesson.StudentName}${onlineMark(lesson)}`,
            description: `נקבע דרך ScheduleMe.\nהערות: ${lesson.StudentNotes || 'אין'}`,
            location: await lessonLocation(lesson),
            start: { dateTime: `${lesson.DateString}T${String(startHour).padStart(2, '0')}:${String(startMin).padStart(2, '0')}:00`, timeZone: 'Asia/Jerusalem' },
            end: { dateTime: `${lesson.DateString}T${String(endHour).padStart(2, '0')}:${String(endMin).padStart(2, '0')}:00`, timeZone: 'Asia/Jerusalem' }
        };

        try {
            const response = await calendar.events.insert({ calendarId: CALENDAR_ID, resource: event });
            await snapshot.ref.update({ googleEventId: response.data.id });
        } catch (e) { console.error(e); }
    });

exports.updateLessonInCalendar = regional.database.ref('/Lessons/{lessonId}')
    .onUpdate(async (change, context) => {
        const before = change.before.val();
        const after = change.after.val();

        // שיעור שהועבר (moveLesson): מזיזים את האירוע ביומן
        const moved = before.DateString !== after.DateString || before.StartTimeString !== after.StartTimeString;
        if (moved && after.googleEventId && after.DateString && after.StartTimeString) {
            const [h, m] = after.StartTimeString.split(':').map(Number);
            const end = h * 60 + m + (Number(after.DurationMinutes) || 0);
            const hhmm = min => `${String(Math.floor(min / 60)).padStart(2, '0')}:${String(min % 60).padStart(2, '0')}`;
            try {
                await calendar.events.patch({
                    calendarId: CALENDAR_ID,
                    eventId: after.googleEventId,
                    requestBody: {
                        start: { dateTime: `${after.DateString}T${after.StartTimeString}:00`, timeZone: 'Asia/Jerusalem' },
                        end: { dateTime: `${after.DateString}T${hhmm(end)}:00`, timeZone: 'Asia/Jerusalem' }
                    }
                });
            } catch (e) { console.error(e); }
        }

        if (before.StudentNotes !== after.StudentNotes && after.googleEventId) {
            try {
                await calendar.events.patch({
                    calendarId: CALENDAR_ID,
                    eventId: after.googleEventId,
                    requestBody: { description: `נקבע דרך ScheduleMe.\nהערות: ${after.StudentNotes || 'אין'}` }
                });
            } catch (e) { console.error(e); }
        }

        // אונליין / פרונטלי: מיקום וכותרת
        if ((!!before.IsOnline !== !!after.IsOnline || before.OnlineLink !== after.OnlineLink) && after.googleEventId) {
            try {
                await calendar.events.patch({
                    calendarId: CALENDAR_ID,
                    eventId: after.googleEventId,
                    requestBody: {
                        location: (await lessonLocation(after)) || "",
                        summary: `שיעור ${after.Subject} עם ${after.StudentName}${onlineMark(after)}`
                    }
                });
            } catch (e) { console.error(e); }
        }
    });

exports.removeLessonFromCalendar = regional.database.ref('/Lessons/{lessonId}')
    .onDelete(async (snapshot, context) => {
        const lesson = snapshot.val();
        if (lesson.RetentionCleanup) return; // ניקוי של שיעור ישן - האירוע נשאר ביומן גוגל
        if (lesson.googleEventId) {
            try { await calendar.events.delete({ calendarId: CALENDAR_ID, eventId: lesson.googleEventId }); } catch (e) {}
        }
    });

// ==========================================
// פונקציה 3: שיעורים קבועים
// ==========================================
/** שבועות שדולגו כשהשיעור הקבוע נוצר מבקשה (השעה הייתה תפוסה): לא מופיעים ביומן גוגל. */
function skipDatesRule(rLesson) {
    const dates = Array.isArray(rLesson.SkipDates) ? rLesson.SkipDates : [];
    if (!dates.length) return [];
    const time = rLesson.StartTime.replace(':', '') + '00';
    return [`EXDATE;TZID=Asia/Jerusalem:${dates.map(d => d.replace(/-/g, '') + 'T' + time).join(',')}`];
}

exports.addRecurringLessonToCalendar = regional.database.ref('/RecurringLessons/{lessonId}')
    .onCreate(async (snapshot, context) => {
        const rLesson = snapshot.val();
        const [startHour, startMin] = rLesson.StartTime.split(':').map(Number);
        let endMin = startMin + rLesson.DurationMinutes;
        let endHour = startHour + Math.floor(endMin / 60);
        endMin = endMin % 60;

        const event = {
            summary: `שיעור קבוע: ${rLesson.Subject} עם ${rLesson.StudentName}${onlineMark(rLesson)}`,
            description: `נקבע דרך ScheduleMe.\nהערות קבועות: ${rLesson.StudentNotes || 'אין'}`,
            location: await lessonLocation(rLesson),
            start: { dateTime: `${rLesson.ValidFromDateString}T${String(startHour).padStart(2, '0')}:${String(startMin).padStart(2, '0')}:00`, timeZone: 'Asia/Jerusalem' },
            end: { dateTime: `${rLesson.ValidFromDateString}T${String(endHour).padStart(2, '0')}:${String(endMin).padStart(2, '0')}:00`, timeZone: 'Asia/Jerusalem' },
            recurrence: ['RRULE:FREQ=WEEKLY', ...skipDatesRule(rLesson)]
        };

        try {
            const response = await calendar.events.insert({ calendarId: CALENDAR_ID, resource: event });
            await snapshot.ref.update({ googleEventId: response.data.id });
        } catch (e) { console.error(e); }
    });

exports.updateRecurringLessonInCalendar = regional.database.ref('/RecurringLessons/{lessonId}')
    .onUpdate(async (change, context) => {
        const before = change.before.val();
        const after = change.after.val();

        // בלי ה-ID השרת לא יעשה כלום, לכן התוספת למודלים ב-C# הייתה קריטית!
        if (!after.googleEventId) return;

        if (before.ValidUntilDateString !== after.ValidUntilDateString && after.ValidUntilDateString) {
            try {
                const vStr = after.ValidFromDateString || '2000-01-01';
                if (after.ValidUntilDateString < vStr) {
                    await calendar.events.delete({ calendarId: CALENDAR_ID, eventId: after.googleEventId });
                } else {
                    const [uYear, uMonth, uDay] = after.ValidUntilDateString.split('-');
                    const formattedUntil = `${uYear}${uMonth}${uDay}T235959Z`;
                    await calendar.events.patch({
                        calendarId: CALENDAR_ID,
                        eventId: after.googleEventId,
                        requestBody: { recurrence: [`RRULE:FREQ=WEEKLY;UNTIL=${formattedUntil}`] }
                    });
                }
            } catch (e) { console.error(e); }
        } 
        else if (!!before.IsOnline !== !!after.IsOnline || before.OnlineLink !== after.OnlineLink) {
            try {
                await calendar.events.patch({
                    calendarId: CALENDAR_ID,
                    eventId: after.googleEventId,
                    requestBody: {
                        location: (await lessonLocation(after)) || "",
                        summary: `שיעור קבוע: ${after.Subject} עם ${after.StudentName}${onlineMark(after)}`
                    }
                });
            } catch (e) { console.error(e); }
        }
        else if (before.StudentNotes !== after.StudentNotes) {
            try {
                await calendar.events.patch({
                    calendarId: CALENDAR_ID,
                    eventId: after.googleEventId,
                    requestBody: { description: `נקבע דרך ScheduleMe.\nהערות קבועות: ${after.StudentNotes || 'אין'}` }
                });
            } catch (e) { console.error(e); }
        }
    });
    
exports.removeRecurringLessonFromCalendar = regional.database.ref('/RecurringLessons/{lessonId}')
    .onDelete(async (snapshot, context) => {
        const rLesson = snapshot.val();
        if (rLesson.RetentionCleanup) return; // ניקוי של שיעור ישן - האירועים נשארים ביומן גוגל
        if (rLesson.googleEventId) {
            try { await calendar.events.delete({ calendarId: CALENDAR_ID, eventId: rLesson.googleEventId }); } catch (e) {}
        }
    });

// ==========================================
// פונקציה 5: שליחת מיילים (למורה ולתלמידים)
// ==========================================
// מי שרוצה לשלוח מייל כותב בקשה ל-/EmailQueue (בלי שום סיסמה), והפונקציה שולחת אותה.
// בלי To - המייל הולך למורה. To נקבע רק ע"י פונקציות הענן (חוקי המסד אוסרים על האפליקציה
// לכתוב To, כדי שאי אפשר יהיה לשלוח מיילים לכל כתובת דרך החשבון של המורה).
// סיסמת האפליקציה של ג'ימייל נשמרת כ-Secret בפיירבייס:
//   firebase functions:secrets:set GMAIL_APP_PASSWORD
const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

// כל משתמש מחובר יכול להוסיף בקשת מייל למורה, אז יש תקרה לשעה - שאף אחד לא יוכל להציף את תיבת הדואר
// (או לנצל את מכסת השליחה של ג'ימייל). הרבה מעל מה שקורה בשימוש רגיל.
const TEACHER_EMAILS_PER_HOUR = 60;

/** סופר מייל למורה בשעה הנוכחית (/EmailRate, רק השרת ניגש). מחזיר false אם עברנו את התקרה. */
async function teacherEmailAllowed() {
    const hour = new Date().toISOString().slice(0, 13);
    let allowed = false;
    await admin.database().ref("EmailRate").transaction(current => {
        const count = (current && current[hour]) || 0;
        allowed = count < TEACHER_EMAILS_PER_HOUR;
        return { [hour]: count + 1 }; // שעות קודמות נמחקות
    });
    return allowed;
}

/** גרסת HTML מימין לשמאל לגוף המייל (טקסט פשוט אין לו כיוון, ו-Gmail מציג אותו משמאל לימין). */
function rtlHtml(text) {
    const esc = text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
    const linked = esc.replace(/https?:\/\/[^\s<]+/g, u => `<a href="${u}" dir="ltr">${u}</a>`);
    return `<div dir="rtl" style="direction:rtl;text-align:right;font-family:Arial,sans-serif;font-size:15px;line-height:1.6">${linked.replace(/\n/g, "<br>")}</div>`;
}

exports.sendQueuedEmail = regional
    .runWith({ secrets: ["GMAIL_APP_PASSWORD"] })
    .database.ref('/EmailQueue/{emailId}')
    .onCreate(async (snapshot, context) => {
        const { Subject, Body, To } = snapshot.val() || {};
        try {
            if (typeof Subject === 'string' && typeof Body === 'string') {
                const toStudent = typeof To === 'string' && EMAIL_RE.test(To);
                if (!toStudent && !(await teacherEmailAllowed())) {
                    console.warn(`Teacher email dropped (over ${TEACHER_EMAILS_PER_HOUR}/hour): ${Subject.slice(0, 80)}`);
                    return;
                }
                const transporter = nodemailer.createTransport({
                    service: 'gmail',
                    auth: { user: TEACHER_EMAIL, pass: process.env.GMAIL_APP_PASSWORD }
                });
                await transporter.sendMail({
                    from: toStudent ? `"אופק - שיעורים פרטיים" <${TEACHER_EMAIL}>` : TEACHER_EMAIL,
                    to: toStudent ? To : TEACHER_EMAIL,
                    replyTo: TEACHER_EMAIL,
                    subject: Subject.slice(0, 200),
                    text: Body.slice(0, 2000),
                    html: rtlHtml(Body.slice(0, 2000))
                });
            }
        } catch (e) {
            console.error('Failed to send queued email:', e);
        } finally {
            // לא משאירים את ההודעות במסד
            await snapshot.ref.remove();
        }
    });

// ==========================================
// פונקציה 4: ביטול נקודתי של שבוע בודד
// ==========================================
exports.cancelSingleRecurringInstance = regional.database.ref('/CancelledRecurringLessons/{cancelId}')
    .onCreate(async (snapshot, context) => {
        const cancellation = snapshot.val();
        const db = admin.database();
        const rLessonsSnap = await db.ref("RecurringLessons").once("value");
        const rLessons = rLessonsSnap.val() || {};
        
        let matchingRecurringLesson = null;
        for (const key in rLessons) {
            const rLesson = rLessons[key];
            if (rLesson.StartTime === cancellation.StartTime && rLesson.StudentEmail === cancellation.StudentEmail) {
                
                // התיקון הקריטי: חובה לוודא שהשיעור הקבוע היה פעיל בתאריך הביטול! 
                // זה מונע מהשרת לבחור שיעורי-רפאים שהופסקו בעבר באותה שעה.
                if (rLesson.ValidFromDateString && cancellation.DateString < rLesson.ValidFromDateString) continue;
                if (rLesson.ValidUntilDateString && cancellation.DateString > rLesson.ValidUntilDateString) continue;

                const [year, month, day] = cancellation.DateString.split('-');
                const cancelDate = new Date(year, month - 1, day);
                if (cancelDate.getDay() === rLesson.DayOfWeek) {
                    matchingRecurringLesson = rLesson;
                    break;
                }
            }
        }

        if (matchingRecurringLesson && matchingRecurringLesson.googleEventId) {
            try {
                const timeMin = `${cancellation.DateString}T00:00:00+03:00`;
                const timeMax = `${cancellation.DateString}T23:59:59+03:00`;

                const instancesResponse = await calendar.events.instances({
                    calendarId: CALENDAR_ID,
                    eventId: matchingRecurringLesson.googleEventId,
                    timeMin: timeMin,
                    timeMax: timeMax,
                    timeZone: 'Asia/Jerusalem'
                });

                const instances = instancesResponse.data.items || [];
                if (instances.length > 0) {
                    await calendar.events.delete({ calendarId: CALENDAR_ID, eventId: instances[0].id });
                    console.log(`Successfully deleted specific instance.`);
                } else {
                    console.log("Found the event but couldn't find the specific instance for this date.");
                }
            } catch (e) { console.error('Error cancelling specific recurring instance:', e); }
        }
    });
exports._rtlHtml = rtlHtml;

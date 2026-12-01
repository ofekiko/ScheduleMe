const functions = require("firebase-functions/v1");
const admin = require("firebase-admin");
const { google } = require("googleapis");
const nodemailer = require("nodemailer");

admin.initializeApp();

const TEACHER_EMAIL = 'ofekiko89@gmail.com';

// יומן וקביעת שיעורים (כל החוקים בקובץ scheduling.js)
const scheduling = require("./scheduling");
exports.getSchedule = scheduling.getSchedule;
exports.bookLesson = scheduling.bookLesson;
exports.adminCreate = scheduling.adminCreate;

const auth = new google.auth.GoogleAuth({
    scopes: ['https://www.googleapis.com/auth/calendar']
});
const calendar = google.calendar({ version: 'v3', auth });
const CALENDAR_ID = 'ofekiko89@gmail.com'; 

// ==========================================
// פונקציה 1: תזכורות
// ==========================================
// רצה כל 15 דקות ושולחת תזכורת לכל שיעור שמתחיל בעוד 0-70 דקות ועוד לא קיבל תזכורת.
// (בגרסה הקודמת נבדקה רק שעה אחת מעוגלת, כך שריצה באיחור קטן הייתה מדלגת על שיעורים.)
// התזכורות שנשלחו נרשמות ב-/SentReminders/{date}, כדי שלא יישלחו פעמיים.
exports.sendLessonReminders = functions.pubsub.schedule("every 15 minutes").onRun(async (context) => {
    const db = admin.database();
    const now = scheduling.israelNow();

    const [scheduleData, studentsSnap, sentSnap] = await Promise.all([
        scheduling.loadScheduleData(now.date, now.date),
        db.ref("Students").once("value"),
        db.ref(`SentReminders/${now.date}`).once("value")
    ]);

    const due = scheduling.lessonsNeedingReminder(now, scheduling.buildDay(now.date, scheduleData), sentSnap.val() || {});
    const students = Object.entries(studentsSnap.val() || {});

    let sent = 0;
    for (const lesson of due) {
        // מסמנים קודם, כך שגם אם השליחה נכשלת לא ננסה שוב ושוב כל 15 דקות
        await db.ref(`SentReminders/${now.date}/${scheduling.reminderKey(lesson)}`).set(true);

        const studentEntry = students.find(([, s]) => s && scheduling.sameEmail(s.Email, lesson.email));
        if (!studentEntry) {
            console.warn(`Reminder: no student profile for ${lesson.email}`);
            continue;
        }
        const [studentUid, student] = studentEntry;
        if (student.WantsNotifications === false || !student.FcmToken) continue;

        const name = student.FullName || lesson.name || "";
        try {
            await admin.messaging().send({
                notification: {
                    title: "תזכורת לשיעור! 📚",
                    body: `היי ${name}, השיעור שלנו ב${lesson.subject || "שיעור"} מתחיל היום ב-${lesson.start}. מחכה לך!`
                },
                android: { priority: "high", notification: { channelId: "default_channel", sound: "default" } },
                token: student.FcmToken
            });
            sent++;
        } catch (e) {
            console.error(`Reminder to ${lesson.email} failed:`, e.code || e.message);
            // הטוקן כבר לא תקף (למשל אחרי התקנה מחדש) - מוחקים אותו; הוא יתעדכן בהתחברות הבאה
            if (e.code === "messaging/registration-token-not-registered" || e.code === "messaging/invalid-registration-token") {
                await db.ref(`Students/${studentUid}/FcmToken`).remove();
            }
        }
    }

    // ניקוי רישומי תזכורות מימים קודמים
    const oldDays = await db.ref("SentReminders").orderByKey().endAt(scheduling.addDays(now.date, -1)).once("value");
    const cleanup = {};
    Object.keys(oldDays.val() || {}).forEach(day => { cleanup[day] = null; });
    if (Object.keys(cleanup).length) await db.ref("SentReminders").update(cleanup);

    if (due.length) console.log(`Reminders: ${due.length} due, ${sent} sent`);
    return null;
});

// ==========================================
// פונקציה 2: שיעורים רגילים
// ==========================================
exports.addLessonToCalendar = functions.database.ref('/Lessons/{lessonId}')
    .onCreate(async (snapshot, context) => {
        const lesson = snapshot.val();
        const [startHour, startMin] = lesson.StartTimeString.split(':').map(Number);
        let endMin = startMin + lesson.DurationMinutes;
        let endHour = startHour + Math.floor(endMin / 60);
        endMin = endMin % 60;

        const event = {
            summary: `📚 שיעור ${lesson.Subject} עם ${lesson.StudentName}`,
            description: `נקבע דרך אפליקציית OfekTutor.\nהערות: ${lesson.StudentNotes || 'אין'}`,
            start: { dateTime: `${lesson.DateString}T${String(startHour).padStart(2, '0')}:${String(startMin).padStart(2, '0')}:00`, timeZone: 'Asia/Jerusalem' },
            end: { dateTime: `${lesson.DateString}T${String(endHour).padStart(2, '0')}:${String(endMin).padStart(2, '0')}:00`, timeZone: 'Asia/Jerusalem' }
        };

        try {
            const response = await calendar.events.insert({ calendarId: CALENDAR_ID, resource: event });
            await snapshot.ref.update({ googleEventId: response.data.id });
        } catch (e) { console.error(e); }
    });

exports.updateLessonInCalendar = functions.database.ref('/Lessons/{lessonId}')
    .onUpdate(async (change, context) => {
        const before = change.before.val();
        const after = change.after.val();

        if (before.StudentNotes !== after.StudentNotes && after.googleEventId) {
            try {
                await calendar.events.patch({
                    calendarId: CALENDAR_ID,
                    eventId: after.googleEventId,
                    requestBody: { description: `נקבע דרך אפליקציית OfekTutor.\nהערות: ${after.StudentNotes || 'אין'}` }
                });
            } catch (e) { console.error(e); }
        }
    });

exports.removeLessonFromCalendar = functions.database.ref('/Lessons/{lessonId}')
    .onDelete(async (snapshot, context) => {
        const lesson = snapshot.val();
        if (lesson.googleEventId) {
            try { await calendar.events.delete({ calendarId: CALENDAR_ID, eventId: lesson.googleEventId }); } catch (e) {}
        }
    });

// ==========================================
// פונקציה 3: שיעורים קבועים
// ==========================================
exports.addRecurringLessonToCalendar = functions.database.ref('/RecurringLessons/{lessonId}')
    .onCreate(async (snapshot, context) => {
        const rLesson = snapshot.val();
        const [startHour, startMin] = rLesson.StartTime.split(':').map(Number);
        let endMin = startMin + rLesson.DurationMinutes;
        let endHour = startHour + Math.floor(endMin / 60);
        endMin = endMin % 60;

        const event = {
            summary: `🔁 שיעור קבוע: ${rLesson.Subject} עם ${rLesson.StudentName}`,
            description: `נקבע דרך אפליקציית OfekTutor.\nהערות קבועות: ${rLesson.StudentNotes || 'אין'}`,
            start: { dateTime: `${rLesson.ValidFromDateString}T${String(startHour).padStart(2, '0')}:${String(startMin).padStart(2, '0')}:00`, timeZone: 'Asia/Jerusalem' },
            end: { dateTime: `${rLesson.ValidFromDateString}T${String(endHour).padStart(2, '0')}:${String(endMin).padStart(2, '0')}:00`, timeZone: 'Asia/Jerusalem' },
            recurrence: ['RRULE:FREQ=WEEKLY']
        };

        try {
            const response = await calendar.events.insert({ calendarId: CALENDAR_ID, resource: event });
            await snapshot.ref.update({ googleEventId: response.data.id });
        } catch (e) { console.error(e); }
    });

exports.updateRecurringLessonInCalendar = functions.database.ref('/RecurringLessons/{lessonId}')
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
        else if (before.StudentNotes !== after.StudentNotes) {
            try {
                await calendar.events.patch({
                    calendarId: CALENDAR_ID,
                    eventId: after.googleEventId,
                    requestBody: { description: `נקבע דרך אפליקציית OfekTutor.\nהערות קבועות: ${after.StudentNotes || 'אין'}` }
                });
            } catch (e) { console.error(e); }
        }
    });
    
exports.removeRecurringLessonFromCalendar = functions.database.ref('/RecurringLessons/{lessonId}')
    .onDelete(async (snapshot, context) => {
        const rLesson = snapshot.val();
        if (rLesson.googleEventId) {
            try { await calendar.events.delete({ calendarId: CALENDAR_ID, eventId: rLesson.googleEventId }); } catch (e) {}
        }
    });

// ==========================================
// פונקציה 5: שליחת מייל התראה למורה
// ==========================================
// האפליקציה כותבת בקשה ל-/EmailQueue (בלי שום סיסמה), והפונקציה שולחת את המייל.
// סיסמת האפליקציה של ג'ימייל נשמרת כ-Secret בפיירבייס:
//   firebase functions:secrets:set GMAIL_APP_PASSWORD
exports.sendQueuedEmail = functions
    .runWith({ secrets: ["GMAIL_APP_PASSWORD"] })
    .database.ref('/EmailQueue/{emailId}')
    .onCreate(async (snapshot, context) => {
        const { Subject, Body } = snapshot.val() || {};
        try {
            if (typeof Subject === 'string' && typeof Body === 'string') {
                const transporter = nodemailer.createTransport({
                    service: 'gmail',
                    auth: { user: TEACHER_EMAIL, pass: process.env.GMAIL_APP_PASSWORD }
                });
                await transporter.sendMail({
                    from: TEACHER_EMAIL,
                    to: TEACHER_EMAIL,
                    subject: Subject.slice(0, 200),
                    text: Body.slice(0, 2000)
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
exports.cancelSingleRecurringInstance = functions.database.ref('/CancelledRecurringLessons/{cancelId}')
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
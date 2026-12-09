// ==========================================
// "היומן השתנה": כל שינוי בשיעורים, בחסימות, בשעות השמורות או בחוקים מעדכן את /ScheduleStamp/At.
// האפליקציה והאתר מאזינים לערך הזה ומרעננים את המסך בעצמם (בלי לרענן ידנית).
// הערך הוא רק זמן - אין בו שום מידע על השיעורים, ולכן כל משתמש מחובר יכול לקרוא אותו.
// ==========================================

const functions = require("firebase-functions/v1");
const regional = functions.region("europe-west1");
const admin = require("firebase-admin");

const touch = () => admin.database().ref("ScheduleStamp/At").set(admin.database.ServerValue.TIMESTAMP);

exports.stampOnLesson = regional.database.ref("/Lessons/{id}").onWrite(touch);
exports.stampOnRecurring = regional.database.ref("/RecurringLessons/{id}").onWrite(touch);
exports.stampOnBlock = regional.database.ref("/RecurringBlocks/{id}").onWrite(touch);
exports.stampOnCancelledRecurring = regional.database.ref("/CancelledRecurringLessons/{id}").onWrite(touch);
exports.stampOnHold = regional.database.ref("/WaitlistHolds/{date}").onWrite(touch);
exports.stampOnRules = regional.database.ref("/Settings/Rules").onWrite(touch);
exports.stampOnRecurringRequest = regional.database.ref("/RecurringRequests/{id}").onWrite(touch); // התגית "בקשה לשיעור קבוע"

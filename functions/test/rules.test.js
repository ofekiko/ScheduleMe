// בדיקות לחוקי היומן בשרת: קביעה, ביטול, העברה, רשימת המתנה, מחירים והתראות.
// מריצים מתיקיית functions:  npm test
// (בלי חיבור ל-Firebase - רק הפונקציות שמחליטות מה מותר.)
const test = require("node:test");
const assert = require("node:assert/strict");

const scheduling = require("../scheduling");
const waitlist = require("../waitlist");
const payments = require("../payments");
const notify = require("../notify");

const S = scheduling._internal;
const W = waitlist._internal;
const RULES = S.RULES;

// חוקים קבועים לבדיקות (כמו ברירת המחדל), בלי חופשות
Object.assign(RULES, {
    dayStart: 10 * 60, lastStart: 21 * 60, fridayEnd: 14 * 60, breakMinutes: 15, slotMinutes: 15,
    maxDaysAhead: 14, cancelMinHours: 6, graceMinutes: 15, vacations: []
});

// יום שני 4/1/2027, השעה 09:00
const MONDAY = "2027-01-04";
const now = { date: MONDAY, minutes: 9 * 60, ms: Date.UTC(2027, 0, 4, 7, 0) };
const ME = "student@example.com";
const OTHER = "other@example.com";

const lesson = (start, durationMinutes = 60, email = OTHER, extra = {}) =>
    ({ kind: "lesson", id: "L" + start, start, durationMinutes, email, kidId: null, ...extra });

/** מצפה שהפונקציה תיכשל עם הודעה שמכילה את הטקסט. */
function rejects(fn, text) {
    assert.throws(fn, err => String(err.message).includes(text), `expected error containing "${text}"`);
}

test.describe("קביעת שיעור", () => {
    const book = (date, start, items = [], duration = 60, email = ME, kidId = null) =>
        S.validateBooking({ date, start, duration }, now, items, email, kidId);

    test("שיעור רגיל בעוד יומיים - מותר", () => book("2027-01-06", "17:00"));
    test("בשבת - אסור", () => rejects(() => book("2027-01-09", "17:00"), "בשבת"));
    test("שעה שכבר עברה היום - אסור", () =>
        rejects(() => S.validateBooking({ date: MONDAY, start: "12:00", duration: 60 }, { ...now, minutes: 13 * 60 }, [], ME), "כבר עברה"));
    test("שעה שעוד לא הגיעה היום - מותר (כבקשה)", () => book(MONDAY, "17:00"));
    test("יותר משבועיים מראש - אסור", () => rejects(() => book("2027-01-19", "17:00"), "שבועיים"));
    test("לפני תחילת היום - אסור", () => rejects(() => book("2027-01-06", "09:45"), "מחוץ לשעות"));
    test("לא על משבצת של 15 דקות - אסור", () => rejects(() => book("2027-01-06", "17:10"), "מחוץ לשעות"));
    test("בשישי מסתיים אחרי 14:00 - אסור", () => rejects(() => book("2027-01-08", "13:00"), "בשישי"));
    test("בשישי מסתיים בזמן - מותר", () => book("2027-01-08", "12:45"));

    test("שיעור שני באותו יום לאותו תלמיד - אסור", () =>
        rejects(() => book("2027-01-06", "17:00", [lesson("12:00", 60, ME)]), "שיעור אחד ביום"));
    test("בחשבון משפחתי - ילד אחר באותו יום מותר", () =>
        book("2027-01-06", "17:00", [lesson("12:00", 60, ME, { kidId: "kid1" })], 60, ME, "kid2"));

    test("מתנגש עם ההפסקה אחרי שיעור אחר - אסור", () =>
        rejects(() => book("2027-01-06", "17:00", [lesson("16:00")]), "מתנגש"));
    test("אחרי השיעור וההפסקה - מותר", () => book("2027-01-06", "17:15", [lesson("16:00")]));
    test("שעה ששמורה למישהו אחר מרשימת ההמתנה - אסור", () =>
        rejects(() => book("2027-01-06", "17:00", [{ kind: "hold", start: "17:00", durationMinutes: 60, holdEmail: OTHER }]), "מתנגש"));
    test("שעה ששמורה לי - מותר", () =>
        book("2027-01-06", "17:00", [{ kind: "hold", start: "17:00", durationMinutes: 60, holdEmail: ME }]));
});

test.describe("ביטול שיעור", () => {
    test("יותר מ-6 שעות לפני - מותר", () => S.validateCancel(MONDAY, lesson("16:00", 60, ME), now));
    test("פחות מ-6 שעות לפני - אסור", () =>
        rejects(() => S.validateCancel(MONDAY, lesson("14:00", 60, ME), now), "פחות מ-6 שעות"));
    test("שיעור שכבר התחיל - אסור", () =>
        rejects(() => S.validateCancel(MONDAY, lesson("09:00", 60, ME), now), "כבר התחיל"));
    test("בקשה שמחכה לאישור - מותר עד שמתחיל", () =>
        S.validateCancel(MONDAY, lesson("10:00", 60, ME, { pending: true }), now));
    test("ברבע השעה אחרי הקביעה - מותר גם קרוב לשיעור", () =>
        S.validateCancel(MONDAY, lesson("10:00", 60, ME, { bookedAt: now.ms - 5 * 60000 }), now));
    test("אחרי רבע השעה - חוזר החוק הרגיל", () =>
        rejects(() => S.validateCancel(MONDAY, lesson("10:00", 60, ME, { bookedAt: now.ms - 20 * 60000 }), now), "פחות מ-6 שעות"));
});

test.describe("העברת שיעור (תלמיד)", () => {
    const item = lesson("17:00", 60, ME, { id: "A" });
    test("ליום אחר בשעה פנויה - מותר", () =>
        S.validateMove(item, { date: "2027-01-06", newDate: "2027-01-07", newStart: "12:00" }, now, [], false));
    test("בקשה שמחכה לאישור - אי אפשר להעביר", () =>
        rejects(() => S.validateMove({ ...item, pending: true }, { date: "2027-01-06", newDate: "2027-01-07", newStart: "12:00" }, now, [], false), "מחכה לאישור"));
    test("בקשה כפולה להעביר להיום - אסור", () => {
        const existing = lesson("18:00", 60, ME, { pending: true, moveFrom: { Id: "A", Date: "2027-01-06" } });
        rejects(() => S.validateMove(item, { date: "2027-01-06", newDate: MONDAY, newStart: "19:30" }, now, [existing], false), "כבר ביקשת");
    });
    test("לאותה שעה בדיוק - אסור", () =>
        rejects(() => S.validateMove(item, { date: "2027-01-06", newDate: "2027-01-06", newStart: "17:00" }, now, [item], false), "כבר נמצא"));
});

test.describe("רשימת המתנה", () => {
    const at = (minutes, date = MONDAY) => ({ date, minutes });
    const holdMinutes = (date, start, n) => (W.holdUntil(date, start, n, 0)) / 60000;

    test("ביום - שעה שלמה", () => assert.equal(holdMinutes("2027-01-05", "17:00", at(12 * 60)), 60));
    test("ב-23:00 - נספר מ-08:00 (עד 09:00)", () => assert.equal(holdMinutes("2027-01-06", "17:00", at(23 * 60)), 600));
    test("ב-02:00 - נספר מ-08:00", () => assert.equal(holdMinutes("2027-01-06", "17:00", at(2 * 60)), 420));
    test("לא אחרי שהשיעור מתחיל", () => assert.equal(holdMinutes(MONDAY, "12:30", at(12 * 60)), 30));

    test("לפי סדר ההרשמה, והשני מחכה כשהשעה נשמרה לראשון", () => {
        const entries = {
            late: { Email: "b@x.com", Start: "17:00", Duration: 60, CreatedAt: 200 },
            early: { Email: "a@x.com", Start: "17:00", Duration: 60, CreatedAt: 100 }
        };
        const out = W.entriesToNotify(entries, "2027-01-06", "17:00", [], now, RULES, null, 0);
        assert.deepEqual(out.map(([uid]) => uid), ["early"]);
    });
    test("שתי שעות שלא חופפות - שניהם מקבלים", () => {
        const entries = {
            a: { Email: "a@x.com", Start: "12:00", Duration: 60, CreatedAt: 1 },
            b: { Email: "b@x.com", Start: "17:00", Duration: 60, CreatedAt: 2 }
        };
        assert.equal(W.entriesToNotify(entries, "2027-01-06", null, [], now, RULES, null, 0).length, 2);
    });
    test("מי שפינה את השעה לא מקבל הודעה עליה", () => {
        const entries = { a: { Email: "a@x.com", Start: "12:00", Duration: 60, CreatedAt: 1 } };
        assert.equal(W.entriesToNotify(entries, "2027-01-06", null, [], now, RULES, "A@x.com", 0).length, 0);
    });
    test("שעה חסומה מזוהה (אי אפשר לחכות לה)", () => {
        const block = { kind: "block", start: "16:30", durationMinutes: 60 };
        assert.ok(W.blockedConflict({ Start: "17:00", Duration: 60 }, [block], RULES));
        assert.ok(!W.blockedConflict({ Start: "17:00", Duration: 60 }, [lesson("16:30")], RULES));
    });
    test("לא מודיעים על שעה שכבר עברה", () => {
        assert.equal(W.shouldNotify(MONDAY, "08:00", now), false);
        assert.equal(W.shouldNotify(MONDAY, "17:00", now), true);
        assert.equal(W.shouldNotify("2027-01-03", "17:00", now), false);
    });
});

test.describe("מחירים", () => {
    const { defaultPrice } = payments._internal;
    const settings = { price60: 150, price90: 210, price120: 280 };
    test("מחיר לפי אורך", () => {
        assert.equal(defaultPrice(60, settings, 0), 150);
        assert.equal(defaultPrice(90, settings, 0), 210);
        assert.equal(defaultPrice(120, settings, 0), 280);
    });
    test("בלי מחיר לשעה וחצי - לפי המחיר לשעה", () => assert.equal(defaultPrice(90, { price60: 150 }, 0), 225));
    test("מחיר מיוחד לתלמיד גובר", () => assert.equal(defaultPrice(90, settings, 120), 180));
    test("בלי מחירים - 0", () => assert.equal(defaultPrice(60, {}, 0), 0));
});

test.describe("התראות לכמה טלפונים", () => {
    const { pushTargets } = notify._internal;
    test("כל הטלפונים והדפדפנים, בלי כפילויות", () => {
        const student = { FcmToken: "A", Devices: { p1: { Token: "A", At: 1 }, p2: { Token: "B", At: 2 } }, WebPush: { w: { Token: "W" } } };
        assert.deepEqual(pushTargets("u", student).map(t => t.token).sort(), ["A", "B", "W"]);
    });
    test("עד 5 טלפונים, הכי חדשים קודם", () => {
        const Devices = Object.fromEntries([...Array(7)].map((_, i) => ["d" + i, { Token: "T" + i, At: i }]));
        assert.deepEqual(pushTargets("u", { Devices }).map(t => t.token), ["T6", "T5", "T4", "T3", "T2"]);
    });
    test("בלי טלפונים - אין יעדים", () => assert.equal(pushTargets("u", {}).length, 0));
});

test.describe("תחזוקה", () => {
    const maintenance = require("../maintenance")._internal;
    test("מוחקים רק גיבויים ישנים מ-30 יום", () => {
        const names = ["Backups/2026-11-01.json", "Backups/2026-12-01.json", "Backups/other.txt"];
        assert.deepEqual(maintenance.oldBackups(names, "2026-12-09"), ["Backups/2026-11-01.json"]);
    });
    test("מייל השגיאות מחלק לאפליקציה ולשרת", () => {
        const text = maintenance.errorDigest(
            [{ Where: "Booking", Message: "boom", Platform: "Android", Version: "1.1" }],
            [{ Where: "bookLesson", Message: "a" }, { Where: "bookLesson", Message: "b" }]);
        assert.match(text, /באפליקציה - 1 שגיאות/);
        assert.match(text, /בשרת - 2 שגיאות/);
        assert.match(text, /bookLesson - 2 פעמים/);
    });
    test("בלי שגיאות מהשרת - רק החלק של האפליקציה", () => {
        const text = maintenance.errorDigest([{ Where: "X", Message: "m" }]);
        assert.doesNotMatch(text, /בשרת/);
    });
});

test.describe("בקשה לשיעור קבוע", () => {
    const R = require("../recurringRequests")._internal;
    // נתוני יומן בצורה של loadScheduleData
    const data = (lessons = {}, recurring = {}, blocks = {}) => ({ lessons, recurring, blocks, cancelled: {}, holds: null });
    const req = { dayOfWeek: 1, start: "17:00", duration: 60, fromDate: "2027-01-11" };

    test("שעה פנויה כל השבועות - אין התנגשויות", () => {
        assert.deepEqual(R.recurringConflicts(req, data(), RULES), { every: null, dates: [] });
    });
    test("שבוע אחד תפוס בשיעור רגיל - מדלגים רק עליו", () => {
        const lessons = { a: { DateString: "2027-01-25", StartTimeString: "17:30", DurationMinutes: 60, StudentEmail: OTHER } };
        assert.deepEqual(R.recurringConflicts(req, data(lessons), RULES).dates, ["2027-01-25"]);
    });
    test("שיעור קבוע אחר באותה שעה - אי אפשר לאשר", () => {
        const recurring = { r: { DayOfWeek: 1, StartTime: "16:30", DurationMinutes: 60, StudentEmail: OTHER, ValidFromDateString: "2026-01-01" } };
        assert.match(R.recurringConflicts(req, data({}, recurring), RULES).every, /שיעור קבוע אחר/);
    });
    test("חסימה קבועה - אי אפשר לאשר", () => {
        const blocks = { b: { DayOfWeek: 1, StartTime: "16:00", EndTime: "20:00", ValidFromDateString: "2026-01-01" } };
        assert.match(R.recurringConflicts(req, data({}, {}, blocks), RULES).every, /חסומה/);
    });
    test("הבקשה מתחילה שבוע אחרי השיעור", () => {
        const r = R.requestFromLesson("L1", { DateString: "2027-01-06", StartTimeString: "17:00", DurationMinutes: 90, StudentEmail: "A@B.com", StudentName: "דנה", Subject: "מתמטיקה" }, MONDAY);
        assert.equal(r.FromDate, "2027-01-13");
        assert.equal(r.DayOfWeek, 3);
        assert.equal(r.StudentEmail, "a@b.com");
    });
});

test.describe("סיכום חודשי", () => {
    const M = require("../summary")._internal;
    const row = (name, price, paid, subject = "מתמטיקה", duration = 60) => ({ StudentName: name, Price: price, Paid: paid, Subject: subject, DurationMinutes: duration });

    test("הכנסה, לא שולם, תלמידים ומקצועות", () => {
        const s = M.summarizeMonth("2027-01", [row("דנה", 150, true), row("דנה", 150, false), row("יואב", 220, true, "פיזיקה", 90)], null, [], 1);
        assert.equal(s.Lessons, 3);
        assert.equal(s.Minutes, 210);
        assert.equal(s.Income, 520);
        assert.equal(s.Unpaid, 150);
        assert.deepEqual(s.UnpaidStudents, ["דנה"]);
        assert.equal(s.ActiveStudents, 2);
        assert.equal(s.NewStudents, 1);
        assert.deepEqual(s.BySubject[0], { Subject: "מתמטיקה", Lessons: 2 });
        assert.equal(s.ByStudent[0].Name, "דנה");
    });
    test("ביטולים מאוחרים ודמי ביטול", () => {
        const s = M.summarizeMonth("2027-01", [], null, [{ MinutesBefore: 600 }, { MinutesBefore: 300 }, { MinutesBefore: 60, ByTeacher: true }], 0);
        assert.equal(s.Cancellations, 3);
        assert.equal(s.LateCancellations, 2);
        assert.equal(s.LateFees, 150);
        assert.equal(s.TeacherCancellations, 1);
    });
    test("חודש מהארכיון נכנס לסכומים", () => {
        const archive = { Lessons: 4, Minutes: 240, Received: 600, Students: [{ Name: "דנה", Lessons: 4, Received: 600 }] };
        const s = M.summarizeMonth("2026-08", [], archive, [], 0);
        assert.equal(s.Lessons, 4);
        assert.equal(s.Income, 600);
        assert.equal(s.Partial, true);
    });
    test("לפני תחילת המעקב - לא נחשב חוב, אבל כן הכנסה", () => {
        const rows = [{ ...row("דנה", 150, false), Date: "2027-01-03" }, { ...row("יואב", 150, false), Date: "2027-01-20" }];
        const s = M.summarizeMonth("2027-01", rows, null, [], 0, "2027-01-10");
        assert.equal(s.Unpaid, 150);
        assert.deepEqual(s.UnpaidStudents, ["יואב"]);
        assert.equal(s.Income, 300);
    });
    test("חודש קודם וסוף חודש", () => {
        assert.equal(M.prevMonth("2027-01"), "2026-12");
        assert.equal(M.monthEnd("2028-02"), "2028-02-29");
    });
    test("טקסט ההתראה", () => {
        const s = M.summarizeMonth("2027-01", [row("דנה", 150, false)], null, [], 0);
        assert.match(M.reportText(s).short, /1 שיעורים · 150 ₪ · 150 ₪ עוד לא שולם/);
    });
});

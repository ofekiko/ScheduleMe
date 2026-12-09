// תרגילי כתיבת קוד במדעי המחשב, לכל נושא. בתשובות: פתרון לדוגמה ב-Java וב-C#.
// לכל תרגיל יש בדיקות: ערכים למשתנים, והפלט הנכון מחושב כאן ב-JS (ref).
// verify-cs.js מריץ את הפתרון עם כל בדיקה בשתי השפות ומשווה.
const { codePair, rotate } = require('./cs');

const W = {};
// text: המשימה. sig: חתימת הפעולה שצריך לכתוב (מוצגת בשאלה). decl/body: הפתרון.
// call: קוד שמפעיל את הפתרון בבדיקה (לא מוצג). tests: ערכי המשתנים. ref: הפלט הנכון לכל בדיקה.
function task(text, { sig = '', decl = '', body = '', call = '', tests, ref }) {
  const q = text + (sig ? codePair(sig) : '');
  const a = codePair([decl, body].filter(Boolean).join('\n\n'));
  return { q, a, write: { decl, body, call, tests: tests.map(vals => ({ vals, out: String(ref(vals)) })) } };
}
const given = list => `נתונים ${list}.`;
const lines = (...xs) => xs.join('\n');
const sum = a => a.reduce((x, y) => x + y, 0);
const yn = b => (b ? 'yes' : 'no');
const PRN = 'הדפיסו "yes" אם כן ו-"no" אם לא.';
const RET_YN = 'הפעולה מחזירה true אם כן, ו-false אם לא.';
const callYN = c => `@P(${c} ? "yes" : "no");`;
const digits = n => String(n).split('').map(Number);

// ---------- ז': משתנים והשמה ----------
W.vars = r => rotate(8, r, [
  () => task(`${given('שני משתנים מסוג int בשם a ו-b')} כתבו קטע קוד שמדפיס בשלוש שורות את הסכום שלהם, את ההפרש a פחות b, ואת המכפלה.`, {
    body: '@P(a + b);\n@P(a - b);\n@P(a * b);', tests: [{ a: 7, b: 3 }, { a: 2, b: 9 }, { a: -4, b: 5 }], ref: v => lines(v.a + v.b, v.a - v.b, v.a * v.b) }),
  () => task(`${given('משתנה seconds מסוג int (מספר שניות)')} כתבו קטע קוד שמדפיס כמה דקות שלמות יש בו, ובשורה השנייה כמה שניות נשארות.`, {
    body: 'int minutes = seconds / 60;\nint rest = seconds % 60;\n@P(minutes);\n@P(rest);', tests: [{ seconds: 135 }, { seconds: 59 }, { seconds: 3600 }], ref: v => lines(Math.trunc(v.seconds / 60), v.seconds % 60) }),
  () => task(`${given('משתנה n מסוג int, מספר תלת-ספרתי')} כתבו קטע קוד שמדפיס את סכום הספרות שלו.`, {
    body: 'int units = n % 10;\nint tens = n / 10 % 10;\nint hundreds = n / 100;\n@P(units + tens + hundreds);', tests: [{ n: 123 }, { n: 909 }, { n: 500 }], ref: v => sum(digits(v.n)) }),
  () => task(`${given('שני משתנים מסוג int בשם a ו-b')} כתבו קטע קוד שמחליף בין הערכים שלהם, ואז מדפיס את a ואת b באותה שורה עם רווח ביניהם.`, {
    body: 'int temp = a;\na = b;\nb = temp;\n@P(a + " " + b);', tests: [{ a: 4, b: 9 }, { a: 0, b: -3 }], ref: v => `${v.b} ${v.a}` }),
  () => task(`${given('משתנה price מסוג int (מחיר בשקלים) ומשתנה percent מסוג int (אחוז ההנחה)')} כתבו קטע קוד שמדפיס את המחיר אחרי ההנחה (בחילוק שלמים).`, {
    body: 'int discount = price * percent / 100;\n@P(price - discount);', tests: [{ price: 200, percent: 15 }, { price: 99, percent: 10 }, { price: 50, percent: 0 }], ref: v => v.price - Math.trunc(v.price * v.percent / 100) }),
  () => task(`${given('משתנה n מסוג int, מספר תלת-ספרתי')} כתבו קטע קוד שמדפיס את המספר שמתקבל מהספרות שלו בסדר הפוך (למשל 123 ← 321).`, {
    body: 'int units = n % 10;\nint tens = n / 10 % 10;\nint hundreds = n / 100;\n@P(units * 100 + tens * 10 + hundreds);', tests: [{ n: 123 }, { n: 450 }, { n: 707 }], ref: v => (v.n % 10) * 100 + (Math.trunc(v.n / 10) % 10) * 10 + Math.trunc(v.n / 100) }),
  () => task(`${given('משתנה x מסוג int')} כתבו קטע קוד שמדפיס את x בריבוע, ובשורה השנייה את x בחזקת 3.`, {
    body: '@P(x * x);\n@P(x * x * x);', tests: [{ x: 4 }, { x: -3 }, { x: 0 }], ref: v => lines(v.x * v.x, v.x * v.x * v.x) }),
  () => task(`${given('שלושה משתנים מסוג int בשם a, b ו-c (ציונים)')} כתבו קטע קוד שמדפיס את הממוצע שלהם בחילוק שלמים.`, {
    body: '@P((a + b + c) / 3);', tests: [{ a: 80, b: 90, c: 100 }, { a: 70, b: 71, c: 75 }], ref: v => Math.trunc((v.a + v.b + v.c) / 3) }),
]);

// ---------- ז': בסיסי ספירה (בלי לולאות) ----------
W.base7 = r => rotate(6, r, [
  () => task(`${given('משתנה n מסוג int, מספר בין 0 ל-15')} כתבו קטע קוד שמדפיס את n בבסיס 2, בדיוק ב-4 ספרות (למשל 5 ← 0101).`, {
    body: '@W(n / 8);\n@W(n / 4 % 2);\n@W(n / 2 % 2);\n@P(n % 2);', tests: [{ n: 5 }, { n: 15 }, { n: 8 }, { n: 0 }], ref: v => v.n.toString(2).padStart(4, '0') }),
  () => task(`${given('משתנה b מסוג int שמכיל מספר בינארי בן 3 ספרות (למשל 101)')} כתבו קטע קוד שמדפיס את הערך שלו בבסיס 10.`, {
    body: 'int d2 = b / 100;\nint d1 = b / 10 % 10;\nint d0 = b % 10;\n@P(d2 * 4 + d1 * 2 + d0);', tests: [{ b: 101 }, { b: 111 }, { b: 10 }, { b: 100 }], ref: v => parseInt(String(v.b), 2) }),
  () => task(`${given('משתנה n מסוג int, מספר בין 0 ל-7')} כתבו קטע קוד שמדפיס את n בבסיס 2, בדיוק ב-3 ספרות.`, {
    body: '@W(n / 4);\n@W(n / 2 % 2);\n@P(n % 2);', tests: [{ n: 6 }, { n: 1 }, { n: 7 }], ref: v => v.n.toString(2).padStart(3, '0') }),
  () => task(`${given('משתנה b מסוג int שמכיל מספר בינארי בן 4 ספרות (למשל 1011)')} כתבו קטע קוד שמדפיס את הערך שלו בבסיס 10.`, {
    body: 'int d3 = b / 1000;\nint d2 = b / 100 % 10;\nint d1 = b / 10 % 10;\nint d0 = b % 10;\n@P(d3 * 8 + d2 * 4 + d1 * 2 + d0);', tests: [{ b: 1011 }, { b: 1111 }, { b: 1000 }, { b: 110 }], ref: v => parseInt(String(v.b), 2) }),
  () => task(`${given('משתנה n מסוג int, מספר בין 0 ל-63')} כתבו קטע קוד שמדפיס את n בבסיס 8, בדיוק בשתי ספרות.`, {
    body: '@W(n / 8);\n@P(n % 8);', tests: [{ n: 9 }, { n: 63 }, { n: 7 }], ref: v => v.n.toString(8).padStart(2, '0') }),
  () => task(`${given('משתנה n מסוג int, מספר בין 0 ל-15')} כתבו קטע קוד שמדפיס "yes" אם הספרה הימנית של n בבסיס 2 היא 1, ו-"no" אחרת.`, {
    body: 'if (n % 2 == 1)\n    @P("yes");\nelse\n    @P("no");', tests: [{ n: 5 }, { n: 8 }, { n: 0 }], ref: v => yn(v.n % 2 === 1) }),
]);

// ---------- ז': תנאים ----------
W.if7 = r => rotate(8, r, [
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס "even" אם n זוגי, ו-"odd" אם לא.`, {
    body: 'if (n % 2 == 0)\n    @P("even");\nelse\n    @P("odd");', tests: [{ n: 4 }, { n: 7 }, { n: 0 }, { n: -3 }], ref: v => (v.n % 2 === 0 ? 'even' : 'odd') }),
  () => task(`${given('שני משתנים מסוג int בשם a ו-b')} כתבו קטע קוד שמדפיס את הגדול מביניהם, או "equal" אם הם שווים.`, {
    body: 'if (a > b)\n    @P(a);\nelse if (b > a)\n    @P(b);\nelse\n    @P("equal");', tests: [{ a: 3, b: 8 }, { a: 9, b: 2 }, { a: 5, b: 5 }], ref: v => (v.a > v.b ? v.a : v.b > v.a ? v.b : 'equal') }),
  () => task(`${given('משתנה grade מסוג int')} כתבו קטע קוד שמדפיס "pass" אם הציון 55 ומעלה, ו-"fail" אחרת.`, {
    body: 'if (grade >= 55)\n    @P("pass");\nelse\n    @P("fail");', tests: [{ grade: 55 }, { grade: 54 }, { grade: 90 }], ref: v => (v.grade >= 55 ? 'pass' : 'fail') }),
  () => task(`${given('שלושה משתנים מסוג int בשם a, b ו-c')} כתבו קטע קוד שמדפיס את הגדול מבין השלושה.`, {
    body: 'int max = a;\nif (b > max)\n    max = b;\nif (c > max)\n    max = c;\n@P(max);', tests: [{ a: 1, b: 9, c: 4 }, { a: 7, b: 2, c: 7 }, { a: -1, b: -5, c: -2 }], ref: v => Math.max(v.a, v.b, v.c) }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס "positive", "negative" או "zero".`, {
    body: 'if (n > 0)\n    @P("positive");\nelse if (n < 0)\n    @P("negative");\nelse\n    @P("zero");', tests: [{ n: 5 }, { n: -2 }, { n: 0 }], ref: v => (v.n > 0 ? 'positive' : v.n < 0 ? 'negative' : 'zero') }),
  () => task(`${given('משתנה age מסוג int')} כרטיס עולה 20 ₪ לילדים מתחת לגיל 12, 25 ₪ מגיל 65 ומעלה, ו-40 ₪ לכל השאר. כתבו קטע קוד שמדפיס את המחיר.`, {
    body: 'if (age < 12)\n    @P(20);\nelse if (age >= 65)\n    @P(25);\nelse\n    @P(40);', tests: [{ age: 8 }, { age: 12 }, { age: 70 }, { age: 64 }], ref: v => (v.age < 12 ? 20 : v.age >= 65 ? 25 : 40) }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שבודק אם n מתחלק גם ב-3 וגם ב-5. ${PRN}`, {
    body: 'if (n % 3 == 0 && n % 5 == 0)\n    @P("yes");\nelse\n    @P("no");', tests: [{ n: 30 }, { n: 9 }, { n: 10 }, { n: 0 }], ref: v => yn(v.n % 3 === 0 && v.n % 5 === 0) }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס את הערך המוחלט של n (בלי פעולת Math).`, {
    body: 'if (n < 0)\n    n = -n;\n@P(n);', tests: [{ n: -7 }, { n: 4 }, { n: 0 }], ref: v => Math.abs(v.n) }),
]);

// ---------- ח': תנאים מורכבים ----------
W.if8 = r => rotate(8, r, [
  () => task(`${given('משתנה y מסוג int (שנה)')} שנה מעוברת מתחלקת ב-4 ולא ב-100, או מתחלקת ב-400. כתבו קטע קוד שבודק אם y שנה מעוברת. ${PRN}`, {
    body: 'if ((y % 4 == 0 && y % 100 != 0) || y % 400 == 0)\n    @P("yes");\nelse\n    @P("no");', tests: [{ y: 2024 }, { y: 1900 }, { y: 2000 }, { y: 2023 }], ref: v => yn((v.y % 4 === 0 && v.y % 100 !== 0) || v.y % 400 === 0) }),
  () => task(`${given('שלושה משתנים מסוג int בשם a, b ו-c (אורכי צלעות)')} אפשר לבנות משולש אם כל צלע קטנה מסכום שתי האחרות. ${PRN}`, {
    body: 'if (a < b + c && b < a + c && c < a + b)\n    @P("yes");\nelse\n    @P("no");', tests: [{ a: 3, b: 4, c: 5 }, { a: 1, b: 2, c: 3 }, { a: 10, b: 2, c: 3 }], ref: v => yn(v.a < v.b + v.c && v.b < v.a + v.c && v.c < v.a + v.b) }),
  () => task(`${given('שלושה משתנים מסוג int בשם a, b ו-c')} כתבו קטע קוד שמדפיס אותם מהקטן לגדול, באותה שורה עם רווחים.`, {
    body: 'if (a > b) {\n    int t = a; a = b; b = t;\n}\nif (b > c) {\n    int t = b; b = c; c = t;\n}\nif (a > b) {\n    int t = a; a = b; b = t;\n}\n@P(a + " " + b + " " + c);', tests: [{ a: 3, b: 1, c: 2 }, { a: 9, b: 8, c: 7 }, { a: 5, b: 5, c: 1 }], ref: v => [v.a, v.b, v.c].sort((x, y) => x - y).join(' ') }),
  () => task(`${given('שני משתנים מסוג int בשם h ו-m (שעה ודקות)')} כתבו קטע קוד שמדפיס "valid" אם זו שעה חוקית (0 עד 23, ו-0 עד 59), ו-"invalid" אחרת.`, {
    body: 'if (h >= 0 && h <= 23 && m >= 0 && m <= 59)\n    @P("valid");\nelse\n    @P("invalid");', tests: [{ h: 23, m: 59 }, { h: 24, m: 0 }, { h: 10, m: 60 }, { h: -1, m: 5 }], ref: v => (v.h >= 0 && v.h <= 23 && v.m >= 0 && v.m <= 59 ? 'valid' : 'invalid') }),
  () => task(`${given('משתנה n מסוג int, מספר דו-ספרתי')} כתבו קטע קוד שבודק אם שתי הספרות שוות, או שסכומן 10. ${PRN}`, {
    body: 'int a = n / 10, b = n % 10;\nif (a == b || a + b == 10)\n    @P("yes");\nelse\n    @P("no");', tests: [{ n: 77 }, { n: 46 }, { n: 12 }], ref: v => { const a = Math.trunc(v.n / 10), b = v.n % 10; return yn(a === b || a + b === 10); } }),
  () => task(`${given('שני משתנים מסוג int בשם x ו-y (נקודה במישור)')} כתבו קטע קוד שמדפיס את מספר הרביע (1 עד 4), או 0 אם הנקודה על אחד הצירים.`, {
    body: 'if (x == 0 || y == 0)\n    @P(0);\nelse if (x > 0 && y > 0)\n    @P(1);\nelse if (x < 0 && y > 0)\n    @P(2);\nelse if (x < 0)\n    @P(3);\nelse\n    @P(4);', tests: [{ x: 2, y: 3 }, { x: -2, y: 3 }, { x: -1, y: -1 }, { x: 5, y: -4 }, { x: 0, y: 7 }], ref: v => (v.x === 0 || v.y === 0 ? 0 : v.x > 0 && v.y > 0 ? 1 : v.x < 0 && v.y > 0 ? 2 : v.x < 0 ? 3 : 4) }),
  () => task(`${given('שלושה משתנים מסוג int בשם a, b ו-c')} כתבו קטע קוד שמדפיס 3 אם כולם שווים, 2 אם בדיוק שניים שווים, ו-0 אם כולם שונים.`, {
    body: 'if (a == b && b == c)\n    @P(3);\nelse if (a == b || b == c || a == c)\n    @P(2);\nelse\n    @P(0);', tests: [{ a: 1, b: 1, c: 1 }, { a: 1, b: 2, c: 1 }, { a: 1, b: 2, c: 3 }], ref: v => (v.a === v.b && v.b === v.c ? 3 : v.a === v.b || v.b === v.c || v.a === v.c ? 2 : 0) }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שבודק אם n בין 10 ל-99 (כולל) ואינו מתחלק ב-10. ${PRN}`, {
    body: 'if (n >= 10 && n <= 99 && n % 10 != 0)\n    @P("yes");\nelse\n    @P("no");', tests: [{ n: 45 }, { n: 50 }, { n: 100 }, { n: 9 }], ref: v => yn(v.n >= 10 && v.n <= 99 && v.n % 10 !== 0) }),
]);

// ---------- ח': בסיסי ספירה (עם לולאת for) ----------
W.base8 = r => rotate(6, r, [
  () => task(`${given('משתנה n מסוג int, מספר בין 0 ל-255')} כתבו קטע קוד עם לולאה שמדפיס את n בבסיס 2, בדיוק ב-8 ספרות.`, {
    body: 'for (int p = 128; p >= 1; p /= 2)\n    @W(n / p % 2);\n@P();', tests: [{ n: 5 }, { n: 255 }, { n: 128 }, { n: 0 }], ref: v => v.n.toString(2).padStart(8, '0') }),
  () => task(`${given('משתנה b מסוג int שמכיל מספר בינארי של עד 8 ספרות (למשל 1101)')} כתבו קטע קוד עם לולאה שמדפיס את הערך שלו בבסיס 10.`, {
    body: 'int value = 0, p = 1;\nfor (int i = 0; i < 8; i++) {\n    value += b % 10 * p;\n    b /= 10;\n    p *= 2;\n}\n@P(value);', tests: [{ b: 1101 }, { b: 11111111 }, { b: 10000000 }, { b: 0 }], ref: v => parseInt(String(v.b), 2) }),
  () => task(`${given('משתנה n מסוג int, מספר בין 0 ל-255')} כתבו קטע קוד שמדפיס את n בבסיס 16, בדיוק בשתי ספרות (למשל 171 ← AB).`, {
    body: '@STR digits = "0123456789ABCDEF";\n@W(@CH(digits, n / 16));\n@P(@CH(digits, n % 16));', tests: [{ n: 171 }, { n: 15 }, { n: 255 }], ref: v => v.n.toString(16).toUpperCase().padStart(2, '0') }),
  () => task(`${given('משתנה n מסוג int, מספר בין 0 ל-511')} כתבו קטע קוד שמדפיס את n בבסיס 8, בדיוק ב-3 ספרות.`, {
    body: '@W(n / 64);\n@W(n / 8 % 8);\n@P(n % 8);', tests: [{ n: 100 }, { n: 7 }, { n: 511 }], ref: v => v.n.toString(8).padStart(3, '0') }),
  () => task(`${given('משתנה n מסוג int, מספר בין 0 ל-255')} כתבו קטע קוד עם לולאה שמדפיס כמה ספרות 1 יש ב-n בבסיס 2.`, {
    body: 'int ones = 0;\nfor (int i = 0; i < 8; i++) {\n    ones += n % 2;\n    n /= 2;\n}\n@P(ones);', tests: [{ n: 255 }, { n: 5 }, { n: 0 }, { n: 128 }], ref: v => [...v.n.toString(2)].filter(c => c === '1').length }),
  () => task(`${given('משתנה n מסוג int, מספר בין 1 ל-255')} כתבו קטע קוד עם לולאה שמדפיס את המיקום (מימין, החל מ-0) של הספרה 1 השמאלית ביותר של n בבסיס 2.`, {
    body: 'int count = 0;\nfor (int p = 1; p <= n; p *= 2)\n    count++;\n@P(count - 1);', tests: [{ n: 1 }, { n: 200 }, { n: 7 }], ref: v => v.n.toString(2).length - 1 }),
]);

// ---------- ח': לולאת for ----------
W.for8 = r => rotate(8, r, [
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס את המספרים מ-1 עד n באותה שורה, עם רווח ביניהם.`, {
    body: 'for (int i = 1; i <= n; i++)\n    @W(i + " ");\n@P();', tests: [{ n: 5 }, { n: 1 }], ref: v => Array.from({ length: v.n }, (_, i) => i + 1).join(' ') }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס את סכום המספרים מ-1 עד n.`, {
    body: 'int s = 0;\nfor (int i = 1; i <= n; i++)\n    s += i;\n@P(s);', tests: [{ n: 10 }, { n: 1 }, { n: 0 }], ref: v => (v.n * (v.n + 1)) / 2 }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס את כל הכפולות של 7 שאינן גדולות מ-n, באותה שורה.`, {
    body: 'for (int i = 7; i <= n; i += 7)\n    @W(i + " ");\n@P();', tests: [{ n: 30 }, { n: 7 }, { n: 6 }], ref: v => { const o = []; for (let i = 7; i <= v.n; i += 7) o.push(i); return o.join(' '); } }),
  () => task(`${given('משתנה n מסוג int (בין 0 ל-10)')} כתבו קטע קוד שמדפיס את n עצרת (1·2·...·n).`, {
    body: 'int f = 1;\nfor (int i = 2; i <= n; i++)\n    f *= i;\n@P(f);', tests: [{ n: 5 }, { n: 0 }, { n: 10 }], ref: v => { let f = 1; for (let i = 2; i <= v.n; i++) f *= i; return f; } }),
  () => task(`${given('משתנה n מסוג int, חיובי')} כתבו קטע קוד שמדפיס כמה מחלקים יש ל-n.`, {
    body: 'int count = 0;\nfor (int i = 1; i <= n; i++)\n    if (n % i == 0)\n        count++;\n@P(count);', tests: [{ n: 12 }, { n: 7 }, { n: 1 }], ref: v => { let c = 0; for (let i = 1; i <= v.n; i++) if (v.n % i === 0) c++; return c; } }),
  () => task(`${given('שני משתנים מסוג int בשם a ו-b (a ≤ b)')} כתבו קטע קוד שמדפיס את סכום המספרים הזוגיים מ-a עד b (כולל).`, {
    body: 'int s = 0;\nfor (int i = a; i <= b; i++)\n    if (i % 2 == 0)\n        s += i;\n@P(s);', tests: [{ a: 1, b: 10 }, { a: 4, b: 4 }, { a: 3, b: 3 }], ref: v => { let s = 0; for (let i = v.a; i <= v.b; i++) if (i % 2 === 0) s += i; return s; } }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס את המספרים מ-n עד 1 בסדר יורד, באותה שורה.`, {
    body: 'for (int i = n; i >= 1; i--)\n    @W(i + " ");\n@P();', tests: [{ n: 5 }, { n: 2 }], ref: v => Array.from({ length: v.n }, (_, i) => v.n - i).join(' ') }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס את כל הריבועים (1, 4, 9, ...) שאינם גדולים מ-n, באותה שורה.`, {
    body: 'for (int i = 1; i * i <= n; i++)\n    @W(i * i + " ");\n@P();', tests: [{ n: 50 }, { n: 1 }, { n: 16 }], ref: v => { const o = []; for (let i = 1; i * i <= v.n; i++) o.push(i * i); return o.join(' '); } }),
]);

// ---------- ט': לולאת while ----------
W.while9 = r => rotate(8, r, [
  () => task(`${given('משתנה n מסוג int, חיובי')} כתבו קטע קוד עם לולאת while שמדפיס את סכום הספרות של n.`, {
    body: 'int s = 0;\nwhile (n > 0) {\n    s += n % 10;\n    n /= 10;\n}\n@P(s);', tests: [{ n: 9876 }, { n: 5 }, { n: 1001 }], ref: v => sum(digits(v.n)) }),
  () => task(`${given('משתנה n מסוג int, חיובי')} כתבו קטע קוד שמדפיס כמה ספרות יש ב-n.`, {
    body: 'int count = 0;\nwhile (n > 0) {\n    count++;\n    n /= 10;\n}\n@P(count);', tests: [{ n: 12345 }, { n: 7 }, { n: 1000 }], ref: v => String(v.n).length }),
  () => task(`${given('משתנה n מסוג int, חיובי')} כתבו קטע קוד שמדפיס את המספר שמתקבל מהספרות של n בסדר הפוך.`, {
    body: 'int rev = 0;\nwhile (n > 0) {\n    rev = rev * 10 + n % 10;\n    n /= 10;\n}\n@P(rev);', tests: [{ n: 1234 }, { n: 120 }, { n: 9 }], ref: v => Number([...String(v.n)].reverse().join('')) }),
  () => task(`${given('משתנה n מסוג int, חיובי')} כתבו קטע קוד שבודק אם n פלינדרום (נקרא אותו דבר משני הכיוונים, למשל 1221). ${PRN}`, {
    body: 'int x = n, rev = 0;\nwhile (x > 0) {\n    rev = rev * 10 + x % 10;\n    x /= 10;\n}\nif (rev == n)\n    @P("yes");\nelse\n    @P("no");', tests: [{ n: 1221 }, { n: 123 }, { n: 7 }, { n: 10 }], ref: v => yn(String(v.n) === [...String(v.n)].reverse().join('')) }),
  () => task(`${given('שני משתנים מסוג int בשם a ו-b, חיוביים')} כתבו קטע קוד שמדפיס את המחלק המשותף הגדול ביותר שלהם (אלגוריתם אוקלידס).`, {
    body: 'while (b != 0) {\n    int t = a % b;\n    a = b;\n    b = t;\n}\n@P(a);', tests: [{ a: 48, b: 18 }, { a: 7, b: 13 }, { a: 20, b: 5 }], ref: v => { let a = v.a, b = v.b; while (b) [a, b] = [b, a % b]; return a; } }),
  () => task(`${given('משתנה n מסוג int, חיובי')} כתבו קטע קוד שמדפיס את הספרה הגדולה ביותר ב-n.`, {
    body: 'int max = 0;\nwhile (n > 0) {\n    if (n % 10 > max)\n        max = n % 10;\n    n /= 10;\n}\n@P(max);', tests: [{ n: 3917 }, { n: 5 }, { n: 1000 }], ref: v => Math.max(...digits(v.n)) }),
  () => task(`${given('משתנה n מסוג int, חיובי')} כתבו קטע קוד שמדפיס כמה פעמים אפשר לחלק את n ב-2 עד שהוא נהיה אי-זוגי.`, {
    body: 'int count = 0;\nwhile (n % 2 == 0) {\n    n /= 2;\n    count++;\n}\n@P(count);', tests: [{ n: 40 }, { n: 7 }, { n: 64 }], ref: v => { let n = v.n, c = 0; while (n % 2 === 0) { n /= 2; c++; } return c; } }),
  () => task(`${given('משתנה n מסוג int, חיובי')} כתבו קטע קוד שמדפיס את החזקה הקטנה ביותר של 2 שאינה קטנה מ-n.`, {
    body: 'int p = 1;\nwhile (p < n)\n    p *= 2;\n@P(p);', tests: [{ n: 5 }, { n: 16 }, { n: 1 }, { n: 100 }], ref: v => { let p = 1; while (p < v.n) p *= 2; return p; } }),
]);

// ---------- ט': לולאות מקוננות ----------
W.nested9 = r => rotate(7, r, [
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס משולש של כוכביות: בשורה הראשונה כוכבית אחת, בשנייה שתיים, וכך עד n.`, {
    body: 'for (int i = 1; i <= n; i++) {\n    for (int j = 1; j <= i; j++)\n        @W("*");\n    @P();\n}', tests: [{ n: 4 }, { n: 1 }], ref: v => Array.from({ length: v.n }, (_, i) => '*'.repeat(i + 1)).join('\n') }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס את לוח הכפל בגודל n על n: בכל שורה i את המכפלות i·1 עד i·n עם רווחים.`, {
    body: 'for (int i = 1; i <= n; i++) {\n    for (int j = 1; j <= n; j++)\n        @W(i * j + " ");\n    @P();\n}', tests: [{ n: 3 }, { n: 1 }], ref: v => Array.from({ length: v.n }, (_, i) => Array.from({ length: v.n }, (_, j) => (i + 1) * (j + 1)).join(' ')).join('\n') }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס את כל המספרים הראשוניים עד n, באותה שורה.`, {
    body: 'for (int i = 2; i <= n; i++) {\n    int div = 0;\n    for (int d = 2; d * d <= i; d++)\n        if (i % d == 0)\n            div++;\n    if (div == 0)\n        @W(i + " ");\n}\n@P();', tests: [{ n: 20 }, { n: 2 }, { n: 1 }], ref: v => { const o = []; for (let i = 2; i <= v.n; i++) { let p = true; for (let d = 2; d * d <= i; d++) if (i % d === 0) p = false; if (p) o.push(i); } return o.join(' '); } }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס n שורות: בשורה i את המספרים מ-1 עד i עם רווחים.`, {
    body: 'for (int i = 1; i <= n; i++) {\n    for (int j = 1; j <= i; j++)\n        @W(j + " ");\n    @P();\n}', tests: [{ n: 4 }], ref: v => Array.from({ length: v.n }, (_, i) => Array.from({ length: i + 1 }, (_, j) => j + 1).join(' ')).join('\n') }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס כמה זוגות i < j יש, כש-i ו-j בין 1 ל-n, וסכומם זוגי.`, {
    body: 'int count = 0;\nfor (int i = 1; i <= n; i++)\n    for (int j = i + 1; j <= n; j++)\n        if ((i + j) % 2 == 0)\n            count++;\n@P(count);', tests: [{ n: 5 }, { n: 2 }, { n: 10 }], ref: v => { let c = 0; for (let i = 1; i <= v.n; i++) for (let j = i + 1; j <= v.n; j++) if ((i + j) % 2 === 0) c++; return c; } }),
  () => task(`${given('משתנה n מסוג int')} כתבו קטע קוד שמדפיס n שורות: בשורה i את הספרה i, i פעמים (למשל 1, 22, 333).`, {
    body: 'for (int i = 1; i <= n; i++) {\n    for (int j = 0; j < i; j++)\n        @W(i);\n    @P();\n}', tests: [{ n: 4 }], ref: v => Array.from({ length: v.n }, (_, i) => String(i + 1).repeat(i + 1)).join('\n') }),
  () => task(`${given('משתנה n מסוג int')} מספר מושלם שווה לסכום המחלקים שלו שקטנים ממנו (למשל 6 = 1 + 2 + 3). כתבו קטע קוד שמדפיס את כל המספרים המושלמים עד n.`, {
    body: 'for (int i = 2; i <= n; i++) {\n    int s = 0;\n    for (int d = 1; d < i; d++)\n        if (i % d == 0)\n            s += d;\n    if (s == i)\n        @W(i + " ");\n}\n@P();', tests: [{ n: 500 }, { n: 10 }], ref: v => { const o = []; for (let i = 2; i <= v.n; i++) { let s = 0; for (let d = 1; d < i; d++) if (i % d === 0) s += d; if (s === i) o.push(i); } return o.join(' '); } }),
]);

// ---------- י': מערכים (כתיבת פעולות) ----------
const A1 = [3, 8, 1, 9, 4], A2 = [5], A3 = [2, 2, 7, 7, 1, 6], A4 = [-3, -8, -1];
W.arrays10 = r => rotate(8, r, [
  () => task('כתבו פעולה שמקבלת מערך של מספרים שלמים ומחזירה את סכום האיברים שלו.', {
    sig: 'public static int @FN(sumArray)(int[] a)', decl: 'public static int @FN(sumArray)(int[] a) {\n    int s = 0;\n    for (int i = 0; i < @LEN(a); i++)\n        s += a[i];\n    return s;\n}', call: '@P(@FN(sumArray)(a));', tests: [{ a: A1 }, { a: A2 }, { a: A4 }], ref: v => sum(v.a) }),
  () => task('כתבו פעולה שמקבלת מערך לא ריק ומחזירה את האיבר הגדול ביותר בו.', {
    sig: 'public static int @FN(maxValue)(int[] a)', decl: 'public static int @FN(maxValue)(int[] a) {\n    int max = a[0];\n    for (int i = 1; i < @LEN(a); i++)\n        if (a[i] > max)\n            max = a[i];\n    return max;\n}', call: '@P(@FN(maxValue)(a));', tests: [{ a: A1 }, { a: A2 }, { a: A4 }], ref: v => Math.max(...v.a) }),
  () => task('כתבו פעולה שמקבלת מערך ומחזירה כמה איברים זוגיים יש בו.', {
    sig: 'public static int @FN(countEven)(int[] a)', decl: 'public static int @FN(countEven)(int[] a) {\n    int count = 0;\n    @EACH(int x, a)\n        if (x % 2 == 0)\n            count++;\n    return count;\n}', call: '@P(@FN(countEven)(a));', tests: [{ a: A1 }, { a: A3 }, { a: A2 }], ref: v => v.a.filter(x => x % 2 === 0).length }),
  () => task('כתבו פעולה שמקבלת מערך ומספר x, ומחזירה את המקום הראשון של x במערך, או -1 אם הוא לא נמצא.', {
    sig: 'public static int @FN(find)(int[] a, int x)', decl: 'public static int @FN(find)(int[] a, int x) {\n    for (int i = 0; i < @LEN(a); i++)\n        if (a[i] == x)\n            return i;\n    return -1;\n}', call: '@P(@FN(find)(a, x));', tests: [{ a: A1, x: 9 }, { a: A3, x: 7 }, { a: A1, x: 5 }], ref: v => v.a.indexOf(v.x) }),
  () => task(`כתבו פעולה שבודקת אם המערך ממוין מהקטן לגדול. ${RET_YN}`, {
    sig: 'public static @BOOL @FN(isSorted)(int[] a)', decl: 'public static @BOOL @FN(isSorted)(int[] a) {\n    for (int i = 1; i < @LEN(a); i++)\n        if (a[i] < a[i - 1])\n            return false;\n    return true;\n}', call: callYN('@FN(isSorted)(a)'), tests: [{ a: [1, 3, 3, 8] }, { a: A1 }, { a: A2 }], ref: v => yn(v.a.every((x, i) => i === 0 || x >= v.a[i - 1])) }),
  () => task('כתבו פעולה שמקבלת מערך ומחזירה מערך חדש עם אותם איברים בסדר הפוך.', {
    sig: 'public static int[] @FN(reversed)(int[] a)', decl: 'public static int[] @FN(reversed)(int[] a) {\n    int n = @LEN(a);\n    int[] b = new int[n];\n    for (int i = 0; i < n; i++)\n        b[i] = a[n - 1 - i];\n    return b;\n}', call: 'int[] res = @FN(reversed)(a);\n@EACH(int x, res)\n    @W(x + " ");\n@P();', tests: [{ a: A1 }, { a: A2 }], ref: v => v.a.slice().reverse().join(' ') }),
  () => task('כתבו פעולה שמקבלת מערך ומחזירה כמה איברים גדולים מהממוצע של המערך (השוו בלי לחלק, כדי לא לאבד שארית).', {
    sig: 'public static int @FN(aboveAverage)(int[] a)', decl: 'public static int @FN(aboveAverage)(int[] a) {\n    int s = 0;\n    @EACH(int x, a)\n        s += x;\n    int count = 0;\n    @EACH(int x, a)\n        if (x * @LEN(a) > s)\n            count++;\n    return count;\n}', call: '@P(@FN(aboveAverage)(a));', tests: [{ a: A1 }, { a: A3 }, { a: A2 }], ref: v => v.a.filter(x => x * v.a.length > sum(v.a)).length }),
  () => task('כתבו פעולה שמקבלת מערך עם לפחות שני ערכים שונים, ומחזירה את הערך השני בגודלו (הגדול ביותר שקטן מהמקסימום).', {
    sig: 'public static int @FN(secondMax)(int[] a)', decl: 'public static int @FN(secondMax)(int[] a) {\n    int max = a[0];\n    @EACH(int x, a)\n        if (x > max)\n            max = x;\n    int second = 0;\n    @BOOL found = false;\n    @EACH(int x, a)\n        if (x < max && (!found || x > second)) {\n            second = x;\n            found = true;\n        }\n    return second;\n}', call: '@P(@FN(secondMax)(a));', tests: [{ a: A1 }, { a: A3 }, { a: A4 }], ref: v => { const m = Math.max(...v.a); return Math.max(...v.a.filter(x => x < m)); } }),
]);

// ---------- י': מחרוזות ----------
W.strings10 = r => rotate(8, r, [
  () => task('כתבו פעולה שמקבלת מחרוזת ותו, ומחזירה כמה פעמים התו מופיע במחרוזת.', {
    sig: 'public static int @FN(countChar)(@STR s, char c)', decl: 'public static int @FN(countChar)(@STR s, char c) {\n    int count = 0;\n    for (int i = 0; i < @SLEN(s); i++)\n        if (@CH(s, i) == c)\n            count++;\n    return count;\n}', call: '@P(@FN(countChar)(s, c));', tests: [{ s: 'banana', c: { ch: 'a' } }, { s: 'hello', c: { ch: 'z' } }], ref: v => [...v.s].filter(x => x === v.c.ch).length }),
  () => task('כתבו פעולה שמקבלת מחרוזת ומחזירה אותה הפוכה.', {
    sig: 'public static @STR @FN(reverse)(@STR s)', decl: 'public static @STR @FN(reverse)(@STR s) {\n    @STR r = "";\n    for (int i = @SLEN(s) - 1; i >= 0; i--)\n        r += @CH(s, i);\n    return r;\n}', call: '@P(@FN(reverse)(s));', tests: [{ s: 'computer' }, { s: 'a' }, { s: 'ab' }], ref: v => [...v.s].reverse().join('') }),
  () => task(`כתבו פעולה שבודקת אם מחרוזת היא פלינדרום (נקראת אותו דבר משני הכיוונים). ${RET_YN}`, {
    sig: 'public static @BOOL @FN(isPalindrome)(@STR s)', decl: 'public static @BOOL @FN(isPalindrome)(@STR s) {\n    int i = 0, j = @SLEN(s) - 1;\n    while (i < j) {\n        if (@CH(s, i) != @CH(s, j))\n            return false;\n        i++;\n        j--;\n    }\n    return true;\n}', call: callYN('@FN(isPalindrome)(s)'), tests: [{ s: 'level' }, { s: 'table' }, { s: 'x' }, { s: 'abba' }], ref: v => yn(v.s === [...v.s].reverse().join('')) }),
  () => task('כתבו פעולה שמחזירה כמה תנועות (a, e, i, o, u) יש במחרוזת של אותיות קטנות.', {
    sig: 'public static int @FN(vowels)(@STR s)', decl: 'public static int @FN(vowels)(@STR s) {\n    int count = 0;\n    for (int i = 0; i < @SLEN(s); i++)\n        if (@IDX("aeiou", @CH(s, i)) >= 0)\n            count++;\n    return count;\n}', call: '@P(@FN(vowels)(s));', tests: [{ s: 'education' }, { s: 'rhythm' }], ref: v => [...v.s].filter(c => 'aeiou'.includes(c)).length }),
  () => task('כתבו פעולה שמקבלת מחרוזת ותו, ומחזירה מחרוזת חדשה בלי המופעים של התו.', {
    sig: 'public static @STR @FN(removeChar)(@STR s, char c)', decl: 'public static @STR @FN(removeChar)(@STR s, char c) {\n    @STR r = "";\n    for (int i = 0; i < @SLEN(s); i++)\n        if (@CH(s, i) != c)\n            r += @CH(s, i);\n    return r;\n}', call: '@P(@FN(removeChar)(s, c));', tests: [{ s: 'mississippi', c: { ch: 's' } }, { s: 'abc', c: { ch: 'x' } }], ref: v => [...v.s].filter(x => x !== v.c.ch).join('') }),
  () => task('כתבו פעולה שמקבלת משפט לא ריק (מילים מופרדות ברווח אחד, בלי רווחים בקצוות) ומחזירה כמה מילים יש בו.', {
    sig: 'public static int @FN(countWords)(@STR s)', decl: "public static int @FN(countWords)(@STR s) {\n    int count = 1;\n    for (int i = 0; i < @SLEN(s); i++)\n        if (@CH(s, i) == ' ')\n            count++;\n    return count;\n}", call: '@P(@FN(countWords)(s));', tests: [{ s: 'i like to code' }, { s: 'hello' }], ref: v => v.s.split(' ').length }),
  () => task('כתבו פעולה שמחזירה את המחרוזת כשהאות הראשונה שלה גדולה (למשל java ← Java). המחרוזת לא ריקה.', {
    sig: 'public static @STR @FN(capitalize)(@STR s)', decl: 'public static @STR @FN(capitalize)(@STR s) {\n    return @UP(@SUB(s, 0, 1)) + @SUB1(s, 1);\n}', call: '@P(@FN(capitalize)(s));', tests: [{ s: 'java' }, { s: 'x' }], ref: v => v.s[0].toUpperCase() + v.s.slice(1) }),
  () => task('כתבו פעולה שמחזירה מחרוזת שבנויה מהתווים במקומות הזוגיים (0, 2, 4, ...) של המחרוזת שהתקבלה.', {
    sig: 'public static @STR @FN(evenChars)(@STR s)', decl: 'public static @STR @FN(evenChars)(@STR s) {\n    @STR r = "";\n    for (int i = 0; i < @SLEN(s); i += 2)\n        r += @CH(s, i);\n    return r;\n}', call: '@P(@FN(evenChars)(s));', tests: [{ s: 'abcdefg' }, { s: 'a' }], ref: v => [...v.s].filter((c, i) => i % 2 === 0).join('') }),
]);

// ---------- י': פעולות ----------
W.methods10 = r => rotate(8, r, [
  () => task(`כתבו פעולה שבודקת אם מספר הוא ראשוני. ${RET_YN}`, {
    sig: 'public static @BOOL @FN(isPrime)(int n)', decl: 'public static @BOOL @FN(isPrime)(int n) {\n    if (n < 2)\n        return false;\n    for (int d = 2; d * d <= n; d++)\n        if (n % d == 0)\n            return false;\n    return true;\n}', call: callYN('@FN(isPrime)(n)'), tests: [{ n: 17 }, { n: 1 }, { n: 49 }, { n: 2 }], ref: v => { if (v.n < 2) return 'no'; for (let d = 2; d * d <= v.n; d++) if (v.n % d === 0) return 'no'; return 'yes'; } }),
  () => task('כתבו פעולה שמקבלת שלושה מספרים ומחזירה את הגדול מביניהם.', {
    sig: 'public static int @FN(max3)(int a, int b, int c)', decl: 'public static int @FN(max3)(int a, int b, int c) {\n    int m = a;\n    if (b > m)\n        m = b;\n    if (c > m)\n        m = c;\n    return m;\n}', call: '@P(@FN(max3)(a, b, c));', tests: [{ a: 4, b: 9, c: 2 }, { a: -1, b: -7, c: -3 }], ref: v => Math.max(v.a, v.b, v.c) }),
  () => task('כתבו פעולה שמחזירה את סכום הספרות של מספר חיובי.', {
    sig: 'public static int @FN(digitSum)(int n)', decl: 'public static int @FN(digitSum)(int n) {\n    int s = 0;\n    while (n > 0) {\n        s += n % 10;\n        n /= 10;\n    }\n    return s;\n}', call: '@P(@FN(digitSum)(n));', tests: [{ n: 4096 }, { n: 7 }], ref: v => sum(digits(v.n)) }),
  () => task('כתבו פעולה שמחזירה את b בחזקת e (e אי-שלילי), בעזרת לולאה.', {
    sig: 'public static int @FN(power)(int b, int e)', decl: 'public static int @FN(power)(int b, int e) {\n    int p = 1;\n    for (int i = 0; i < e; i++)\n        p *= b;\n    return p;\n}', call: '@P(@FN(power)(b, e));', tests: [{ b: 2, e: 10 }, { b: 5, e: 0 }, { b: -3, e: 3 }], ref: v => v.b ** v.e }),
  () => task('כתבו פעולה שמקבלת מספר חיובי n וספרה d, ומחזירה כמה פעמים d מופיעה ב-n.', {
    sig: 'public static int @FN(countDigit)(int n, int d)', decl: 'public static int @FN(countDigit)(int n, int d) {\n    int count = 0;\n    while (n > 0) {\n        if (n % 10 == d)\n            count++;\n        n /= 10;\n    }\n    return count;\n}', call: '@P(@FN(countDigit)(n, d));', tests: [{ n: 1231, d: 1 }, { n: 999, d: 9 }, { n: 50, d: 7 }], ref: v => digits(v.n).filter(x => x === v.d).length }),
  () => task('כתבו פעולה שמחזירה את הכפולה המשותפת הקטנה ביותר של שני מספרים חיוביים.', {
    sig: 'public static int @FN(lcm)(int a, int b)', decl: 'public static int @FN(lcm)(int a, int b) {\n    int m = a;\n    while (m % b != 0)\n        m += a;\n    return m;\n}', call: '@P(@FN(lcm)(a, b));', tests: [{ a: 4, b: 6 }, { a: 7, b: 3 }, { a: 5, b: 5 }], ref: v => { let m = v.a; while (m % v.b !== 0) m += v.a; return m; } }),
  () => task(`כתבו פעולה שבודקת אם מספר מושלם (שווה לסכום המחלקים שלו שקטנים ממנו). ${RET_YN}`, {
    sig: 'public static @BOOL @FN(isPerfect)(int n)', decl: 'public static @BOOL @FN(isPerfect)(int n) {\n    int s = 0;\n    for (int d = 1; d < n; d++)\n        if (n % d == 0)\n            s += d;\n    return n > 1 && s == n;\n}', call: callYN('@FN(isPerfect)(n)'), tests: [{ n: 28 }, { n: 12 }, { n: 6 }, { n: 1 }], ref: v => { let s = 0; for (let d = 1; d < v.n; d++) if (v.n % d === 0) s += d; return yn(v.n > 1 && s === v.n); } }),
  () => task('כתבו פעולה שמחזירה את סכום המספרים מ-a עד b (כולל). אם a גדול מ-b, הפעולה מחזירה 0.', {
    sig: 'public static int @FN(rangeSum)(int a, int b)', decl: 'public static int @FN(rangeSum)(int a, int b) {\n    int s = 0;\n    for (int i = a; i <= b; i++)\n        s += i;\n    return s;\n}', call: '@P(@FN(rangeSum)(a, b));', tests: [{ a: 3, b: 7 }, { a: 5, b: 5 }, { a: 9, b: 2 }], ref: v => { let s = 0; for (let i = v.a; i <= v.b; i++) s += i; return s; } }),
]);

// ---------- י"א: מערך דו-ממדי ----------
const M1 = [[1, 2, 3], [4, 5, 6], [7, 8, 9]], M2 = [[3, -1, 4, 1], [5, 9, 2, 6]], M3 = [[1, 2, 3], [2, 5, 4], [3, 4, 6]];
W.grid11 = r => rotate(7, r, [
  () => task('כתבו פעולה שמחזירה את סכום כל האיברים במערך דו-ממדי.', {
    sig: 'public static int @FN(total)(@T2 m)', decl: 'public static int @FN(total)(@T2 m) {\n    int s = 0;\n    for (int i = 0; i < @ROWS(m); i++)\n        for (int j = 0; j < @COLS(m); j++)\n            s += @AT(m, i, j);\n    return s;\n}', call: '@P(@FN(total)(m));', tests: [{ m: M1 }, { m: M2 }], ref: v => sum(v.m.flat()) }),
  () => task('כתבו פעולה שמקבלת מערך דו-ממדי ומספר שורה, ומחזירה את סכום השורה.', {
    sig: 'public static int @FN(rowSum)(@T2 m, int row)', decl: 'public static int @FN(rowSum)(@T2 m, int row) {\n    int s = 0;\n    for (int j = 0; j < @COLS(m); j++)\n        s += @AT(m, row, j);\n    return s;\n}', call: '@P(@FN(rowSum)(m, row));', tests: [{ m: M1, row: 2 }, { m: M2, row: 0 }], ref: v => sum(v.m[v.row]) }),
  () => task('כתבו פעולה שמחזירה את האיבר הגדול ביותר במערך דו-ממדי.', {
    sig: 'public static int @FN(maxCell)(@T2 m)', decl: 'public static int @FN(maxCell)(@T2 m) {\n    int max = @AT(m, 0, 0);\n    for (int i = 0; i < @ROWS(m); i++)\n        for (int j = 0; j < @COLS(m); j++)\n            if (@AT(m, i, j) > max)\n                max = @AT(m, i, j);\n    return max;\n}', call: '@P(@FN(maxCell)(m));', tests: [{ m: M1 }, { m: M2 }], ref: v => Math.max(...v.m.flat()) }),
  () => task('כתבו פעולה שמקבלת מערך ריבועי ומחזירה את סכום האלכסון הראשי.', {
    sig: 'public static int @FN(diagonal)(@T2 m)', decl: 'public static int @FN(diagonal)(@T2 m) {\n    int s = 0;\n    for (int i = 0; i < @ROWS(m); i++)\n        s += @AT(m, i, i);\n    return s;\n}', call: '@P(@FN(diagonal)(m));', tests: [{ m: M1 }, { m: M3 }], ref: v => v.m.reduce((s, row, i) => s + row[i], 0) }),
  () => task('כתבו פעולה שמחזירה כמה שורות במערך יש בהן רק מספרים חיוביים.', {
    sig: 'public static int @FN(positiveRows)(@T2 m)', decl: 'public static int @FN(positiveRows)(@T2 m) {\n    int count = 0;\n    for (int i = 0; i < @ROWS(m); i++) {\n        @BOOL ok = true;\n        for (int j = 0; j < @COLS(m); j++)\n            if (@AT(m, i, j) <= 0)\n                ok = false;\n        if (ok)\n            count++;\n    }\n    return count;\n}', call: '@P(@FN(positiveRows)(m));', tests: [{ m: M1 }, { m: M2 }], ref: v => v.m.filter(row => row.every(x => x > 0)).length }),
  () => task(`כתבו פעולה שבודקת אם מערך ריבועי סימטרי (האיבר בשורה i ועמודה j שווה לאיבר בשורה j ועמודה i). ${RET_YN}`, {
    sig: 'public static @BOOL @FN(isSymmetric)(@T2 m)', decl: 'public static @BOOL @FN(isSymmetric)(@T2 m) {\n    for (int i = 0; i < @ROWS(m); i++)\n        for (int j = 0; j < i; j++)\n            if (@AT(m, i, j) != @AT(m, j, i))\n                return false;\n    return true;\n}', call: callYN('@FN(isSymmetric)(m)'), tests: [{ m: M3 }, { m: M1 }], ref: v => yn(v.m.every((row, i) => row.every((x, j) => x === v.m[j][i]))) }),
  () => task('כתבו פעולה שמחזירה את מספר העמודה שסכומה הגדול ביותר (אם יש כמה, את הראשונה).', {
    sig: 'public static int @FN(bestColumn)(@T2 m)', decl: 'public static int @FN(bestColumn)(@T2 m) {\n    int best = 0, bestSum = 0;\n    for (int j = 0; j < @COLS(m); j++) {\n        int s = 0;\n        for (int i = 0; i < @ROWS(m); i++)\n            s += @AT(m, i, j);\n        if (j == 0 || s > bestSum) {\n            best = j;\n            bestSum = s;\n        }\n    }\n    return best;\n}', call: '@P(@FN(bestColumn)(m));', tests: [{ m: M1 }, { m: M2 }], ref: v => { const sums = v.m[0].map((_, j) => sum(v.m.map(row => row[j]))); return sums.indexOf(Math.max(...sums)); } }),
]);

// ---------- י"א: רקורסיה ----------
W.rec11 = r => rotate(8, r, [
  () => task('כתבו פעולה רקורסיבית שמחזירה n עצרת.', {
    sig: 'public static int @FN(factorial)(int n)', decl: 'public static int @FN(factorial)(int n) {\n    if (n <= 1)\n        return 1;\n    return n * @FN(factorial)(n - 1);\n}', call: '@P(@FN(factorial)(n));', tests: [{ n: 5 }, { n: 0 }, { n: 10 }], ref: v => { let f = 1; for (let i = 2; i <= v.n; i++) f *= i; return f; } }),
  () => task('כתבו פעולה רקורסיבית שמחזירה את סכום הספרות של מספר אי-שלילי.', {
    sig: 'public static int @FN(digitSum)(int n)', decl: 'public static int @FN(digitSum)(int n) {\n    if (n == 0)\n        return 0;\n    return n % 10 + @FN(digitSum)(n / 10);\n}', call: '@P(@FN(digitSum)(n));', tests: [{ n: 12345 }, { n: 0 }, { n: 909 }], ref: v => sum(digits(v.n)) }),
  () => task('כתבו פעולה רקורסיבית שמחזירה b בחזקת e (e אי-שלילי).', {
    sig: 'public static int @FN(power)(int b, int e)', decl: 'public static int @FN(power)(int b, int e) {\n    if (e == 0)\n        return 1;\n    return b * @FN(power)(b, e - 1);\n}', call: '@P(@FN(power)(b, e));', tests: [{ b: 3, e: 4 }, { b: 7, e: 0 }, { b: 2, e: 10 }], ref: v => v.b ** v.e }),
  () => task('כתבו פעולה רקורסיבית שמחזירה כמה ספרות יש במספר חיובי.', {
    sig: 'public static int @FN(countDigits)(int n)', decl: 'public static int @FN(countDigits)(int n) {\n    if (n < 10)\n        return 1;\n    return 1 + @FN(countDigits)(n / 10);\n}', call: '@P(@FN(countDigits)(n));', tests: [{ n: 98765 }, { n: 3 }, { n: 10 }], ref: v => String(v.n).length }),
  () => task('כתבו פעולה רקורסיבית שמחזירה את סכום המספרים מ-1 עד n.', {
    sig: 'public static int @FN(sumTo)(int n)', decl: 'public static int @FN(sumTo)(int n) {\n    if (n <= 0)\n        return 0;\n    return n + @FN(sumTo)(n - 1);\n}', call: '@P(@FN(sumTo)(n));', tests: [{ n: 10 }, { n: 1 }, { n: 0 }], ref: v => (v.n * (v.n + 1)) / 2 }),
  () => task('כתבו פעולה רקורסיבית שמדפיסה את המספרים מ-n עד 1 באותה שורה, עם רווח אחרי כל מספר.', {
    sig: 'public static void @FN(countdown)(int n)', decl: 'public static void @FN(countdown)(int n) {\n    if (n == 0)\n        return;\n    @W(n + " ");\n    @FN(countdown)(n - 1);\n}', call: '@FN(countdown)(n);\n@P();', tests: [{ n: 5 }, { n: 1 }], ref: v => Array.from({ length: v.n }, (_, i) => v.n - i).join(' ') }),
  () => task('כתבו פעולה רקורסיבית שמחזירה את המחלק המשותף הגדול ביותר של שני מספרים חיוביים.', {
    sig: 'public static int @FN(gcd)(int a, int b)', decl: 'public static int @FN(gcd)(int a, int b) {\n    if (b == 0)\n        return a;\n    return @FN(gcd)(b, a % b);\n}', call: '@P(@FN(gcd)(a, b));', tests: [{ a: 84, b: 36 }, { a: 17, b: 5 }], ref: v => { let a = v.a, b = v.b; while (b) [a, b] = [b, a % b]; return a; } }),
  () => task('כתבו פעולה רקורסיבית שמחזירה a·b (b אי-שלילי) בעזרת חיבור בלבד.', {
    sig: 'public static int @FN(multiply)(int a, int b)', decl: 'public static int @FN(multiply)(int a, int b) {\n    if (b == 0)\n        return 0;\n    return a + @FN(multiply)(a, b - 1);\n}', call: '@P(@FN(multiply)(a, b));', tests: [{ a: 6, b: 7 }, { a: -3, b: 4 }, { a: 9, b: 0 }], ref: v => v.a * v.b }),
]);

// ---------- י"א: מיון וחיפוש ----------
const S1 = [1, 4, 6, 9, 12, 15, 20], U1 = [5, 2, 9, 1, 7], U2 = [3, 3, 1];
const printArr = '@EACH(int x, a)\n    @W(x + " ");\n@P();';
W.sort11 = r => rotate(7, r, [
  () => task('כתבו פעולה לחיפוש סדרתי: מחזירה את המקום של x במערך, או -1 אם הוא לא נמצא.', {
    sig: 'public static int @FN(linearSearch)(int[] a, int x)', decl: 'public static int @FN(linearSearch)(int[] a, int x) {\n    for (int i = 0; i < @LEN(a); i++)\n        if (a[i] == x)\n            return i;\n    return -1;\n}', call: '@P(@FN(linearSearch)(a, x));', tests: [{ a: U1, x: 9 }, { a: U1, x: 4 }], ref: v => v.a.indexOf(v.x) }),
  () => task('כתבו פעולה לחיפוש בינארי במערך ממוין: מחזירה את המקום של x, או -1 אם הוא לא נמצא.', {
    sig: 'public static int @FN(binarySearch)(int[] a, int x)', decl: 'public static int @FN(binarySearch)(int[] a, int x) {\n    int lo = 0, hi = @LEN(a) - 1;\n    while (lo <= hi) {\n        int mid = (lo + hi) / 2;\n        if (a[mid] == x)\n            return mid;\n        if (a[mid] < x)\n            lo = mid + 1;\n        else\n            hi = mid - 1;\n    }\n    return -1;\n}', call: '@P(@FN(binarySearch)(a, x));', tests: [{ a: S1, x: 12 }, { a: S1, x: 1 }, { a: S1, x: 20 }, { a: S1, x: 7 }], ref: v => v.a.indexOf(v.x) }),
  () => task('כתבו פעולה שממיינת מערך מהקטן לגדול במיון בועות.', {
    sig: 'public static void @FN(bubbleSort)(int[] a)', decl: 'public static void @FN(bubbleSort)(int[] a) {\n    for (int i = 0; i < @LEN(a) - 1; i++)\n        for (int j = 0; j < @LEN(a) - 1 - i; j++)\n            if (a[j] > a[j + 1]) {\n                int t = a[j];\n                a[j] = a[j + 1];\n                a[j + 1] = t;\n            }\n}', call: `@FN(bubbleSort)(a);\n${printArr}`, tests: [{ a: U1 }, { a: U2 }], ref: v => v.a.slice().sort((x, y) => x - y).join(' ') }),
  () => task('כתבו פעולה שממיינת מערך מהקטן לגדול במיון בחירה.', {
    sig: 'public static void @FN(selectionSort)(int[] a)', decl: 'public static void @FN(selectionSort)(int[] a) {\n    for (int i = 0; i < @LEN(a) - 1; i++) {\n        int m = i;\n        for (int j = i + 1; j < @LEN(a); j++)\n            if (a[j] < a[m])\n                m = j;\n        int t = a[i];\n        a[i] = a[m];\n        a[m] = t;\n    }\n}', call: `@FN(selectionSort)(a);\n${printArr}`, tests: [{ a: U1 }, { a: U2 }], ref: v => v.a.slice().sort((x, y) => x - y).join(' ') }),
  () => task('כתבו פעולה שמקבלת מערך ממוין ומספר x, ומחזירה כמה איברים במערך קטנים מ-x.', {
    sig: 'public static int @FN(countLess)(int[] a, int x)', decl: 'public static int @FN(countLess)(int[] a, int x) {\n    int lo = 0, hi = @LEN(a);\n    while (lo < hi) {\n        int mid = (lo + hi) / 2;\n        if (a[mid] < x)\n            lo = mid + 1;\n        else\n            hi = mid;\n    }\n    return lo;\n}', call: '@P(@FN(countLess)(a, x));', tests: [{ a: S1, x: 10 }, { a: S1, x: 0 }, { a: S1, x: 100 }, { a: S1, x: 6 }], ref: v => v.a.filter(y => y < v.x).length }),
  () => task('כתבו פעולה שמקבלת שני מערכים ממוינים ומחזירה מערך חדש ממוין עם כל האיברים של שניהם (מיזוג).', {
    sig: 'public static int[] @FN(merge)(int[] a, int[] b)', decl: 'public static int[] @FN(merge)(int[] a, int[] b) {\n    int[] c = new int[@LEN(a) + @LEN(b)];\n    int i = 0, j = 0, k = 0;\n    while (i < @LEN(a) && j < @LEN(b)) {\n        if (a[i] <= b[j])\n            c[k++] = a[i++];\n        else\n            c[k++] = b[j++];\n    }\n    while (i < @LEN(a))\n        c[k++] = a[i++];\n    while (j < @LEN(b))\n        c[k++] = b[j++];\n    return c;\n}', call: 'int[] res = @FN(merge)(a, b);\n@EACH(int x, res)\n    @W(x + " ");\n@P();', tests: [{ a: [1, 5, 9], b: [2, 3, 10, 11] }, { a: [4], b: [1, 2] }], ref: v => [...v.a, ...v.b].sort((x, y) => x - y).join(' ') }),
  () => task('כתבו פעולה שמכניסה את x למקום הנכון במערך ממוין, ומחזירה מערך חדש ממוין שגדול באחד.', {
    sig: 'public static int[] @FN(insertSorted)(int[] a, int x)', decl: 'public static int[] @FN(insertSorted)(int[] a, int x) {\n    int[] b = new int[@LEN(a) + 1];\n    int i = 0;\n    while (i < @LEN(a) && a[i] < x) {\n        b[i] = a[i];\n        i++;\n    }\n    b[i] = x;\n    for (int j = i; j < @LEN(a); j++)\n        b[j + 1] = a[j];\n    return b;\n}', call: 'int[] res = @FN(insertSorted)(a, x);\n@EACH(int y, res)\n    @W(y + " ");\n@P();', tests: [{ a: S1, x: 10 }, { a: S1, x: 0 }, { a: S1, x: 30 }], ref: v => [...v.a, v.x].sort((p, q) => p - q).join(' ') }),
]);

// ---------- י"ב: רקורסיה ----------
W.rec12 = r => rotate(8, r, [
  () => task('כתבו פעולה רקורסיבית שמחזירה את האיבר ה-n בסדרת פיבונאצ\'י (fib(0) = 0, fib(1) = 1).', {
    sig: 'public static int @FN(fib)(int n)', decl: 'public static int @FN(fib)(int n) {\n    if (n <= 1)\n        return n;\n    return @FN(fib)(n - 1) + @FN(fib)(n - 2);\n}', call: '@P(@FN(fib)(n));', tests: [{ n: 10 }, { n: 0 }, { n: 1 }, { n: 15 }], ref: v => { let a = 0, b = 1; for (let i = 0; i < v.n; i++) [a, b] = [b, a + b]; return a; } }),
  () => task('כתבו פעולה רקורסיבית שמחזירה מחרוזת הפוכה.', {
    sig: 'public static @STR @FN(reverse)(@STR s)', decl: 'public static @STR @FN(reverse)(@STR s) {\n    if (@SLEN(s) <= 1)\n        return s;\n    return @FN(reverse)(@SUB1(s, 1)) + @CH(s, 0);\n}', call: '@P(@FN(reverse)(s));', tests: [{ s: 'recursion' }, { s: 'a' }], ref: v => [...v.s].reverse().join('') }),
  () => task(`כתבו פעולה רקורסיבית שבודקת אם מחרוזת היא פלינדרום. ${RET_YN}`, {
    sig: 'public static @BOOL @FN(isPalindrome)(@STR s)', decl: 'public static @BOOL @FN(isPalindrome)(@STR s) {\n    if (@SLEN(s) <= 1)\n        return true;\n    if (@CH(s, 0) != @CH(s, @SLEN(s) - 1))\n        return false;\n    return @FN(isPalindrome)(@SUB(s, 1, @SLEN(s) - 1));\n}', call: callYN('@FN(isPalindrome)(s)'), tests: [{ s: 'racecar' }, { s: 'abca' }, { s: 'z' }, { s: 'noon' }], ref: v => yn(v.s === [...v.s].reverse().join('')) }),
  () => task('כתבו פעולה רקורסיבית שמחזירה כמה פעמים תו מופיע במחרוזת.', {
    sig: 'public static int @FN(countChar)(@STR s, char c)', decl: 'public static int @FN(countChar)(@STR s, char c) {\n    if (@SLEN(s) == 0)\n        return 0;\n    int rest = @FN(countChar)(@SUB1(s, 1), c);\n    if (@CH(s, 0) == c)\n        return rest + 1;\n    return rest;\n}', call: '@P(@FN(countChar)(s, c));', tests: [{ s: 'abracadabra', c: { ch: 'a' } }, { s: 'xyz', c: { ch: 'q' } }], ref: v => [...v.s].filter(x => x === v.c.ch).length }),
  () => task('כתבו פעולה רקורסיבית שמחזירה את הייצוג של מספר אי-שלילי בבסיס 2, כמחרוזת.', {
    sig: 'public static @STR @FN(toBinary)(int n)', decl: 'public static @STR @FN(toBinary)(int n) {\n    if (n < 2)\n        return "" + n;\n    return @FN(toBinary)(n / 2) + (n % 2);\n}', call: '@P(@FN(toBinary)(n));', tests: [{ n: 13 }, { n: 0 }, { n: 64 }], ref: v => v.n.toString(2) }),
  () => task('כתבו פעולה רקורסיבית שמחזירה את סכום האיברים במערך, מהמקום i ועד הסוף (הקריאה הראשונה: i = 0).', {
    sig: 'public static int @FN(sumFrom)(int[] a, int i)', decl: 'public static int @FN(sumFrom)(int[] a, int i) {\n    if (i == @LEN(a))\n        return 0;\n    return a[i] + @FN(sumFrom)(a, i + 1);\n}', call: '@P(@FN(sumFrom)(a, 0));', tests: [{ a: A1 }, { a: A4 }], ref: v => sum(v.a) }),
  () => task('בטבלה של r שורות ו-c עמודות זזים רק ימינה או למטה. כתבו פעולה רקורסיבית שמחזירה בכמה דרכים אפשר להגיע מהפינה העליונה לפינה התחתונה הנגדית (paths(0, c) = paths(r, 0) = 1).', {
    sig: 'public static int @FN(paths)(int r, int c)', decl: 'public static int @FN(paths)(int r, int c) {\n    if (r == 0 || c == 0)\n        return 1;\n    return @FN(paths)(r - 1, c) + @FN(paths)(r, c - 1);\n}', call: '@P(@FN(paths)(r, c));', tests: [{ r: 2, c: 2 }, { r: 3, c: 4 }, { r: 0, c: 5 }], ref: v => { const f = (x, y) => (x === 0 || y === 0 ? 1 : f(x - 1, y) + f(x, y - 1)); return f(v.r, v.c); } }),
  () => task('כתבו פעולה רקורסיבית שמחזירה את האיבר הגדול ביותר במערך, מהמקום i ועד הסוף (הקריאה הראשונה: i = 0).', {
    sig: 'public static int @FN(maxFrom)(int[] a, int i)', decl: 'public static int @FN(maxFrom)(int[] a, int i) {\n    if (i == @LEN(a) - 1)\n        return a[i];\n    int rest = @FN(maxFrom)(a, i + 1);\n    return @MAX(a[i], rest);\n}', call: '@P(@FN(maxFrom)(a, 0));', tests: [{ a: A1 }, { a: A4 }, { a: A2 }], ref: v => Math.max(...v.a) }),
]);

// ---------- י"ב: מחלקות ועצמים ----------
W.oop12 = r => rotate(6, r, [
  () => task('כתבו מחלקה Rectangle עם רוחב וגובה (שלמים), בנאי שמקבל אותם, ופעולות area (שטח) ו-perimeter (היקף).', {
    decl: 'public class Rectangle {\n    private int width, height;\n    public Rectangle(int width, int height) {\n        this.width = width;\n        this.height = height;\n    }\n    public int @FN(area)() {\n        return width * height;\n    }\n    public int @FN(perimeter)() {\n        return 2 * (width + height);\n    }\n}', call: 'Rectangle rc = new Rectangle(w, h);\n@P(rc.@FN(area)());\n@P(rc.@FN(perimeter)());', tests: [{ w: 3, h: 5 }, { w: 1, h: 1 }], ref: v => lines(v.w * v.h, 2 * (v.w + v.h)) }),
  () => task('כתבו מחלקה Counter שמתחילה מ-0, עם פעולות increment (מוסיפה 1), reset (מאפסת) ו-getValue (מחזירה את הערך).', {
    decl: 'public class Counter {\n    private int value;\n    public Counter() {\n        value = 0;\n    }\n    public void @FN(increment)() {\n        value++;\n    }\n    public void @FN(reset)() {\n        value = 0;\n    }\n    public int @FN(getValue)() {\n        return value;\n    }\n}', call: 'Counter ct = new Counter();\nfor (int i = 0; i < k; i++)\n    ct.@FN(increment)();\n@P(ct.@FN(getValue)());\nct.@FN(reset)();\nct.@FN(increment)();\n@P(ct.@FN(getValue)());', tests: [{ k: 5 }, { k: 0 }], ref: v => lines(v.k, 1) }),
  () => task('כתבו מחלקה Account עם יתרה התחלתית בבנאי, ופעולות deposit (הפקדה), withdraw (משיכה: אם אין מספיק כסף לא קורה כלום) ו-getBalance.', {
    decl: 'public class Account {\n    private int balance;\n    public Account(int balance) {\n        this.balance = balance;\n    }\n    public void @FN(deposit)(int x) {\n        balance += x;\n    }\n    public void @FN(withdraw)(int x) {\n        if (x <= balance)\n            balance -= x;\n    }\n    public int @FN(getBalance)() {\n        return balance;\n    }\n}', call: 'Account ac = new Account(start);\nac.@FN(deposit)(dep);\nac.@FN(withdraw)(out1);\n@P(ac.@FN(getBalance)());', tests: [{ start: 100, dep: 50, out1: 120 }, { start: 100, dep: 0, out1: 300 }], ref: v => { let b = v.start + v.dep; if (v.out1 <= b) b -= v.out1; return b; } }),
  () => task('כתבו מחלקה Student שמקבלת בבנאי מערך ציונים, עם פעולה average (ממוצע בחילוק שלמים) ופעולה best (הציון הגבוה).', {
    decl: 'public class Student {\n    private int[] grades;\n    public Student(int[] grades) {\n        this.grades = grades;\n    }\n    public int @FN(average)() {\n        int s = 0;\n        @EACH(int g, grades)\n            s += g;\n        return s / @LEN(grades);\n    }\n    public int @FN(best)() {\n        int b = grades[0];\n        @EACH(int g, grades)\n            if (g > b)\n                b = g;\n        return b;\n    }\n}', call: 'Student st = new Student(a);\n@P(st.@FN(average)());\n@P(st.@FN(best)());', tests: [{ a: [80, 95, 71] }, { a: [100] }], ref: v => lines(Math.trunc(sum(v.a) / v.a.length), Math.max(...v.a)) }),
  () => task('כתבו מחלקה Point עם x ו-y שלמים, ופעולה distSquared שמקבלת נקודה אחרת ומחזירה את ריבוע המרחק ביניהן.', {
    decl: 'public class Point {\n    private int x, y;\n    public Point(int x, int y) {\n        this.x = x;\n        this.y = y;\n    }\n    public int @FN(distSquared)(Point other) {\n        int dx = x - other.x, dy = y - other.y;\n        return dx * dx + dy * dy;\n    }\n}', call: '@P(new Point(x1, y1).@FN(distSquared)(new Point(x2, y2)));', tests: [{ x1: 0, y1: 0, x2: 3, y2: 4 }, { x1: -1, y1: 2, x2: -1, y2: 2 }], ref: v => (v.x1 - v.x2) ** 2 + (v.y1 - v.y2) ** 2 }),
  () => task('כתבו מחלקה Temperature ששומרת טמפרטורה במעלות צלזיוס (שלם), עם פעולה toFahrenheit (בחילוק שלמים: c·9/5 + 32) ופעולה isFreezing שמחזירה true אם הטמפרטורה 0 או פחות.', {
    decl: 'public class Temperature {\n    private int celsius;\n    public Temperature(int celsius) {\n        this.celsius = celsius;\n    }\n    public int @FN(toFahrenheit)() {\n        return celsius * 9 / 5 + 32;\n    }\n    public @BOOL @FN(isFreezing)() {\n        return celsius <= 0;\n    }\n}', call: 'Temperature tp = new Temperature(c);\n@P(tp.@FN(toFahrenheit)());\n@P(tp.@FN(isFreezing)() ? "yes" : "no");', tests: [{ c: 100 }, { c: 0 }, { c: -10 }], ref: v => lines(Math.trunc(v.c * 9 / 5) + 32, yn(v.c <= 0)) }),
]);

// ---------- י"ב: יעילות ----------
W.eff12 = r => rotate(6, r, [
  () => task(`כתבו פעולה שבודקת אם x נמצא במערך ממוין, ביעילות O(log n). ${RET_YN}`, {
    sig: 'public static @BOOL @FN(contains)(int[] a, int x)', decl: 'public static @BOOL @FN(contains)(int[] a, int x) {\n    int lo = 0, hi = @LEN(a) - 1;\n    while (lo <= hi) {\n        int mid = (lo + hi) / 2;\n        if (a[mid] == x)\n            return true;\n        if (a[mid] < x)\n            lo = mid + 1;\n        else\n            hi = mid - 1;\n    }\n    return false;\n}', call: callYN('@FN(contains)(a, x)'), tests: [{ a: S1, x: 15 }, { a: S1, x: 16 }], ref: v => yn(v.a.includes(v.x)) }),
  () => task(`כתבו פעולה שבודקת אם יש במערך ממוין שני איברים (במקומות שונים) שסכומם x, ביעילות O(n). ${RET_YN}`, {
    sig: 'public static @BOOL @FN(hasPair)(int[] a, int x)', decl: 'public static @BOOL @FN(hasPair)(int[] a, int x) {\n    int i = 0, j = @LEN(a) - 1;\n    while (i < j) {\n        int s = a[i] + a[j];\n        if (s == x)\n            return true;\n        if (s < x)\n            i++;\n        else\n            j--;\n    }\n    return false;\n}', call: callYN('@FN(hasPair)(a, x)'), tests: [{ a: S1, x: 21 }, { a: S1, x: 2 }, { a: S1, x: 35 }], ref: v => { for (let i = 0; i < v.a.length; i++) for (let j = i + 1; j < v.a.length; j++) if (v.a[i] + v.a[j] === v.x) return 'yes'; return 'no'; } }),
  () => task('כתבו פעולה שמחזירה את הסכום הגדול ביותר של רצף איברים צמודים (לפחות איבר אחד) במערך, ביעילות O(n).', {
    sig: 'public static int @FN(maxRun)(int[] a)', decl: 'public static int @FN(maxRun)(int[] a) {\n    int best = a[0], cur = a[0];\n    for (int i = 1; i < @LEN(a); i++) {\n        cur = @MAX(a[i], cur + a[i]);\n        best = @MAX(best, cur);\n    }\n    return best;\n}', call: '@P(@FN(maxRun)(a));', tests: [{ a: [2, -5, 3, 4, -1, 2, -6] }, { a: A4 }, { a: A1 }], ref: v => { let best = -Infinity; for (let i = 0; i < v.a.length; i++) { let s = 0; for (let j = i; j < v.a.length; j++) { s += v.a[j]; best = Math.max(best, s); } } return best; } }),
  () => task('כתבו פעולה שמחזירה כמה ערכים שונים יש במערך ממוין, ביעילות O(n).', {
    sig: 'public static int @FN(distinct)(int[] a)', decl: 'public static int @FN(distinct)(int[] a) {\n    if (@LEN(a) == 0)\n        return 0;\n    int count = 1;\n    for (int i = 1; i < @LEN(a); i++)\n        if (a[i] != a[i - 1])\n            count++;\n    return count;\n}', call: '@P(@FN(distinct)(a));', tests: [{ a: [1, 1, 2, 5, 5, 5, 9] }, { a: [4, 4, 4] }, { a: S1 }], ref: v => new Set(v.a).size }),
  () => task('במערך יש מספרים בין 0 ל-99. כתבו פעולה שמחזירה את הערך הראשון שמופיע בפעם השנייה (לפי סדר המערך), או -1 אם אין חזרות, ביעילות O(n).', {
    sig: 'public static int @FN(firstRepeat)(int[] a)', decl: 'public static int @FN(firstRepeat)(int[] a) {\n    @BOOL[] seen = new @BOOL[100];\n    @EACH(int x, a) {\n        if (seen[x])\n            return x;\n        seen[x] = true;\n    }\n    return -1;\n}', call: '@P(@FN(firstRepeat)(a));', tests: [{ a: [5, 3, 8, 3, 5] }, { a: [1, 2, 3] }, { a: [7, 7] }], ref: v => { const s = new Set(); for (const x of v.a) { if (s.has(x)) return x; s.add(x); } return -1; } }),
  () => task(`כתבו פעולה שבודקת אם מערך באורך n מכיל בדיוק את המספרים 1 עד n (כל אחד פעם אחת), ביעילות O(n). ${RET_YN}`, {
    sig: 'public static @BOOL @FN(isPermutation)(int[] a)', decl: 'public static @BOOL @FN(isPermutation)(int[] a) {\n    int n = @LEN(a);\n    @BOOL[] seen = new @BOOL[n + 1];\n    @EACH(int x, a) {\n        if (x < 1 || x > n || seen[x])\n            return false;\n        seen[x] = true;\n    }\n    return true;\n}', call: callYN('@FN(isPermutation)(a)'), tests: [{ a: [3, 1, 2] }, { a: [1, 2, 2] }, { a: [2, 3, 4] }], ref: v => yn(v.a.slice().sort((x, y) => x - y).every((x, i) => x === i + 1)) }),
]);

module.exports = { W };

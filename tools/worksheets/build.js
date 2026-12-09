// בונה את דפי העבודה: HTML לכל דף → PDF (Edge במצב headless) → public/worksheets, ו-manifest.json לרשימה.
// הרצה: node tools/worksheets/build.js [--html-only]
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const { rng } = require('./lib');
const { T } = require('./middle');
const { H } = require('./high');
const { CS } = require('./cs');
const { W } = require('./cs-write');

const B = 'בסיסי', A = 'מתקדם';
const sheets = [];
let seed = 1000;
// שאלה שחוזרת פעמיים באותו דף - נשארת רק פעם אחת
const dedupe = qs => { const seen = new Set(); return qs.filter(q => !seen.has(q.q) && seen.add(q.q)); };
const add = (id, grade, subject, title, gen, opts = {}) =>
  sheets.push({ id, grade, subject, title, gen: r => dedupe(gen(r)), level: opts.level || null, field: opts.field || null, tall: !!opts.tall, cols: opts.cols || 1, intro: opts.intro || '', seed: seed++ });

// כיתה ז'
const G7 = "ז'";
add('g7-add-b', G7, 'מספרים מכוונים', 'חיבור וחיסור מספרים מכוונים', r => T.signedAdd(r, B), { level: B, cols: 2, intro: 'חשבו.' });
add('g7-add-a', G7, 'מספרים מכוונים', 'חיבור וחיסור מספרים מכוונים', r => T.signedAdd(r, A), { level: A, cols: 2, intro: 'חשבו.' });
add('g7-mul-b', G7, 'מספרים מכוונים', 'כפל וחילוק מספרים מכוונים', r => T.signedMul(r, B), { level: B, cols: 2, intro: 'חשבו.' });
add('g7-mul-a', G7, 'מספרים מכוונים', 'כפל וחילוק מספרים מכוונים', r => T.signedMul(r, A), { level: A, cols: 2, intro: 'חשבו.' });
add('g7-order-b', G7, 'סדר פעולות חשבון', 'סדר פעולות חשבון', r => T.order(r, B), { level: B, cols: 2, intro: 'חשבו לפי סדר פעולות החשבון.' });
add('g7-order-a', G7, 'סדר פעולות חשבון', 'סדר פעולות חשבון', r => T.order(r, A), { level: A, cols: 2, intro: 'חשבו לפי סדר פעולות החשבון.' });
add('g7-collect-b', G7, 'ביטויים אלגבריים', 'כינוס איברים דומים', r => T.collect(r, B), { level: B, cols: 2, intro: 'כנסו איברים דומים.' });
add('g7-collect-a', G7, 'ביטויים אלגבריים', 'כינוס איברים דומים', r => T.collect(r, A), { level: A, cols: 2, intro: 'כנסו איברים דומים.' });
add('g7-eq-b', G7, 'משוואות', 'משוואות ממעלה ראשונה', r => T.linEq(r, B), { level: B, cols: 2, intro: 'פתרו את המשוואות.' });
add('g7-eq-a', G7, 'משוואות', 'משוואות עם סוגריים ומשני הצדדים', r => T.linEq(r, A), { level: A, cols: 2, intro: 'פתרו את המשוואות.' });
add('g7-percent', G7, 'אחוזים', 'אחוזים', r => T.percent(r, B), { level: B });
add('g7-percent-a', G7, 'אחוזים', 'אחוזים - שינויים והנחות', r => T.percent(r, A), { level: A });
add('g7-ratio', G7, 'יחס ופרופורציה', 'יחס ופרופורציה', r => T.ratio(r));
add('g7-angles', G7, 'גאומטריה', 'זוויות ומשולשים', r => T.angles(r));

// כיתה ח'
const G8 = "ח'";
add('g8-dist-b', G8, 'חוק הפילוג', 'פתיחת סוגריים', r => T.distribute(r, B), { level: B, cols: 2, intro: 'פתחו סוגריים.' });
add('g8-dist-a', G8, 'חוק הפילוג', 'כפל ביטויים', r => T.distribute(r, A), { level: A, cols: 2, intro: 'פתחו סוגריים וכנסו איברים דומים.' });
add('g8-fraceq', G8, 'משוואות', 'משוואות עם שברים', r => T.fracEq(r), { cols: 2, intro: 'פתרו את המשוואות.' });
add('g8-eq-a', G8, 'משוואות', 'משוואות משני הצדדים', r => T.linEq(r, A), { level: A, cols: 2, intro: 'פתרו את המשוואות.' });
add('g8-pow-b', G8, 'חזקות', 'חזקות', r => T.powers(r, B), { level: B, cols: 2, intro: 'חשבו.' });
add('g8-pow-a', G8, 'חזקות', 'חוקי חזקות', r => T.powers(r, A), { level: A, cols: 2, intro: 'פשטו לפי חוקי החזקות.' });
add('g8-linfn-b', G8, 'פונקציה קווית', 'פונקציה קווית', r => T.linearFn(r, B), { level: B });
add('g8-linfn-a', G8, 'פונקציה קווית', 'משוואת ישר ונקודות חיתוך', r => T.linearFn(r, A), { level: A });
add('g8-sys-b', G8, 'מערכת משוואות', 'מערכת משוואות', r => T.system(r, B), { level: B, cols: 2, intro: 'פתרו את מערכות המשוואות.' });
add('g8-sys-a', G8, 'מערכת משוואות', 'מערכת משוואות', r => T.system(r, A), { level: A, cols: 2, intro: 'פתרו את מערכות המשוואות.' });
add('g8-word', G8, 'בעיות מילוליות', 'בעיות מילוליות', r => T.wordEq(r), { intro: 'בנו משוואה ופתרו.' });
add('g8-area', G8, 'גאומטריה', 'שטחים והיקפים', r => T.area(r));

// כיתה ט'
const G9 = "ט'";
add('g9-short-b', G9, 'כפל מקוצר', 'נוסחאות הכפל המקוצר', r => T.shortMult(r, B), { level: B, cols: 2, intro: 'פתחו לפי נוסחאות הכפל המקוצר.' });
add('g9-short-a', G9, 'כפל מקוצר', 'נוסחאות הכפל המקוצר', r => T.shortMult(r, A), { level: A, cols: 2, intro: 'פתחו לפי נוסחאות הכפל המקוצר.' });
add('g9-factor-b', G9, 'פירוק לגורמים', 'פירוק לגורמים', r => T.factor(r, B), { level: B, cols: 2, intro: 'פרקו לגורמים.' });
add('g9-factor-a', G9, 'פירוק לגורמים', 'פירוק לגורמים', r => T.factor(r, A), { level: A, cols: 2, intro: 'פרקו לגורמים.' });
add('g9-quad-b', G9, 'משוואה ריבועית', 'משוואות ריבועיות', r => T.quadEq(r, B), { level: B, cols: 2, intro: 'פתרו את המשוואות.' });
add('g9-quad-a', G9, 'משוואה ריבועית', 'משוואות ריבועיות', r => T.quadEq(r, A), { level: A, cols: 2, intro: 'פתרו את המשוואות.' });
add('g9-quadfn', G9, 'פונקציה ריבועית', 'הפרבולה: חיתוכים וקודקוד', r => T.quadFn(r));
add('g9-pyth', G9, 'משפט פיתגורס', 'משפט פיתגורס', r => T.pythag(r));
add('g9-roots', G9, 'שורשים', 'שורשים', r => T.roots(r), { cols: 2 });
add('g9-ineq', G9, 'אי-שוויונות', 'אי-שוויונות ממעלה ראשונה', r => T.linIneq(r), { cols: 2, intro: 'פתרו את אי-השוויונות.' });
add('g9-word', G9, 'בעיות מילוליות', 'בעיות מילוליות', r => T.wordEq(r), { intro: 'בנו משוואה ופתרו.' });

// כיתה י'
const G10 = "י'";
add('g10-quadineq', G10, 'אי-שוויונות', 'אי-שוויונות ריבועיים', r => T.quadIneq(r), { cols: 2, intro: 'פתרו את אי-השוויונות.' });
add('g10-linepar', G10, 'פונקציה ריבועית', 'חיתוך ישר ופרבולה', r => T.lineParabola(r));
add('g10-vertex', G10, 'פונקציה ריבועית', 'צורת קודקוד', r => T.vertexForm(r));
add('g10-quadfn', G10, 'פונקציה ריבועית', 'הפרבולה: חיתוכים וקודקוד', r => T.quadFn(r));
add('g10-trig', G10, 'טריגונומטריה', 'טריגונומטריה במשולש ישר זווית', r => T.trigRight(r), { intro: 'עגלו לשתי ספרות אחרי הנקודה.' });
add('g10-line', G10, 'הנדסה אנליטית', 'הישר: אמצע, מרחק ומשוואה', r => T.analyticLine(r));
add('g10-rateq', G10, 'משוואות', 'משוואות עם שברים אלגבריים', r => T.ratEq(r), { cols: 2, intro: 'פתרו את המשוואות.' });

// כיתות י"א - י"ב לפי יחידות. הנושא מתחיל ביחידות, כך שבאפליקציה הם מסודרים לפי יחידות
const G11 = 'י"א', G12 = 'י"ב';
const U = (n, s) => `${n} יח' · ${s}`;
// י"א
add('g11-3-percent', G11, U(3, 'אחוזים'), 'אחוזים ושינויים במחיר', r => T.percent(r, A));
add('g11-3-stats', G11, U(3, 'סטטיסטיקה'), 'ממוצע, חציון וסטיית תקן', r => H.stats(r));
add('g11-3-prob', G11, U(3, 'הסתברות'), 'הסתברות', r => H.probBasic(r));
add('g11-3-trig', G11, U(3, 'טריגונומטריה'), 'טריגונומטריה במשולש ישר זווית', r => T.trigRight(r), { intro: 'עגלו לשתי ספרות אחרי הנקודה.' });
add('g11-3-line', G11, U(3, 'הנדסה אנליטית'), 'הישר: אמצע, מרחק ומשוואה', r => T.analyticLine(r));
add('g11-3-deriv', G11, U(3, 'חשבון דיפרנציאלי'), 'נגזרת של פולינום ומשיק', r => H.derivPoly(r));
add('g11-4-seq', G11, U(4, 'סדרות'), 'סדרה חשבונית והנדסית', r => H.seqArith(r, 4));
add('g11-4-prob', G11, U(4, 'הסתברות'), 'הסתברות', r => H.probAdv(r, 4));
add('g11-4-trig', G11, U(4, 'טריגונומטריה'), 'משפט הסינוסים והקוסינוסים', r => H.lawSinCos(r), { intro: 'עגלו לשתי ספרות אחרי הנקודה.' });
add('g11-4-circle', G11, U(4, 'הנדסה אנליטית'), 'המעגל', r => H.circle(r));
add('g11-4-deriv', G11, U(4, 'חשבון דיפרנציאלי'), 'נגזרות ומשיקים', r => H.derivPoly(r));
add('g11-4-study', G11, U(4, 'חשבון דיפרנציאלי'), 'חקירת פולינום', r => H.cubicStudy(r));
add('g11-5-seq', G11, U(5, 'סדרות'), 'סדרות, כולל סדרה הנדסית אינסופית', r => H.seqArith(r, 5));
add('g11-5-prob', G11, U(5, 'הסתברות'), 'הסתברות מותנית וברנולי', r => H.probAdv(r, 5));
add('g11-5-trigeq', G11, U(5, 'טריגונומטריה'), 'משוואות טריגונומטריות', r => H.trigEq(r), { cols: 2, intro: 'פתרו (כל הפתרונות, ${k} שלם).'.replace('${k}', 'k') });
add('g11-5-trig', G11, U(5, 'טריגונומטריה'), 'משפט הסינוסים והקוסינוסים', r => H.lawSinCos(r), { intro: 'עגלו לשתי ספרות אחרי הנקודה.' });
add('g11-5-deriv', G11, U(5, 'חשבון דיפרנציאלי'), 'כללי גזירה: שרשרת, מנה ושורש', r => H.derivAdv(r, 4), { cols: 2 });
add('g11-5-study', G11, U(5, 'חשבון דיפרנציאלי'), 'חקירת פולינום', r => H.cubicStudy(r));
add('g11-5-opt', G11, U(5, 'חשבון דיפרנציאלי'), 'בעיות קיצון', r => H.optimize(r, 5));
// י"ב
add('g12-3-growth', G12, U(3, 'גדילה ודעיכה'), 'גדילה ודעיכה', r => H.growth(r, 3));
add('g12-3-deriv', G12, U(3, 'חשבון דיפרנציאלי'), 'נקודות קיצון ועלייה וירידה', r => H.cubicStudy(r));
add('g12-3-normal', G12, U(3, 'סטטיסטיקה'), 'התפלגות נורמלית', r => H.normal(r));
add('g12-3-motion', G12, U(3, 'בעיות מילוליות'), 'בעיות תנועה', r => H.motion(r));
add('g12-4-growth', G12, U(4, 'גדילה ודעיכה'), 'גדילה ודעיכה', r => H.growth(r, 4));
add('g12-4-explog', G12, U(4, 'מעריכיות ולוגריתמים'), 'משוואות מעריכיות ולוגריתמים', r => H.expLog(r, 4), { cols: 2 });
add('g12-4-int', G12, U(4, 'אינטגרלים'), 'אינטגרלים ושטחים', r => H.integral(r, 4));
add('g12-4-rat', G12, U(4, 'חשבון דיפרנציאלי'), 'חקירת פונקציה רציונלית', r => H.ratStudy(r, 4));
add('g12-4-adv', G12, U(4, 'חשבון דיפרנציאלי'), 'גזירת מנה ושורש', r => H.derivAdv(r, 4), { cols: 2 });
add('g12-4-opt', G12, U(4, 'חשבון דיפרנציאלי'), 'בעיות קיצון', r => H.optimize(r, 4));
add('g12-5-explog', G12, U(5, 'מעריכיות ולוגריתמים'), 'מעריכיות ולוגריתמים, כולל e ו-ln', r => H.expLog(r, 5), { cols: 2 });
add('g12-5-deriv', G12, U(5, 'חשבון דיפרנציאלי'), 'גזירה: טריגו, e ו-ln', r => H.derivAdv(r, 5), { cols: 2 });
add('g12-5-study', G12, U(5, 'חשבון דיפרנציאלי'), 'חקירת פונקציות', r => H.ratStudy(r, 5));
add('g12-5-int', G12, U(5, 'אינטגרלים'), 'אינטגרלים ושטחים', r => H.integral(r, 5));
add('g12-5-complex', G12, U(5, 'מספרים מרוכבים'), 'מספרים מרוכבים', r => H.complex(r), { cols: 2 });
add('g12-5-vec', G12, U(5, 'וקטורים'), 'וקטורים במרחב', r => H.vectors(r));
add('g12-5-growth', G12, U(5, 'גדילה ודעיכה'), 'גדילה ודעיכה', r => H.growth(r, 5));

// מדעי המחשב: כל קטע קוד מופיע ב-Java וב-C#
const CSF = 'מדעי המחשב';
const RUN = 'מה יודפס? כל קטע קוד מופיע ב-Java וב-C#, והפלט זהה בשתי השפות.';
const cs = (id, grade, subject, title, gen, opts = {}) => add(id, grade, subject, title, gen, { field: CSF, intro: RUN, ...opts });
cs('cs7-base', G7, 'בסיסי ספירה', 'בסיסי ספירה', r => CS.base(r, B), { level: B, cols: 2, intro: 'המירו בין בסיסי הספירה.' });
cs('cs7-vars', G7, 'משתנים והשמה', 'משתנים, השמה ופעולות חשבון', r => CS.vars(r));
cs('cs7-if', G7, 'תנאים', 'משפט if', r => CS.ifs(r, B), { level: B });
cs('cs8-base', G8, 'בסיסי ספירה', 'בסיסים 2, 8 ו-16', r => CS.base(r, A), { level: A, cols: 2, intro: 'המירו בין בסיסי הספירה.' });
cs('cs8-if', G8, 'תנאים', 'תנאים מורכבים', r => CS.ifs(r, A), { level: A });
cs('cs8-for-b', G8, 'לולאת for', 'לולאת for', r => CS.forLoop(r, B), { level: B });
cs('cs8-for-a', G8, 'לולאת for', 'לולאת for', r => CS.forLoop(r, A), { level: A });
cs('cs9-while-b', G9, 'לולאת while', 'לולאת while', r => CS.whileLoop(r, B), { level: B });
cs('cs9-while-a', G9, 'לולאת while', 'אלגוריתמים על ספרות ומספרים', r => CS.whileLoop(r, A), { level: A });
cs('cs9-nested', G9, 'לולאות מקוננות', 'לולאות מקוננות', r => CS.nested(r));
cs('cs10-arr-b', G10, 'מערכים', 'מערכים', r => CS.arrays(r, B), { level: B });
cs('cs10-arr-a', G10, 'מערכים', 'אלגוריתמים על מערכים', r => CS.arrays(r, A), { level: A });
cs('cs10-str', G10, 'מחרוזות', 'מחרוזות', r => CS.strings(r));
cs('cs10-methods', G10, 'פעולות', 'פעולות (מתודות)', r => CS.methods(r));
cs('cs11-grid', G11, 'מערך דו-ממדי', 'מערך דו-ממדי', r => CS.grid(r));
cs('cs11-rec', G11, 'רקורסיה', 'רקורסיה', r => CS.recursion(r, B), { level: B });
cs('cs11-sort', G11, 'מיון וחיפוש', 'מיון וחיפוש', r => CS.sorting(r));
cs('cs12-rec', G12, 'רקורסיה', 'רקורסיה', r => CS.recursion(r, A), { level: A });
cs('cs12-oop', G12, 'מחלקות ועצמים', 'מחלקות ועצמים', r => CS.objects(r));
cs('cs12-count', G12, 'יעילות', 'ספירת פעולות ויעילות', r => CS.counting(r));
// כתיבת קוד: דף לכל נושא
const WRITE = 'כתבו את הקוד. בתשובות יש פתרון לדוגמה ב-Java וב-C# (יש גם דרכים נכונות אחרות).';
const cw = (id, grade, subject, gen) => cs(id, grade, subject, `${subject} - כתיבת קוד`, gen, { intro: WRITE, tall: true });
cw('cs7-base-w', G7, 'בסיסי ספירה', r => W.base7(r));
cw('cs7-vars-w', G7, 'משתנים והשמה', r => W.vars(r));
cw('cs7-if-w', G7, 'תנאים', r => W.if7(r));
cw('cs8-base-w', G8, 'בסיסי ספירה', r => W.base8(r));
cw('cs8-if-w', G8, 'תנאים', r => W.if8(r));
cw('cs8-for-w', G8, 'לולאת for', r => W.for8(r));
cw('cs9-while-w', G9, 'לולאת while', r => W.while9(r));
cw('cs9-nested-w', G9, 'לולאות מקוננות', r => W.nested9(r));
cw('cs10-arr-w', G10, 'מערכים', r => W.arrays10(r));
cw('cs10-str-w', G10, 'מחרוזות', r => W.strings10(r));
cw('cs10-methods-w', G10, 'פעולות', r => W.methods10(r));
cw('cs11-grid-w', G11, 'מערך דו-ממדי', r => W.grid11(r));
cw('cs11-rec-w', G11, 'רקורסיה', r => W.rec11(r));
cw('cs11-sort-w', G11, 'מיון וחיפוש', r => W.sort11(r));
cw('cs12-rec-w', G12, 'רקורסיה', r => W.rec12(r));
cw('cs12-oop-w', G12, 'מחלקות ועצמים', r => W.oop12(r));
cw('cs12-eff-w', G12, 'יעילות', r => W.eff12(r));

// ---------------- מבחני סוף שנה ----------------
// שאלה לכל נושא של הכיתה, מאותם מחוללים של הדפים אבל עם זרע אחר (שאלות חדשות).
// שאלה יכולה להיות כמה סעיפים (תרגילים קצרים). parts נשמר כדי שהבודקים יבדקו כל סעיף.
const EXAM = 'מבחנים', BI = 'בינוני', LET = 'אבגדהוזחטי';
const exam = (id, grade, field, level, minutes, srcs) => add(id, grade, EXAM, 'מבחן סוף שנה', r => {
  const n = srcs.length, base = Math.floor(100 / n), extra = 100 - base * n;
  return srcs.map(({ sheet, parts }, k) => {
    const ps = r.shuffle(sheet.gen(rng(Math.floor(r.next() * 1e9)))).slice(0, parts).map(p => ({ ...p, src: sheet.id }));
    const one = ps.length === 1;
    const how = !sheet.field && sheet.intro ? `${sheet.intro} ` : '';
    return {
      pts: base + (k >= n - extra ? 1 : 0),
      cls: ps.some(p => p.write) ? 'exw' : 'ex',
      q: how + (one ? ps[0].q : ps.map((p, j) => `<div class="part">${LET[j]}. ${p.q}${p.fig || ''}</div>`).join('')),
      fig: one ? ps[0].fig : undefined,
      a: one ? ps[0].a : ps.map((p, j) => `<div class="part">${LET[j]}. ${p.a}</div>`).join(''),
      parts: ps,
    };
  });
}, { field, level, intro: `זמן: ${minutes} דקות · סך הכל 100 נקודות. כתבו את כל שלבי הפתרון.` });

// מתמטיקה ז'-י': נושא אחד לשאלה, בכל רמה הדף המתאים לה
const mathOf = g => sheets.filter(s => s.grade === g && !s.field && s.subject !== EXAM);
const bySubject = list => [...new Set(list.map(s => s.subject))].map(sub => list.filter(s => s.subject === sub));
for (const [g, key] of [[G7, 'g7'], [G8, 'g8'], [G9, 'g9'], [G10, 'g10']]) {
  const groups = bySubject(mathOf(g));
  const pickFor = (lv, k) => grp => {
    const want = lv === BI ? (k % 2 ? A : B) : lv;
    return grp.find(s => s.level === want) || grp.find(s => !s.level) || grp[0];
  };
  for (const [lv, suf] of [[B, 'b'], [BI, 'm'], [A, 'a']]) {
    const srcs = groups.flatMap((grp, k) => {
      const main = pickFor(lv, k)(grp);
      return lv === B ? [main] : [main, ...grp.filter(s => s !== main && !s.level)];
    }).slice(0, 10)
      .map(sheet => ({ sheet, parts: sheet.cols === 2 ? (lv === A ? 3 : 2) : 1 }));
    exam(`exam-${key}-${suf}`, g, null, lv, ['g7', 'g8', 'g9'].includes(key) ? 90 : 120, srcs);
  }
}
// מתמטיקה י"א-י"ב: מבחן לכל רמת יחידות, שאלה מכל דף של הרמה
for (const [g, key] of [[G11, 'g11'], [G12, 'g12']]) for (const u of [3, 4, 5]) {
  const srcs = sheets.filter(s => s.id.startsWith(`${key}-${u}-`)).slice(0, 10)
    .map(sheet => ({ sheet, parts: sheet.cols === 2 ? 2 : 1 }));
  exam(`exam-${key}-${u}`, g, null, `${u} יחידות`, u === 3 ? 120 : 150, srcs);
}
// מדעי המחשב: בסיסי = מה יודפס (2 סעיפים) + כתיבת קוד אחת; מתקדם = מה יודפס + כל דפי הכתיבה
for (const [g, key] of [[G7, 'cs7'], [G8, 'cs8'], [G9, 'cs9'], [G10, 'cs10'], [G11, 'cs11'], [G12, 'cs12']]) {
  const own = sheets.filter(s => s.grade === g && s.field === CSF && s.subject !== EXAM);
  const trace = own.filter(s => !s.id.endsWith('-w')), write = own.filter(s => s.id.endsWith('-w'));
  const min = ['cs7', 'cs8', 'cs9'].includes(key) ? 90 : 120;
  exam(`exam-${key}-b`, g, CSF, B, min, [...trace.map(sheet => ({ sheet, parts: 2 })), ...write.slice(0, 1).map(sheet => ({ sheet, parts: 1 }))]);
  exam(`exam-${key}-a`, g, CSF, A, min, [...trace.map(sheet => ({ sheet, parts: 1 })), ...write.map(sheet => ({ sheet, parts: 1 }))]);
}

const CSS = `
@page { size: A4; margin: 14mm 13mm 14mm 13mm; }
* { box-sizing: border-box; }
body { font-family: Arial, "Segoe UI", sans-serif; color: #111827; font-size: 13pt; line-height: 1.5; margin: 0; }
header { display: flex; align-items: flex-end; justify-content: space-between; border-bottom: 2px solid #1F2D5C; padding-bottom: 6px; margin-bottom: 10px; }
h1 { font-size: 20pt; font-weight: normal; margin: 0; color: #1F2D5C; }
.sub { color: #4B5563; font-size: 11pt; }
.name { display: flex; gap: 24px; margin: 6px 0 12px; font-size: 11pt; color: #374151; }
.name span { flex: 1; border-bottom: 1px solid #9CA3AF; padding-bottom: 2px; }
.intro { margin: 0 0 10px; color: #1F2D5C; background: #EEF1F8; border-radius: 8px; padding: 6px 12px; font-size: 11.5pt; }
.qs { display: grid; gap: 10px; }
.qs.c2 { grid-template-columns: 1fr 1fr; }
.q { border: 1px solid #D5DAE5; border-radius: 10px; padding: 9px 12px 0; break-inside: avoid; display: flex; flex-direction: column; }
.qs.c2 .q { min-height: 28mm; }
.qs.c1 .q { min-height: 38mm; }
.qs.tall .q { min-height: 80mm; }
.qh { display: flex; gap: 10px; align-items: flex-start; }
.n { flex: none; width: 24px; height: 24px; border-radius: 50%; background: #1F2D5C; color: #fff; font-size: 10.5pt; display: flex; align-items: center; justify-content: center; margin-top: 2px; }
.qt { flex: 1; }
.fig { flex: none; display: block; width: 40mm; height: auto; margin-top: 2px; }
.qs.c2 .fig { width: 33mm; }
.work { flex: 1; margin: 8px -12px 0; border-top: 1px dashed #E1E5EE; }
.m { unicode-bidi: isolate; white-space: nowrap; font-family: "Cambria Math", "Times New Roman", serif; font-size: 1.05em; }
.fr { display: inline-flex; flex-direction: column; vertical-align: middle; text-align: center; font-size: .9em; margin: 0 2px; }
.fr > span:first-child { border-bottom: 1px solid currentColor; padding: 0 3px; }
.fr > span:last-child { padding: 0 3px; }
.sys { display: inline-block; border-right: 2px solid #6B7280; padding-right: 8px; line-height: 1.8; }
.pts { color: #6B7280; font-size: .85em; }
.part { margin-top: 4px; }
.part .fig { display: inline-block; vertical-align: top; }
.qs .q.ex { min-height: 50mm; }
.qs .q.exw { min-height: 90mm; }
.as { display: grid; grid-template-columns: 1fr 1fr; gap: 6px 14px; font-size: 11.5pt; }
.as.wide { grid-template-columns: 1fr; }
.a { display: flex; gap: 8px; align-items: baseline; border-bottom: 1px solid #EEF0F4; padding: 3px 0 5px; break-inside: avoid; }
.code2 { display: grid; grid-template-columns: 1fr 1fr; gap: 6px; margin-top: 6px; direction: ltr; }
.code { border: 1px solid #D5DAE5; border-radius: 6px; overflow: hidden; }
.lang { font-size: 8.5pt; color: #1F2D5C; background: #EEF1F8; padding: 1px 8px; }
.code pre { margin: 0; padding: 4px 8px; font-family: Consolas, "Courier New", monospace; font-size: 9pt; line-height: 1.35; white-space: pre; }
.mono { font-family: Consolas, "Courier New", monospace; direction: ltr; unicode-bidi: isolate; }
pre.out { margin: 0; font-family: Consolas, "Courier New", monospace; font-size: 10.5pt; direction: ltr; text-align: left; }
.a > div { flex: 1; min-width: 0; }
.a .code2 { margin-top: 0; }
.a .code pre { white-space: pre-wrap; overflow-wrap: anywhere; }
.a .n { width: 20px; height: 20px; font-size: 9pt; background: #EEF1F8; color: #1F2D5C; margin-top: 0; align-self: flex-start; }
`;

function html(s, qs) {
  const gradeLabel = `כיתה ${s.grade}`;
  const sub = [gradeLabel, s.subject, s.level].filter(Boolean).join(' · ');
  return `<!DOCTYPE html><html lang="he" dir="rtl"><head><meta charset="utf-8"><title>${s.title}</title><style>${CSS}</style></head><body>
<header><h1>${s.title}</h1><div class="sub">${sub}</div></header>
<div class="name"><span>שם:</span><span>תאריך:</span></div>
${s.intro ? `<p class="intro">${s.intro}</p>` : ''}
<div class="qs ${s.cols === 2 ? 'c2' : 'c1'}${s.tall ? ' tall' : ''}">${qs.map((q, i) => `<div class="q${q.cls ? ' ' + q.cls : ''}"><div class="qh"><span class="n">${i + 1}</span><div class="qt">${q.pts ? `<span class="pts">(${q.pts} נקודות)</span> ` : ''}${q.q}</div>${q.fig || ''}</div><div class="work"></div></div>`).join('\n')}</div>
</body></html>`;
}

/** קובץ התשובות: אותה כותרת עם "תשובות", בלי שורת שם ותאריך. */
function answersHtml(s, qs) {
  const sub = [`כיתה ${s.grade}`, s.subject, s.level].filter(Boolean).join(' · ');
  const longAns = qs.some(q => q.a.length > 160);
  return `<!DOCTYPE html><html lang="he" dir="rtl"><head><meta charset="utf-8"><title>${s.title} - תשובות</title><style>${CSS}</style></head><body>
<header><h1>${s.title} - תשובות</h1><div class="sub">${sub}</div></header>
<div class="as ${longAns ? 'wide' : ''}">${qs.map((q, i) => `<div class="a"><span class="n">${i + 1}</span><div>${q.a}</div></div>`).join('\n')}</div>
</body></html>`;
}

const root = path.resolve(__dirname, '..', '..');
const outDir = path.join(root, 'public', 'worksheets');
const tmpDir = path.join(root, 'tools', 'worksheets', 'out');
module.exports = { sheets };
if (require.main === module) {
fs.mkdirSync(outDir, { recursive: true });
fs.mkdirSync(tmpDir, { recursive: true });
const only = process.argv.find(a => a.startsWith('--only='))?.slice(7);
const htmlOnly = process.argv.includes('--html-only');
const edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';

const manifest = [];
const size = file => { const p = path.join(outDir, file); return fs.existsSync(p) ? fs.statSync(p).size : 0; };
// HTML → PDF (ה-HTML נשמר תמיד, ה-PDF רק בלי --html-only)
const print = (name, doc, pdf) => {
  const hp = path.join(tmpDir, `${name}.html`);
  fs.writeFileSync(hp, doc);
  if (pdf) execFileSync(edge, ['--headless=new', '--disable-gpu', '--no-pdf-header-footer', `--user-data-dir=${path.join(tmpDir, 'edge-profile')}`, `--print-to-pdf=${path.join(outDir, name + '.pdf')}`, 'file:///' + hp.replace(/\\/g, '/')], { stdio: 'ignore', timeout: 60000 });
};
for (const s of sheets) {
  const qs = s.gen(rng(s.seed));
  const file = `${s.id}.pdf`, answers = `${s.id}-answers.pdf`;
  const pdf = !htmlOnly && (!only || s.id.startsWith(only));
  print(s.id, html(s, qs), pdf);
  print(`${s.id}-answers`, answersHtml(s, qs), pdf);
  manifest.push({ id: s.id, grade: s.grade, field: s.field, subject: s.subject, title: s.title, level: s.level, file, answers, questions: qs.length, size: size(file), answersSize: size(answers) });
}
fs.writeFileSync(path.join(tmpDir, 'manifest.json'), JSON.stringify(manifest, null, 1));
console.log(`${manifest.length} sheets, ${manifest.reduce((s, x) => s + x.questions, 0)} questions`);

}
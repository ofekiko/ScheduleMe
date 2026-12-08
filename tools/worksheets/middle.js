// נושאים לכיתות ז'-י'. כל מחולל מחזיר רשימת שאלות { q, a } (HTML), והתשובות מחושבות בקוד.
const L = require('./lib');
const G = require('./figs');
const { F, m, num, par, frac, sup, poly, polyc, xpa, lin, dec, gcd, lcm, MINUS } = L;
const X = (k, v = 'x') => poly([[k, 1]], v); // kx

const T = {};

// ---------- כיתה ז' ----------
T.signedAdd = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 20; i++) {
    if (lvl === 'בסיסי') {
      const a = r.nz(-20, 20), b = r.nz(-20, 20), op = r.pick(['+', MINUS]);
      const ans = op === '+' ? a + b : a - b;
      out.push({ q: m(`${num(a)} ${op} ${par(b)}`), a: m(num(ans)) });
    } else {
      const a = r.nz(-40, 40), b = r.nz(-40, 40), c = r.nz(-40, 40);
      const o1 = r.pick(['+', MINUS]), o2 = r.pick(['+', MINUS]);
      let ans = o1 === '+' ? a + b : a - b; ans = o2 === '+' ? ans + c : ans - c;
      out.push({ q: m(`${num(a)} ${o1} ${par(b)} ${o2} ${par(c)}`), a: m(num(ans)) });
    }
  }
  return out;
};

T.signedMul = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 20; i++) {
    const a = r.nz(-12, 12), b = r.nz(-12, 12);
    if (lvl === 'בסיסי') {
      if (i % 2 === 0) out.push({ q: m(`${num(a)} · ${par(b)}`), a: m(num(a * b)) });
      else out.push({ q: m(`${num(a * b)} : ${par(b)}`), a: m(num(a)) });
    } else {
      const c = r.nz(-6, 6);
      if (i % 2 === 0) out.push({ q: m(`${num(a)} · ${par(b)} · ${par(c)}`), a: m(num(a * b * c)) });
      else out.push({ q: m(`${num(a * b * c)} : ${par(b)} : ${par(c)}`), a: m(num(a)) });
    }
  }
  return out;
};

T.order = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 16; i++) {
    const t = i % 4;
    let q, a;
    if (lvl === 'בסיסי') {
      const x = r.ri(2, 12), y = r.ri(2, 9), z = r.ri(2, 9), w = r.ri(2, 9);
      if (t === 0) { q = `${x} + ${y} · ${z}`; a = x + y * z; }
      else if (t === 1) { q = `(${x} + ${y}) · ${z}`; a = (x + y) * z; }
      else if (t === 2) { const k = r.ri(2, 9); q = `${x * 3} ${MINUS} ${y * k} : ${y}`; a = x * 3 - k; }
      else { q = `${x} · ${y} ${MINUS} ${z} · ${w}`; a = x * y - z * w; }
    } else {
      const x = r.nz(-9, 9), y = r.nz(-9, 9), z = r.ri(2, 6);
      if (t === 0) { q = `${sup(par(x), 2)} ${MINUS} ${par(y)} · ${z}`; a = x * x - y * z; }
      else if (t === 1) { const k = r.nz(-5, 5); q = `${sup(`(${num(x * z)} ${MINUS} ${par(y * z)})`, 2)} : ${sup(z, 2)}`; a = ((x * z - y * z) ** 2) / (z * z); void k; }
      else if (t === 2) { q = `${par(x)} · (${num(y)} + ${z}) ${MINUS} ${sup(2, 3)}`; a = x * (y + z) - 8; }
      else { const k = r.nz(-6, 6); q = `${num(k * z)} : ${par(z)} + ${par(x)} · ${par(y)}`; a = k + x * y; }
    }
    out.push({ q: m(q), a: m(num(a)) });
  }
  return out;
};

T.collect = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    const vars = lvl === 'בסיסי' ? ['x', ''] : ['x', 'y', ''];
    const n = lvl === 'בסיסי' ? 4 : 6;
    let terms, sums;
    do {
      terms = []; sums = {};
      for (let k = 0; k < n; k++) {
        const v = vars[k % vars.length];
        const c = r.nz(-9, 9);
        terms.push([c, v, v ? 1 : 0]);
        sums[v] = (sums[v] || 0) + c;
      }
    } while (Object.values(sums).every(s => s === 0));
    const shown = r.shuffle(terms);
    const ans = vars.map(v => [sums[v], v, v ? 1 : 0]);
    out.push({ q: m(poly(shown)), a: m(poly(ans)) });
  }
  return out;
};

T.linEq = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    const x = r.ri(-10, 10);
    if (lvl === 'בסיסי') {
      const a = r.nz(-9, 9), b = r.ri(-20, 20);
      out.push({ q: m(`${lin(a, b)} = ${num(a * x + b)}`), a: m(`x = ${num(x)}`) });
    } else if (i % 2 === 0) {
      const a = r.nz(-6, 6), b = r.nz(-8, 8); let c; do c = r.nz(-6, 6); while (c === a);
      const d = a * (x + b) - c * x;
      out.push({ q: m(`${a === 1 ? '' : a === -1 ? MINUS : num(a)}(${xpa(b)}) = ${lin(c, d)}`), a: m(`x = ${num(x)}`) });
    } else {
      const a = r.nz(-9, 9), b = r.ri(-15, 15); let c; do c = r.nz(-9, 9); while (c === a);
      const d = a * x + b - c * x;
      out.push({ q: m(`${lin(a, b)} = ${lin(c, d)}`), a: m(`x = ${num(x)}`) });
    }
  }
  return out;
};

T.percent = (r, lvl) => {
  const out = [];
  const ps = [5, 10, 15, 20, 25, 30, 40, 50, 75];
  const items = [['חולצה', 'החולצה'], ['זוג נעליים', 'זוג הנעליים'], ['תיק', 'התיק'], ['מעיל', 'המעיל'], ['ספר', 'הספר'], ['אוזניות', 'האוזניות'], ['משחק מחשב', 'משחק המחשב'], ['שעון', 'השעון']];
  const nT = lvl === 'בסיסי' ? 6 : 8;
  for (let i = 0; i < 16; i++) {
    const t = i % nT;
    const p = r.pick(ps), N = 20 * r.ri(2, 25), [it, itD] = r.pick(items);
    if (t === 0) out.push({ q: `כמה הם ${m(p + '%')} מתוך ${m(N)}?`, a: m(num(p * N / 100)) });
    else if (t === 1) out.push({ q: `מחיר ${it} היה ${m(N)} ₪ והוא הוזל ב-${m(p + '%')}. מה המחיר החדש?`, a: m(num(N * (100 - p) / 100)) + ' ₪' });
    else if (t === 2) out.push({ q: `מחיר ${it} היה ${m(N)} ₪ והוא התייקר ב-${m(p + '%')}. מה המחיר החדש?`, a: m(num(N * (100 + p) / 100)) + ' ₪' });
    else if (t === 3) {
      const B = r.pick([20, 25, 40, 50, 80, 200, 400]); const A = B * p / 100;
      if (!Number.isInteger(A)) { i--; continue; }
      out.push({ q: `${m(A)} מתוך ${m(B)} הם כמה אחוזים?`, a: m(p + '%') });
    } else if (t === 4) {
      const [who, what, verb] = r.pick([['בשכבה', 'תלמידים', 'הגיעו לטיול'], ['בבית הספר', 'תלמידים', 'נרשמו לחוגים'], ['באולם', 'צופים', 'נשארו עד סוף ההופעה'], ['בסקר', 'משתתפים', 'ענו שהם אוהבים מתמטיקה']]);
      out.push({ q: `${who} יש ${m(N)} ${what}, ו-${m(p + '%')} מהם ${verb}. כמה לא ${verb}?`, a: m(num(N * (100 - p) / 100)) });
    } else if (t === 5) {
      const A0 = 100 * r.ri(20, 90); const q = r.pick([5, 10, 15, 20, 25]);
      const [who, up] = r.pick([['המשכורת של דני', 'עלתה'], ['שכר הדירה', 'עלה'], ['מחיר המנוי לחדר הכושר', 'עלה'], ['דמי הכיס החודשיים של מיכל', 'עלו']]);
      if (A0 * q % 100) { i--; continue; }
      out.push({ q: `${who} ${up} מ-${m(A0)} ₪ ל-${m(A0 * (100 + q) / 100)} ₪. בכמה אחוזים ${up}?`, a: m(q + '%') });
    } else if (t === 6) {
      const M = N * (100 - p) / 100;
      out.push({ q: `אחרי הנחה של ${m(p + '%')} מחיר ${itD} הוא ${m(M)} ₪. מה היה המחיר לפני ההנחה?`, a: m(num(N)) + ' ₪' });
    } else {
      const p1 = r.pick([10, 20, 25, 50]), p2 = r.pick([10, 20, 25, 50]);
      const net = (100 + p1) * (100 - p2) / 100 - 100;
      const word = net > 0 ? `עלייה של ${m(dec(net) + '%')}` : net < 0 ? `ירידה של ${m(dec(-net) + '%')}` : 'אין שינוי';
      out.push({ q: `מחיר ${it} התייקר ב-${m(p1 + '%')} ואחר כך הוזל ב-${m(p2 + '%')}. מה השינוי הכולל באחוזים?`, a: word });
    }
  }
  return out;
};

T.ratio = (r) => {
  const out = [];
  const pairs = [['דנה', 'יואב'], ['נועה', 'איתי'], ['מאיה', 'עומר'], ['שירה', 'אורי'], ['תמר', 'רון']];
  const things = ['סוכריות', 'קלפים', 'מדבקות', 'גולות', 'שקלים'];
  const ingr = ['כפות סוכר', 'כוסות קמח', 'כוסות חלב', 'כפיות שמרים'];
  for (let i = 0; i < 15; i++) {
    const t = i % 5;
    if (t === 0) {
      const a = r.ri(1, 9), b = r.ri(2, 9), k = r.ri(2, 8);
      out.push({ q: `מצאו את ${m('x')}: ${m(`${frac(a, b)} = ${frac('x', b * k)}`)}`, a: m(`x = ${a * k}`) });
    } else if (t === 1) {
      const a = r.ri(1, 7), b = r.ri(1, 7), k = r.ri(3, 12);
      if (a === b) { i--; continue; }
      const [p1, p2] = r.pick(pairs), th = r.pick(things);
      out.push({ q: `מחלקים ${m((a + b) * k)} ${th} בין ${p1} ל${p2} ביחס ${m(`${a} : ${b}`)}. כמה מקבל כל אחד?`, a: `${p1} ${m(a * k)}, ${p2} ${m(b * k)}` });
    } else if (t === 2) {
      const d = r.ri(2, 15);
      const pl = r.pick(['שתי ערים', 'שני כפרים', 'שתי תחנות רכבת', 'שני הרים']);
      out.push({ q: `במפה בקנה מידה ${m('1 : 100,000')} המרחק בין ${pl} הוא ${m(d)} ס"מ. מה המרחק האמיתי בק"מ?`, a: m(d) + ' ק"מ' });
    } else if (t === 3) {
      const p = r.pick([2, 3, 4, 5]), q = r.ri(2, 6), k = r.ri(2, 4), g = r.pick(ingr);
      out.push({ q: `מתכון ל-${m(p)} אנשים דורש ${m(q * p)} ${g}. כמה ${g} צריך ל-${m(p * k)} אנשים?`, a: m(q * p * k) });
    } else {
      const [w, job, unit, rel] = r.pick([['פועלים', 'צובעים בית', 'ימים', 'שעובדים'], ['פועלים', 'בונים גדר', 'ימים', 'שעובדים'], ['מכונות', 'מדפיסות הזמנה גדולה', 'שעות', 'שעובדות']]);
      const a = r.ri(2, 6), b = r.ri(2, 8), days = r.pick([2, 3, 4, 6, 12]) * b;
      if (a === b || (a * days) % b) { i--; continue; }
      out.push({ q: `${m(a)} ${w} ${job} ב-${m(days)} ${unit}. בכמה ${unit} יעשו את אותה עבודה ${m(b)} ${w} ${rel} באותו קצב?`, a: m(a * days / b) + ' ' + unit });
    }
  }
  return out;
};

T.angles = (r) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const t = i % 4, a = r.ri(20, 160);
    if (t === 0) out.push({ q: `אחת משתי זוויות צמודות שווה ל-${m(a + '°')}. מה גודל הזווית השנייה?`, a: m(180 - a + '°'), fig: G.adjacent(a, a, '?') });
    else if (t === 1) out.push({ q: `זווית אחת שווה ל-${m(a + '°')}. מה גודל הזווית הקודקודית לה?`, a: m(a + '°'), fig: G.vertical(a, a, '?') });
    else if (t === 2) {
      const b = r.ri(20, 80), c = r.ri(20, 160 - b - 10);
      out.push({ q: `במשולש שתי זוויות הן ${m(b + '°')} ו-${m(c + '°')}. מה גודל הזווית השלישית?`, a: m(180 - b - c + '°'), fig: G.triByAngles(b, c, ['?', b, c]) });
    } else {
      const top = 2 * r.ri(10, 80);
      out.push({ q: `במשולש שווה שוקיים זווית הראש היא ${m(top + '°')}. מה גודל כל אחת מזוויות הבסיס?`, a: m((180 - top) / 2 + '°'), fig: G.triByAngles((180 - top) / 2, (180 - top) / 2, [top, '?', '?']) });
    }
  }
  return out;
};

// ---------- כיתה ח' ----------
T.distribute = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    if (lvl === 'בסיסי') {
      const a = r.nz(-8, 8), b = r.nz(-6, 6), c = r.nz(-9, 9);
      const lead = a === 1 ? '' : a === -1 ? MINUS : num(a);
      out.push({ q: m(`${lead}(${lin(b, c)})`), a: m(lin(a * b, a * c)) });
    } else if (i % 2 === 0) {
      const p = r.nz(-9, 9), q = r.nz(-9, 9);
      out.push({ q: m(`(${xpa(p)})(${xpa(q)})`), a: m(polyc([1, p + q, p * q])) });
    } else {
      const a = r.nz(-4, 5), b = r.nz(-7, 7), c = r.nz(-4, 5), d = r.nz(-7, 7);
      out.push({ q: m(`(${lin(a, b)})(${lin(c, d)})`), a: m(polyc([a * c, a * d + b * c, b * d])) });
    }
  }
  return out;
};

T.fracEq = (r) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const t = i % 3;
    if (t === 0) {
      const a = r.ri(2, 9), b = r.ri(-10, 10), x = a * r.ri(-6, 6);
      out.push({ q: m(`${frac('x', a)} ${b < 0 ? MINUS : '+'} ${Math.abs(b)} = ${num(x / a + b)}`), a: m(`x = ${num(x)}`) });
    } else if (t === 1) {
      const a = r.ri(2, 8), b = r.nz(-9, 9), c = r.nz(-8, 8), x = a * c - b;
      out.push({ q: m(`${frac(xpa(b), a)} = ${num(c)}`), a: m(`x = ${num(x)}`) });
    } else {
      const a = r.ri(2, 6); let b; do b = r.ri(2, 6); while (b === a);
      const x = lcm(a, b) * r.nz(-4, 4);
      out.push({ q: m(`${frac('x', a)} + ${frac('x', b)} = ${num(x / a + x / b)}`), a: m(`x = ${num(x)}`) });
    }
  }
  return out;
};

T.powers = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 16; i++) {
    if (lvl === 'בסיסי') {
      const t = i % 4;
      if (t === 0) { const b = r.ri(2, 5), e = r.ri(2, 4); out.push({ q: m(sup(b, e)), a: m(num(b ** e)) }); }
      else if (t === 1) { const b = r.nz(-4, -1), e = r.ri(2, 5); out.push({ q: m(sup(`(${num(b)})`, e)), a: m(num(b ** e)) }); }
      else if (t === 2) { const e = r.ri(2, 6); out.push({ q: m(sup(10, e)), a: m(num(10 ** e)) }); }
      else { const b = r.ri(2, 30); out.push({ q: m(sup(b, 0)), a: m('1') }); }
    } else {
      const a = r.ri(2, 9), b = r.ri(2, 9), t = i % 4;
      if (t === 0) out.push({ q: m(`${sup('x', a)} · ${sup('x', b)}`), a: m(sup('x', a + b)) });
      else if (t === 1) out.push({ q: m(sup(`(${sup('x', a)})`, b)), a: m(sup('x', a * b)) });
      else if (t === 2) { const s = a + b; out.push({ q: m(`${sup('x', s)} : ${sup('x', b)}`), a: m(sup('x', a)) }); }
      else { const c = r.ri(2, 4), e = r.ri(2, 3); out.push({ q: m(sup(`(${c}${sup('x', a)})`, e)), a: m(`${c ** e}${sup('x', a * e)}`) }); }
    }
  }
  return out;
};

T.linearFn = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const mm = r.nz(-5, 5), b = r.ri(-8, 8);
    const t = i % (lvl === 'בסיסי' ? 3 : 4);
    if (t === 0) {
      const x1 = r.ri(-5, 3), x2 = x1 + r.ri(1, 5);
      out.push({ q: `מצאו את השיפוע של הישר העובר בנקודות ${m(`(${num(x1)}, ${num(mm * x1 + b)})`)} ו-${m(`(${num(x2)}, ${num(mm * x2 + b)})`)}.`, a: m(`m = ${num(mm)}`) });
    } else if (t === 1) {
      const x = r.ri(-5, 5);
      out.push({ q: `נתונה הפונקציה ${m(`y = ${lin(mm, b)}`)}. מה ערך הפונקציה כאשר ${m(`x = ${num(x)}`)}?`, a: m(`y = ${num(mm * x + b)}`) });
    } else if (t === 2) {
      const x = r.ri(-6, 6);
      out.push({ q: `נתונה הפונקציה ${m(`y = ${lin(mm, b)}`)}. עבור איזה ${m('x')} מתקיים ${m(`y = ${num(mm * x + b)}`)}?`, a: m(`x = ${num(x)}`) });
    } else {
      const x1 = r.ri(-5, 3), x2 = x1 + r.ri(1, 5);
      const z = new F(-b, mm);
      out.push({ q: `מצאו את משוואת הישר העובר בנקודות ${m(`(${num(x1)}, ${num(mm * x1 + b)})`)} ו-${m(`(${num(x2)}, ${num(mm * x2 + b)})`)}, ואת נקודות החיתוך שלו עם הצירים.`, a: `${m(`y = ${lin(mm, b)}`)}; עם ציר ${m('y')}: ${m(`(0, ${num(b)})`)}; עם ציר ${m('x')}: ${m(`(${z.html()}, 0)`)}` });
    }
  }
  return out;
};

T.system = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 10; i++) {
    const x = r.ri(-6, 6), y = r.ri(-6, 6);
    let a, b, c, d;
    if (lvl === 'בסיסי') { a = 1; b = r.pick([1, -1]); c = r.nz(-4, 4); d = r.nz(-4, 4); }
    else { a = r.nz(-5, 5); b = r.nz(-5, 5); c = r.nz(-5, 5); d = r.nz(-5, 5); }
    if (a * d - b * c === 0) { i--; continue; }
    const e1 = poly([[a, 'x', 1], [b, 'y', 1]]) + ' = ' + num(a * x + b * y);
    const e2 = poly([[c, 'x', 1], [d, 'y', 1]]) + ' = ' + num(c * x + d * y);
    out.push({ q: `<div class="sys">${m(e1)}<br>${m(e2)}</div>`, a: m(`x = ${num(x)}, y = ${num(y)}`) });
  }
  return out;
};

T.wordEq = (r) => {
  const out = [];
  const shop = [['מחברת', 'עט', 'מחברות', 'עטים'], ['ספר', 'מחברת', 'ספרים', 'מחברות'], ['כרטיס לקולנוע', 'ארטיק', 'כרטיסים לקולנוע', 'ארטיקים'], ['כריך', 'בקבוק מיץ', 'כריכים', 'בקבוקי מיץ']];
  const fam = [(k, n, j) => `אבא מבוגר פי ${m(k)} מבנו. בעוד ${m(n)} שנים הוא יהיה מבוגר ממנו פי ${m(j)}.`, (k, n, j) => `אמא מבוגרת פי ${m(k)} מבתה. בעוד ${m(n)} שנים היא תהיה מבוגרת ממנה פי ${m(j)}.`, (k, n, j) => `סבא מבוגר פי ${m(k)} מנכדו. בעוד ${m(n)} שנים הוא יהיה מבוגר ממנו פי ${m(j)}.`];
  const famL = [['הבן', 'האב'], ['הבת', 'האם'], ['הנכד', 'הסבא']];
  for (let i = 0; i < 16; i++) {
    const t = i % 8;
    if (t === 0) { const b = r.ri(5, 40), a = b + r.ri(2, 30); out.push({ q: `סכום שני מספרים הוא ${m(a + b)} וההפרש ביניהם ${m(a - b)}. מצאו את המספרים.`, a: `${m(a)} ו-${m(b)}` }); }
    else if (t === 1) { const k = r.ri(2, 5), b = r.ri(3, 20); out.push({ q: `מספר אחד גדול פי ${m(k)} ממספר שני, וסכומם ${m(b * (k + 1))}. מצאו את המספרים.`, a: `${m(b * k)} ו-${m(b)}` }); }
    else if (t === 2) {
      const k = 3, j = 2;
      const fi = r.ri(0, 2), kk = fi === 2 ? 5 : k, jj = fi === 2 ? 3 : j, n = fi === 2 ? r.ri(10, 14) : r.ri(9, 14), ss = n * (jj - 1) / (kk - jj);
      if (!Number.isInteger(ss)) { i--; continue; }
      out.push({ q: `${fam[fi](kk, n, jj)} בני כמה הם היום?`, a: `${famL[fi][0]} ${m(ss)}, ${famL[fi][1]} ${m(kk * ss)}` });
    } else if (t === 3) {
      const y = r.ri(3, 9), x = y + r.ri(2, 8), A = 3 * x + 2 * y;
      const [X, Y, Xs, Ys] = r.pick(shop);
      out.push({ q: `${X} עולה ${m(x - y)} ₪ יותר מ${Y}. 3 ${Xs} ו-2 ${Ys} עולים יחד ${m(A)} ₪. כמה עולה כל אחד?`, a: `${X} ${m(x)} ₪, ${Y} ${m(y)} ₪` });
    } else if (t === 4) {
      const w = r.ri(3, 15), d = r.ri(2, 10);
      out.push({ q: `אורך מלבן גדול ב-${m(d)} ס"מ מרוחבו, והיקפו ${m(2 * (2 * w + d))} ס"מ. מה אורך ומה רוחב המלבן?`, a: `רוחב ${m(w)} ס"מ, אורך ${m(w + d)} ס"מ` });
    } else if (t === 5) {
      const n = r.ri(-5, 40);
      out.push({ q: `סכום שלושה מספרים שלמים עוקבים הוא ${m(3 * n + 3)}. מצאו אותם.`, a: m(`${num(n)}, ${num(n + 1)}, ${num(n + 2)}`) });
    } else if (t === 6) {
      const c = r.ri(3, 25), k = r.ri(2, 20);
      out.push({ q: `בחניון יש ${m(c + k)} כלי רכב, מכוניות ואופנועים, ויש להם יחד ${m(4 * c + 2 * k)} גלגלים. כמה מכוניות וכמה אופנועים יש בחניון?`, a: `${m(c)} מכוניות, ${m(k)} אופנועים` });
    } else {
      const a = r.ri(3, 15), b = r.ri(3, 15), pa = r.pick([20, 25, 30, 35, 40]), pb = r.pick([45, 50, 60, 70]);
      out.push({ q: `נמכרו ${m(a + b)} כרטיסים להצגה: כרטיס לילד עולה ${m(pa)} ₪ וכרטיס למבוגר ${m(pb)} ₪. ההכנסה הכוללת הייתה ${m(a * pa + b * pb)} ₪. כמה כרטיסים מכל סוג נמכרו?`, a: `${m(a)} לילדים, ${m(b)} למבוגרים` });
    }
  }
  return out;
};

T.area = (r) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const t = i % 6;
    const a = r.ri(3, 15), b = r.ri(3, 15), h = r.ri(2, 12);
    if (t === 0) out.push({ q: `מלבן שאורכו ${m(a)} ס"מ ורוחבו ${m(b)} ס"מ. מה שטחו ומה היקפו?`, a: `שטח ${m(a * b)} סמ"ר, היקף ${m(2 * (a + b))} ס"מ`, fig: G.rect(a, b, a, b) });
    else if (t === 1) out.push({ q: `משולש שבסיסו ${m(2 * a)} ס"מ והגובה לבסיס ${m(h)} ס"מ. מה שטחו?`, a: `${m(a * h)} סמ"ר`, fig: G.triHeight(2 * a, h, 2 * a, h) });
    else if (t === 2) out.push({ q: `מקבילית שצלעה ${m(a)} ס"מ והגובה לצלע זו ${m(h)} ס"מ. מה שטחה?`, a: `${m(a * h)} סמ"ר`, fig: G.parallelogram(a, h, a, h) });
    else if (t === 3) { const hh = 2 * r.ri(1, 6); out.push({ q: `טרפז שבסיסיו ${m(a)} ס"מ ו-${m(b)} ס"מ וגובהו ${m(hh)} ס"מ. מה שטחו?`, a: `${m((a + b) * hh / 2)} סמ"ר`, fig: G.trapezoid(a, b, hh, a, b, hh) }); }
    else if (t === 4) { const s = r.ri(2, 20); out.push({ q: `ריבוע שהיקפו ${m(4 * s)} ס"מ. מה שטחו?`, a: `${m(s * s)} סמ"ר` }); }
    else { const rr = r.ri(2, 10); out.push({ q: `מעגל שרדיוסו ${m(rr)} ס"מ. מה שטחו ומה היקפו? (אפשר להשאיר עם ${m('π')})`, a: `שטח ${m(`${rr * rr}π ≈ ${dec(Math.PI * rr * rr)}`)} סמ"ר, היקף ${m(`${2 * rr}π ≈ ${dec(2 * Math.PI * rr)}`)} ס"מ`, fig: G.circle(rr) }); }
  }
  return out;
};

// ---------- כיתה ט' ----------
T.shortMult = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    const t = i % 3;
    if (lvl === 'בסיסי') {
      const a = r.ri(1, 12);
      if (t === 0) out.push({ q: m(sup(`(x + ${a})`, 2)), a: m(polyc([1, 2 * a, a * a])) });
      else if (t === 1) out.push({ q: m(sup(`(x ${MINUS} ${a})`, 2)), a: m(polyc([1, -2 * a, a * a])) });
      else out.push({ q: m(`(x + ${a})(x ${MINUS} ${a})`), a: m(polyc([1, 0, -a * a])) });
    } else {
      const p = r.ri(2, 6), q = r.nz(-9, 9);
      if (t === 0) out.push({ q: m(sup(`(${lin(p, q)})`, 2)), a: m(polyc([p * p, 2 * p * q, q * q])) });
      else if (t === 1) { const k = r.ri(1, 5); out.push({ q: m(sup(`(${poly([[p, 'x', 1], [-k, 'y', 1]])})`, 2)), a: m(poly([[p * p, 'x', 2], [-2 * p * k, 'xy', 1], [k * k, 'y', 2]])) }); }
      else { const k = r.ri(1, 9); out.push({ q: m(`(${p}x + ${k})(${p}x ${MINUS} ${k})`), a: m(polyc([p * p, 0, -k * k])) }); }
    }
  }
  return out;
};

T.factor = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    const p = r.nz(-9, 9); let q; do q = r.nz(-9, 9); while (q === -p);
    if (lvl === 'בסיסי') {
      const t = i % 3;
      if (t === 0) out.push({ q: m(polyc([1, p + q, p * q])), a: m(`(${xpa(p)})(${xpa(q)})`) });
      else if (t === 1) { const k = r.ri(2, 9), c = r.nz(-9, 9); out.push({ q: m(polyc([k, k * c, 0])), a: m(`${k}x(${xpa(c)})`) }); }
      else { const k = r.ri(1, 12); out.push({ q: m(polyc([1, 0, -k * k])), a: m(`(x ${MINUS} ${k})(x + ${k})`) }); }
    } else {
      const k = r.ri(2, 4);
      if (i % 2 === 0) out.push({ q: m(polyc([k, k * (p + q), k * p * q])), a: m(`${k}(${xpa(p)})(${xpa(q)})`) });
      else { const a = r.ri(2, 5), b = r.ri(1, 9); out.push({ q: m(polyc([a * a, 0, -b * b])), a: m(`(${a}x ${MINUS} ${b})(${a}x + ${b})`) }); }
    }
  }
  return out;
};

T.quadEq = (r, lvl) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    const p = r.ri(-8, 8); let q; do q = r.ri(-8, 8); while (q === p);
    const sol = [p, q].sort((u, v) => u - v);
    if (lvl === 'בסיסי') {
      if (i % 4 === 3) { const k = r.ri(1, 12); out.push({ q: m(`${sup('x', 2)} = ${k * k}`), a: m(`x = ±${k}`) }); }
      else out.push({ q: m(`${polyc([1, -(p + q), p * q])} = 0`), a: m(`x = ${num(sol[0])}, x = ${num(sol[1])}`) });
    } else {
      const t = i % 3;
      if (t === 0) { const a = r.nz(-4, 4); out.push({ q: m(`${polyc([a, -a * (p + q), a * p * q])} = 0`), a: m(`x = ${num(sol[0])}, x = ${num(sol[1])}`) }); }
      else if (t === 1) {
        // שורש שברי: (ax − b)(x − q)
        const a = r.ri(2, 5), b = r.nz(-7, 7); if (gcd(a, b) !== 1) { i--; continue; }
        const f1 = new F(b, a);
        out.push({ q: m(`${polyc([a, -(b + a * q), b * q])} = 0`), a: m(`x = ${f1.html()}, x = ${num(q)}`) });
      } else {
        const k = r.nz(-9, 9);
        out.push({ q: m(`${polyc([1, -k, 0])} = 0`), a: m(`x = 0, x = ${num(k)}`) });
      }
    }
  }
  return out;
};

T.quadFn = (r) => {
  const out = [];
  for (let i = 0; i < 8; i++) {
    const p = r.ri(-6, 4); const q = p + 2 * r.ri(1, 4); const a = r.pick([1, -1, 2, -2]);
    const B = -a * (p + q), C = a * p * q; const vx = (p + q) / 2, vy = a * (vx - p) * (vx - q);
    out.push({
      q: `נתונה הפרבולה ${m(`y = ${polyc([a, B, C])}`)}. מצאו: א. נקודות חיתוך עם הצירים. ב. קודקוד הפרבולה. ג. האם הקודקוד הוא מקסימום או מינימום?`,
      a: `א. ציר ${m('x')}: ${m(`(${num(p)}, 0), (${num(q)}, 0)`)}; ציר ${m('y')}: ${m(`(0, ${num(C)})`)}. ב. ${m(`(${num(vx)}, ${num(vy)})`)}. ג. ${a > 0 ? 'מינימום' : 'מקסימום'}`
    });
  }
  return out;
};

const TRIPLES = [[3, 4, 5], [5, 12, 13], [8, 15, 17], [7, 24, 25], [6, 8, 10], [9, 12, 15], [20, 21, 29], [9, 40, 41]];
T.pythag = (r) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const [a, b, c] = r.pick(TRIPLES); const k = r.ri(1, 3);
    const t = i % 3;
    if (t === 0) out.push({ q: `במשולש ישר זווית אורכי הניצבים הם ${m(a * k)} ו-${m(b * k)}. מה אורך היתר?`, a: m(c * k), fig: G.rightTri(b, a, { base: b * k, leg: a * k, hyp: '?' }) });
    else if (t === 1) out.push({ q: `במשולש ישר זווית היתר ${m(c * k)} ואחד הניצבים ${m(a * k)}. מה אורך הניצב השני?`, a: m(b * k), fig: G.rightTri(b, a, { base: '?', leg: a * k, hyp: c * k }) });
    else out.push({ q: `מלבן שצלעותיו ${m(a * k)} ס"מ ו-${m(b * k)} ס"מ. מה אורך האלכסון שלו?`, a: m(c * k) + ' ס"מ', fig: G.rect(b, a, b * k, a * k, '?') });
  }
  return out;
};

T.roots = (r) => {
  const out = [];
  const free = [2, 3, 5, 6, 7];
  for (let i = 0; i < 16; i++) {
    const t = i % 4;
    if (t === 0) { const k = r.ri(2, 15); out.push({ q: m(`√${k * k}`), a: m(k) }); }
    else if (t === 1) { const k = r.ri(2, 6), s = r.pick(free); out.push({ q: `פשטו: ${m(`√${k * k * s}`)}`, a: m(`${k}√${s}`) }); }
    else if (t === 2) { const s = r.pick(free), a = r.ri(1, 6), b = r.ri(1, 6); out.push({ q: `פשטו: ${m(`${a}√${s} + ${b}√${s}`)}`, a: m(`${a + b}√${s}`) }); }
    else { const a = r.ri(2, 9), b = r.ri(2, 9); out.push({ q: m(`√${a * a} · √${b * b}`), a: m(a * b) }); }
  }
  return out;
};

T.linIneq = (r) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    const a = r.nz(-6, 6), b = r.ri(-12, 12), x0 = r.ri(-8, 8);
    const c = a * x0 + b;
    const ops = ['<', '>', '≤', '≥']; const op = r.pick(ops);
    const flip = { '<': '>', '>': '<', '≤': '≥', '≥': '≤' };
    const res = a > 0 ? op : flip[op];
    out.push({ q: m(`${lin(a, b)} ${op} ${num(c)}`), a: m(`x ${res} ${num(x0)}`) });
  }
  return out;
};

// ---------- כיתה י' ----------
T.quadIneq = (r) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const p = r.ri(-7, 5); const q = p + r.ri(1, 7); const a = r.pick([1, -1]);
    const op = r.pick(['<', '>', '≤', '≥']);
    const between = (a > 0) === (op === '<' || op === '≤');
    const strict = op === '<' || op === '>';
    const lt = strict ? '<' : '≤';
    const ans = between ? m(`${num(p)} ${lt} x ${lt} ${num(q)}`) : `${m(`x ${lt} ${num(p)}`)} או ${m(`x ${strict ? '>' : '≥'} ${num(q)}`)}`;
    out.push({ q: m(`${polyc([a, -a * (p + q), a * p * q])} ${op} 0`), a: ans });
  }
  return out;
};

T.lineParabola = (r) => {
  const out = [];
  for (let i = 0; i < 8; i++) {
    const b = r.ri(-4, 4), c = r.ri(-6, 6); const r1 = r.ri(-4, 3), r2 = r1 + r.ri(1, 5);
    const mm = b + r1 + r2, k = c - r1 * r2;
    const f = x => x * x + b * x + c;
    out.push({ q: `מצאו את נקודות החיתוך של הפרבולה ${m(`y = ${polyc([1, b, c])}`)} והישר ${m(`y = ${lin(mm, k)}`)}.`, a: m(`(${num(r1)}, ${num(f(r1))}), (${num(r2)}, ${num(f(r2))})`) });
  }
  return out;
};

T.trigRight = (r) => {
  const out = [];
  const rad = d => d * Math.PI / 180;
  for (let i = 0; i < 12; i++) {
    const ang = r.ri(15, 75), s = r.ri(4, 20);
    const t = i % 4;
    if (t === 0) out.push({ q: `במשולש ישר זווית היתר ${m(s)} ס"מ וזווית חדה ${m(ang + '°')}. מה אורך הניצב שמול הזווית?`, a: m(`≈ ${dec(s * Math.sin(rad(ang)))}`) + ' ס"מ', fig: G.rightTri(1 / Math.tan(rad(ang)), 1, { hyp: s, ang, leg: '?' }) });
    else if (t === 1) out.push({ q: `במשולש ישר זווית הניצב שליד זווית של ${m(ang + '°')} הוא ${m(s)} ס"מ. מה אורך הניצב שמול הזווית?`, a: m(`≈ ${dec(s * Math.tan(rad(ang)))}`) + ' ס"מ', fig: G.rightTri(1 / Math.tan(rad(ang)), 1, { base: s, ang, leg: '?' }) });
    else if (t === 2) { const [a, b, c] = r.pick(TRIPLES); out.push({ q: `במשולש ישר זווית הניצבים ${m(a)} ו-${m(b)}. מה גודל הזווית שמול הניצב ${m(a)}?`, a: m(`≈ ${dec(Math.atan(a / b) * 180 / Math.PI, 1)}°`), fig: G.rightTri(b, a, { base: b, leg: a, ang: '?' }) }); void c; }
    else out.push({ q: `במשולש ישר זווית הניצב שליד זווית של ${m(ang + '°')} הוא ${m(s)} ס"מ. מה אורך היתר?`, a: m(`≈ ${dec(s / Math.cos(rad(ang)))}`) + ' ס"מ', fig: G.rightTri(1 / Math.tan(rad(ang)), 1, { base: s, ang, hyp: '?' }) });
  }
  return out;
};

T.analyticLine = (r) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const t = i % 4;
    if (t === 0) { const x1 = r.ri(-8, 8), y1 = r.ri(-8, 8), dx = 2 * r.ri(-4, 4), dy = 2 * r.ri(-4, 4); out.push({ q: `מצאו את אמצע הקטע שקצותיו ${m(`A(${num(x1)}, ${num(y1)})`)} ו-${m(`B(${num(x1 + dx)}, ${num(y1 + dy)})`)}.`, a: m(`(${num(x1 + dx / 2)}, ${num(y1 + dy / 2)})`) }); }
    else if (t === 1) { const [a, b, c] = r.pick(TRIPLES.slice(0, 5)); const x1 = r.ri(-5, 5), y1 = r.ri(-5, 5); const sx = r.pick([1, -1]), sy = r.pick([1, -1]); out.push({ q: `מה המרחק בין הנקודות ${m(`(${num(x1)}, ${num(y1)})`)} ו-${m(`(${num(x1 + sx * a)}, ${num(y1 + sy * b)})`)}?`, a: m(c) }); }
    else if (t === 2) { const mm = r.nz(-4, 4), x1 = r.ri(-5, 5), y1 = r.ri(-5, 5); out.push({ q: `מצאו את משוואת הישר ששיפועו ${m(num(mm))} והעובר בנקודה ${m(`(${num(x1)}, ${num(y1)})`)}.`, a: m(`y = ${lin(mm, y1 - mm * x1)}`) }); }
    else { const mm = r.pick([1, -1, 2, -2, 3, -3]), b = r.ri(-6, 6), x1 = r.ri(-4, 4) * Math.abs(mm), y1 = r.ri(-5, 5); const pm = new F(-1, mm); const bb = new F(y1).sub(pm.mul(x1)); out.push({ q: `מצאו את משוואת הישר המאונך לישר ${m(`y = ${lin(mm, b)}`)} והעובר בנקודה ${m(`(${num(x1)}, ${num(y1)})`)}.`, a: m(`y = ${poly([[pm, 1], [bb, 0]])}`) }); }
  }
  return out;
};

T.vertexForm = (r) => {
  const out = [];
  for (let i = 0; i < 10; i++) {
    const h = r.nz(-6, 6), k = r.ri(-9, 9);
    out.push({ q: `כתבו את ${m(`y = ${polyc([1, -2 * h, h * h + k])}`)} בצורת קודקוד ומצאו את הקודקוד.`, a: `${m(`y = ${sup(`(${xpa(-h)})`, 2)}${k === 0 ? '' : (k < 0 ? ` ${MINUS} ${-k}` : ` + ${k}`)}`)}, קודקוד ${m(`(${num(h)}, ${num(k)})`)}` });
  }
  return out;
};

T.ratEq = (r) => {
  const out = [];
  for (let i = 0; i < 10; i++) {
    const t = i % 2;
    if (t === 0) { const x = r.ri(-6, 8), b = r.nz(-5, 5); if (x + b === 0) { i--; continue; } const c = r.nz(-4, 4); const a = c * (x + b); out.push({ q: m(`${frac(num(a), xpa(b))} = ${num(c)}`), a: m(`x = ${num(x)}`) }); }
    else { const x = r.ri(-6, 8), b = r.nz(-5, 5), d = r.nz(-5, 5); if (x + b === 0 || x + d === 0 || b === d) { i--; continue; } const p = r.nz(-4, 4); const qv = p * (x + d) / (x + b); if (!Number.isInteger(qv) || qv === 0) { i--; continue; } out.push({ q: m(`${frac(num(p), xpa(b))} = ${frac(num(qv), xpa(d))}`), a: m(`x = ${num(x)}`) }); }
  }
  return out;
};

module.exports = { T, TRIPLES };

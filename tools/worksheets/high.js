// נושאים לכיתות י"א-י"ב (3, 4 ו-5 יחידות). התשובות מחושבות בקוד.
const L = require('./lib');
const G = require('./figs');
const { F, m, num, par, frac, sup, poly, polyc, xpa, lin, dec, gcd, MINUS } = L;
const { TRIPLES } = require('./middle');

const H = {};
const rad = d => d * Math.PI / 180;
const choose = (n, k) => { let r = 1; for (let i = 1; i <= k; i++) r = r * (n - k + i) / i; return Math.round(r); };
const pw = (b, e) => (e === 1 ? b : sup(b, e));
// a/(x+c) וכדומה: מקדם לפני סוגריים
const coefPar = (a, inner) => `${a === 1 ? '' : a === -1 ? MINUS : num(a)}(${inner})`;

// ---------- סדרות ----------
H.seqArith = (r, units) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const a1 = r.ri(-10, 20), d = r.nz(-6, 6), t = i % 4;
    const an = n => a1 + (n - 1) * d;
    if (t === 0) { const n = r.ri(8, 40); out.push({ q: `בסדרה חשבונית ${m(`a<sub>1</sub> = ${num(a1)}`)} וההפרש ${m(`d = ${num(d)}`)}. מצאו את ${m(`a<sub>${n}</sub>`)}.`, a: m(num(an(n))) }); }
    else if (t === 1) { const n = r.ri(6, 30); out.push({ q: `בסדרה חשבונית ${m(`a<sub>1</sub> = ${num(a1)}`)} ו-${m(`d = ${num(d)}`)}. מצאו את סכום ${m(n)} האיברים הראשונים.`, a: m(num(n * (2 * a1 + (n - 1) * d) / 2)) }); }
    else if (t === 2) { const k = r.ri(2, 6), j = k + r.ri(2, 8); out.push({ q: `בסדרה חשבונית ${m(`a<sub>${k}</sub> = ${num(an(k))}`)} ו-${m(`a<sub>${j}</sub> = ${num(an(j))}`)}. מצאו את האיבר הראשון ואת ההפרש.`, a: m(`a<sub>1</sub> = ${num(a1)}, d = ${num(d)}`) }); }
    else { const n = r.ri(10, 50); out.push({ q: `בסדרה חשבונית ${m(`a<sub>1</sub> = ${num(a1)}`)} ו-${m(`d = ${num(d)}`)}. מה המקום של האיבר ${m(num(an(n)))} בסדרה?`, a: `המקום ה-${m(n)}` }); }
  }
  // סדרה הנדסית
  for (let i = 0; i < (units >= 5 ? 8 : 6); i++) {
    const a1 = r.pick([1, 2, 3, 4, 5, -2, -3]), q = r.pick([2, 3, -2]), t = i % (units >= 5 ? 4 : 3);
    if (t === 0) { const n = r.ri(4, 7); out.push({ q: `בסדרה הנדסית ${m(`a<sub>1</sub> = ${num(a1)}`)} והמנה ${m(`q = ${num(q)}`)}. מצאו את ${m(`a<sub>${n}</sub>`)}.`, a: m(num(a1 * q ** (n - 1))) }); }
    else if (t === 1) { const n = r.ri(4, 7); out.push({ q: `בסדרה הנדסית ${m(`a<sub>1</sub> = ${num(a1)}`)} ו-${m(`q = ${num(q)}`)}. מצאו את סכום ${m(n)} האיברים הראשונים.`, a: m(num(a1 * (q ** n - 1) / (q - 1))) }); }
    else if (t === 2) { const qq = Math.abs(q); out.push({ q: `בסדרה הנדסית חיובית ${m(`a<sub>2</sub> = ${a1 * qq}`)} ו-${m(`a<sub>4</sub> = ${a1 * qq ** 3}`)}. מצאו את ${m('a<sub>1</sub>')} ואת ${m('q')}.`, a: m(`a<sub>1</sub> = ${Math.abs(a1)}, q = ${qq}`) }); if (a1 < 0) { out.pop(); i--; } }
    else { const a = r.ri(2, 30), qq = r.pick([new F(1, 2), new F(-1, 2), new F(1, 3), new F(2, 3), new F(-1, 3), new F(3, 4)]); out.push({ q: `סדרה הנדסית אינסופית: ${m(`a<sub>1</sub> = ${a}`)}, ${m(`q = ${qq.html()}`)}. מצאו את סכום הסדרה.`, a: m(new F(a).div(new F(1).sub(qq)).html()) }); }
  }
  return out;
};

// ---------- הסתברות וסטטיסטיקה ----------
H.probBasic = (r) => {
  const out = [];
  const ways = s => { let c = 0; for (let a = 1; a <= 6; a++) for (let b = 1; b <= 6; b++) if (a + b === s) c++; return c; };
  for (let i = 0; i < 12; i++) {
    const t = i % 6;
    if (t === 0) { const k = r.ri(1, 5); out.push({ q: `מטילים קובייה הוגנת. מה ההסתברות לקבל מספר גדול מ-${m(k)}?`, a: m(new F(6 - k, 6).html()) }); }
    else if (t === 1) { const s = r.ri(3, 11); out.push({ q: `מטילים שתי קוביות הוגנות. מה ההסתברות שסכום התוצאות יהיה ${m(s)}?`, a: m(new F(ways(s), 36).html()) }); }
    else if (t === 2) { const k = r.ri(1, 3); out.push({ q: `מטילים מטבע הוגן 3 פעמים. מה ההסתברות לקבל בדיוק ${m(k)} פעמים "עץ"?`, a: m(new F(choose(3, k), 8).html()) }); }
    else if (t === 3) { const R = r.ri(2, 9), B = r.ri(2, 9); out.push({ q: `בכד ${m(R)} כדורים אדומים ו-${m(B)} כחולים. מוציאים כדור אחד באקראי. מה ההסתברות שהוא אדום?`, a: m(new F(R, R + B).html()) }); }
    else if (t === 4) { const R = r.ri(2, 8), B = r.ri(2, 8); out.push({ q: `בכד ${m(R)} כדורים אדומים ו-${m(B)} כחולים. מוציאים כדור, מחזירים, ומוציאים שוב. מה ההסתברות ששני הכדורים אדומים?`, a: m(new F(R * R, (R + B) ** 2).html()) }); }
    else { const p = r.pick([10, 20, 30, 40, 60]); out.push({ q: `ההסתברות שיירד גשם מחר היא ${m(p + '%')}. מה ההסתברות שלא יירד גשם?`, a: m((100 - p) + '%') }); }
  }
  return out;
};

H.probAdv = (r, units) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const t = i % (units >= 5 ? 5 : 4);
    if (t === 0) { const R = r.ri(3, 8), B = r.ri(2, 7), N = R + B; out.push({ q: `בכד ${m(R)} כדורים אדומים ו-${m(B)} כחולים. מוציאים שני כדורים בזה אחר זה בלי החזרה. מה ההסתברות שהם בצבעים שונים?`, a: m(new F(2 * R * B, N * (N - 1)).html()) }); }
    else if (t === 1) { const pa = r.pick([new F(1, 2), new F(1, 3), new F(2, 5), new F(3, 4)]), pb = r.pick([new F(1, 2), new F(1, 4), new F(2, 3), new F(1, 5)]); out.push({ q: `${m('A')} ו-${m('B')} מאורעות בלתי תלויים, ${m(`P(A) = ${pa.html()}`)}, ${m(`P(B) = ${pb.html()}`)}. מצאו את ${m('P(A ∩ B)')} ואת ${m('P(A ∪ B)')}.`, a: m(`${pa.mul(pb).html()} ; ${pa.add(pb).sub(pa.mul(pb)).html()}`) }); }
    else if (t === 2) {
      const a = r.ri(10, 40), b = r.ri(10, 40), c = r.ri(10, 40), d = r.ri(10, 40);
      out.push({ q: `בשכבה: ${m(a)} בנים ו-${m(b)} בנות לומדים 5 יחידות, ${m(c)} בנים ו-${m(d)} בנות לא. בוחרים תלמיד באקראי. א. מה ההסתברות שהוא לומד 5 יחידות? ב. ידוע שנבחרה בת. מה ההסתברות שהיא לומדת 5 יחידות?`, a: `א. ${m(new F(a + b, a + b + c + d).html())} ב. ${m(new F(b, b + d).html())}` });
    } else if (t === 3) { const p = r.pick([new F(1, 2), new F(1, 3), new F(1, 4), new F(2, 3)]), n = r.ri(3, 5), k = r.ri(1, n - 1); const pr = new F(choose(n, k)).mul(new F(p.n ** k, p.d ** k)).mul(new F((p.d - p.n) ** (n - k), p.d ** (n - k))); out.push({ q: `הסתברות לפגיעה במטרה בכל זריקה היא ${m(p.html())}. זורקים ${m(n)} פעמים (בלתי תלויות). מה ההסתברות לפגוע בדיוק ${m(k)} פעמים?`, a: m(`${pr.html()} ≈ ${dec(pr.val(), 4)}`) }); }
    else { const pS = r.pick([new F(1, 4), new F(1, 5), new F(3, 10)]), pPos = new F(9, 10), pFalse = new F(1, 10); const tot = pS.mul(pPos).add(new F(1).sub(pS).mul(pFalse)); out.push({ q: `${m(pS.html())} מהמוצרים פגומים. בדיקה מזהה מוצר פגום בהסתברות ${m(pPos.html())}, ומסמנת בטעות מוצר תקין כפגום בהסתברות ${m(pFalse.html())}. א. מה ההסתברות שמוצר יסומן כפגום? ב. מוצר סומן כפגום. מה ההסתברות שהוא באמת פגום?`, a: `א. ${m(tot.html())} ב. ${m(pS.mul(pPos).div(tot).html())}` }); }
  }
  return out;
};

H.stats = (r) => {
  const out = [];
  for (let i = 0; i < 8; i++) {
    const n = r.pick([5, 7, 9]); const mean = r.ri(5, 20);
    let data = []; for (let k = 0; k < n - 1; k++) data.push(Math.max(1, mean + r.ri(-6, 6)));
    const last = mean * n - data.reduce((s, v) => s + v, 0); if (last < 1 || last > 40) { i--; continue; }
    data.push(last); data = r.shuffle(data);
    const sorted = data.slice().sort((a, b) => a - b); const med = sorted[(n - 1) / 2];
    const sd = Math.sqrt(data.reduce((s, v) => s + (v - mean) ** 2, 0) / n);
    out.push({ q: `נתונים: ${m(data.join(', '))}. מצאו ממוצע, חציון, טווח וסטיית תקן.`, a: `ממוצע ${m(mean)}, חציון ${m(med)}, טווח ${m(sorted[n - 1] - sorted[0])}, סטיית תקן ${m(`≈ ${dec(sd)}`)}` });
  }
  return out;
};

H.normal = (r) => {
  const out = [];
  const areas = { '0-1': 34.13, '1-2': 13.59, '2-3': 2.14, '3+': 0.13 };
  for (let i = 0; i < 10; i++) {
    const mu = 10 * r.ri(5, 17), s = r.pick([4, 5, 8, 10, 12, 15]); const t = i % 5;
    if (t === 0) { const k = r.pick([-2, -1, 1, 2, 3]); out.push({ q: `תוצאות מדידה מתפלגות נורמלית עם ממוצע ${m(mu)} וסטיית תקן ${m(s)}. מה הציון התקן של ${m(mu + k * s)}?`, a: m(`z = ${num(k)}`) }); }
    else if (t === 1) out.push({ q: `גובה עצים מתפלג נורמלית עם ממוצע ${m(mu)} ס"מ וסטיית תקן ${m(s)}. איזה אחוז מהעצים גובהם בין ${m(mu - s)} ל-${m(mu + s)}?`, a: m(`≈ ${dec(2 * areas['0-1'])}%`) });
    else if (t === 2) out.push({ q: `משקל מתפלג נורמלית עם ממוצע ${m(mu)} וסטיית תקן ${m(s)}. איזה אחוז מהנתונים גדולים מ-${m(mu + s)}?`, a: m(`≈ ${dec(areas['1-2'] + areas['2-3'] + areas['3+'])}%`) });
    else if (t === 3) out.push({ q: `ממוצע ${m(mu)}, סטיית תקן ${m(s)} (התפלגות נורמלית). איזה אחוז מהנתונים בין ${m(mu - 2 * s)} ל-${m(mu + s)}?`, a: m(`≈ ${dec(areas['1-2'] + 2 * areas['0-1'])}%`) });
    else { const N = 100 * r.ri(2, 10); out.push({ q: `במפעל נשקלו ${m(N)} מוצרים. המשקל (בגרם) מתפלג נורמלית עם ממוצע ${m(mu)} וסטיית תקן ${m(s)}. כמה מוצרים שוקלים יותר מ-${m(mu + 2 * s)} גרם, בערך?`, a: m(`≈ ${Math.round(N * (areas['2-3'] + areas['3+']) / 100)}`) }); }
  }
  return out;
};

// ---------- טריגונומטריה ----------
H.lawSinCos = (r) => {
  const out = [];
  for (let i = 0; i < 10; i++) {
    const t = i % 3;
    if (t === 0) { const b = r.ri(4, 15), c = r.ri(4, 15), A = r.ri(25, 140); const a = Math.sqrt(b * b + c * c - 2 * b * c * Math.cos(rad(A))); out.push({ q: `במשולש ${m('ABC')}: ${m(`AB = ${c}`)}, ${m(`AC = ${b}`)}, ${m(`∢A = ${A}°`)}. מצאו את ${m('BC')}.`, a: m(`BC ≈ ${dec(a)}`), fig: G.triSAS(c, b, A, { AB: c, AC: b, A, BC: '?' }) }); }
    else if (t === 1) { const A = r.ri(30, 80), B = r.ri(30, 80), a = r.ri(5, 15); const b = a * Math.sin(rad(B)) / Math.sin(rad(A)); out.push({ q: `במשולש ${m('ABC')}: ${m(`∢A = ${A}°`)}, ${m(`∢B = ${B}°`)}, ${m(`BC = ${a}`)}. מצאו את ${m('AC')} ואת ${m('∢C')}.`, a: m(`AC ≈ ${dec(b)}, ∢C = ${180 - A - B}°`), fig: G.triAAS(A, B, { A, B, BC: a, AC: '?', C: '?' }) }); }
    else { const a = r.ri(5, 12), b = r.ri(5, 12), c = r.ri(Math.abs(a - b) + 2, a + b - 2); const C = Math.acos((a * a + b * b - c * c) / (2 * a * b)) * 180 / Math.PI; out.push({ q: `אורכי צלעות משולש הם ${m(a)}, ${m(b)}, ${m(c)}. מצאו את הזווית שמול הצלע שאורכה ${m(c)}.`, a: m(`≈ ${dec(C, 1)}°`), fig: G.triSSS(a, b, c, { BC: a, AC: b, AB: c, C: '?', letters: false }) }); }
  }
  // שטח משולש
  for (let i = 0; i < 3; i++) { const b = r.ri(4, 14), c = r.ri(4, 14), A = r.ri(25, 150); out.push({ q: `במשולש שתי צלעות באורך ${m(b)} ו-${m(c)} והזווית ביניהן ${m(A + '°')}. מה שטח המשולש?`, a: m(`≈ ${dec(0.5 * b * c * Math.sin(rad(A)))}`), fig: G.triSAS(c, b, A, { AB: c, AC: b, A, letters: false }) }); }
  return out;
};

H.trigEq = (r) => {
  const out = [];
  const pool = [
    ['sin x = ' + frac(1, 2), 'x = 30° + 360°k, x = 150° + 360°k'],
    ['sin x = ' + MINUS + frac(1, 2), 'x = 210° + 360°k, x = 330° + 360°k'],
    ['cos x = ' + frac(1, 2), 'x = ±60° + 360°k'],
    ['cos x = ' + MINUS + frac(1, 2), 'x = ±120° + 360°k'],
    ['tan x = 1', 'x = 45° + 180°k'],
    ['tan x = ' + MINUS + '1', 'x = 135° + 180°k'],
    ['tan x = √3', 'x = 60° + 180°k'],
    ['sin x = 1', 'x = 90° + 360°k'],
    ['cos x = 0', 'x = 90° + 180°k'],
    ['sin 2x = ' + frac(1, 2), 'x = 15° + 180°k, x = 75° + 180°k'],
    ['cos 2x = 1', 'x = 180°k'],
    ['2sin x = √3', 'x = 60° + 360°k, x = 120° + 360°k'],
    [`${sup('sin', 2)}x = ${frac(1, 4)}`, 'x = ±30° + 180°k'],
    ['sin x = cos x', 'x = 45° + 180°k'],
    [`2${sup('cos', 2)}x ${MINUS} cos x = 0`, 'x = 90° + 180°k, x = ±60° + 360°k'],
    [`${sup('sin', 2)}x ${MINUS} sin x = 0`, 'x = 180°k, x = 90° + 360°k']
  ];
  for (const [q, a] of r.shuffle(pool)) out.push({ q: m(q), a: m(a) });
  return out;
};

// ---------- הנדסה אנליטית: מעגל ----------
H.circle = (r) => {
  const out = [];
  for (let i = 0; i < 12; i++) {
    const a = r.ri(-6, 6), b = r.ri(-6, 6), R = r.ri(2, 9); const t = i % 4;
    const xa = sup(`(${xpa(-a)})`, 2), yb = sup(`(${xpa(-b, 'y')})`, 2);
    const X = a === 0 ? sup('x', 2) : xa, Y = b === 0 ? sup('y', 2) : yb;
    if (t === 0) out.push({ q: `מצאו את המרכז והרדיוס של המעגל ${m(`${X} + ${Y} = ${R * R}`)}.`, a: `מרכז ${m(`(${num(a)}, ${num(b)})`)}, רדיוס ${m(R)}` });
    else if (t === 1) out.push({ q: `כתבו את משוואת המעגל שמרכזו ${m(`(${num(a)}, ${num(b)})`)} ורדיוסו ${m(R)}.`, a: m(`${X} + ${Y} = ${R * R}`) });
    else if (t === 2) { const D = -2 * a, E = -2 * b, Fc = a * a + b * b - R * R; out.push({ q: `מצאו את המרכז והרדיוס של המעגל ${m(`${poly([[1, 'x', 2], [1, 'y', 2], [D, 'x', 1], [E, 'y', 1], [Fc, '', 0]])} = 0`)}.`, a: `מרכז ${m(`(${num(a)}, ${num(b)})`)}, רדיוס ${m(R)}` }); }
    else { const [p, q, c] = r.pick(TRIPLES.slice(0, 5)); const px = a + p, py = b + q; out.push({ q: `מצאו את משוואת המעגל שמרכזו ${m(`(${num(a)}, ${num(b)})`)} והוא עובר בנקודה ${m(`(${num(px)}, ${num(py)})`)}.`, a: m(`${X} + ${Y} = ${c * c}`) }); }
  }
  return out;
};

// ---------- חשבון דיפרנציאלי ----------
const randPoly = (r, deg) => { const c = []; for (let k = 0; k <= deg; k++) c.push(k === 0 ? r.nz(-4, 4) : r.ri(-9, 9)); return c; };
const derivC = c => c.slice(0, -1).map((v, i) => v * (c.length - 1 - i));
const evalC = (c, x) => c.reduce((s, v) => s * x + v, 0);

H.derivPoly = (r) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    const c = randPoly(r, r.ri(2, 4)); const t = i % 3;
    if (t === 0) out.push({ q: `גזרו: ${m(`f(x) = ${polyc(c)}`)}`, a: m(`f'(x) = ${polyc(derivC(c))}`) });
    else if (t === 1) { const x = r.ri(-3, 3); out.push({ q: `${m(`f(x) = ${polyc(c)}`)}. חשבו את ${m(`f'(${num(x)})`)}.`, a: m(num(evalC(derivC(c), x))) }); }
    else { const x = r.ri(-2, 2); const s = evalC(derivC(c), x), y = evalC(c, x); out.push({ q: `מצאו את משוואת המשיק לגרף ${m(`f(x) = ${polyc(c)}`)} בנקודה שבה ${m(`x = ${num(x)}`)}.`, a: m(`y = ${lin(s, y - s * x)}`) }); }
  }
  return out;
};

H.cubicStudy = (r) => {
  const out = [];
  for (let i = 0; i < 8; i++) {
    const p = r.ri(-4, 2); const q = p + 2 * r.ri(1, 3); const D = r.ri(-5, 5); const s = r.pick([1, -1]);
    // f'(x) = 3s(x−p)(x−q)  →  f = s(x³ − 1.5(p+q)x² + 3pq x) + D
    const c = [s, -s * 3 * (p + q) / 2, s * 3 * p * q, D];
    const f = x => evalC(c, x);
    const maxX = s > 0 ? p : q, minX = s > 0 ? q : p;
    const inc = s > 0 ? `${m(`x < ${num(p)}`)} או ${m(`x > ${num(q)}`)}` : m(`${num(p)} < x < ${num(q)}`);
    const decr = s > 0 ? m(`${num(p)} < x < ${num(q)}`) : `${m(`x < ${num(p)}`)} או ${m(`x > ${num(q)}`)}`;
    out.push({ q: `נתונה הפונקציה ${m(`f(x) = ${polyc(c)}`)}. מצאו את נקודות הקיצון וקבעו את סוגן, ואת תחומי העלייה והירידה.`, a: `מקסימום ${m(`(${num(maxX)}, ${num(f(maxX))})`)}, מינימום ${m(`(${num(minX)}, ${num(f(minX))})`)}. עולה: ${inc}. יורדת: ${decr}` });
  }
  return out;
};

H.derivAdv = (r, units) => {
  const out = [];
  const n = units >= 5 ? 16 : 12;
  for (let i = 0; i < n; i++) {
    const t = i % (units >= 5 ? 8 : 4);
    const a = r.nz(-5, 5), b = r.nz(-9, 9);
    if (t === 0) { const e = r.ri(2, 6); const inner = `(${lin(a, b)})`; out.push({ q: `גזרו: ${m(`f(x) = ${sup(inner, e)}`)}`, a: m(`f'(x) = ${num(e * a)}${e - 1 === 1 ? inner : sup(inner, e - 1)}`) }); }
    else if (t === 1) { const aa = Math.abs(a); out.push({ q: `גזרו: ${m(`f(x) = √(${lin(aa, b)})`)}`, a: m(`f'(x) = ${aa % 2 === 0 ? frac(aa / 2, `√(${lin(aa, b)})`) : frac(aa, `2√(${lin(aa, b)})`)}`) }); }
    else if (t === 2) { const c = r.nz(-4, 4), d = r.nz(-6, 6); if (a * d - b * c === 0) { i--; continue; } out.push({ q: `גזרו: ${m(`f(x) = ${frac(lin(a, b), lin(c, d))}`)}`, a: m(`f'(x) = ${frac(num(a * d - b * c), sup(`(${lin(c, d)})`, 2))}`) }); }
    else if (t === 3) { const k = r.nz(-9, 9); out.push({ q: `גזרו: ${m(`f(x) = ${lin(a, 0)} ${k < 0 ? MINUS : '+'} ${frac(Math.abs(k), 'x')}`)}`, a: m(`f'(x) = ${num(a)} ${k > 0 ? MINUS : '+'} ${frac(Math.abs(k), sup('x', 2))}`) }); }
    else if (t === 4) { const k = r.ri(2, 5); out.push({ q: `גזרו: ${m(`f(x) = sin(${k}x)`)}`, a: m(`f'(x) = ${k}cos(${k}x)`) }); }
    else if (t === 5) { const k = r.nz(-4, 4); out.push({ q: `גזרו: ${m(`f(x) = ${sup('e', poly([[k, 1]]))}`)}`, a: m(`f'(x) = ${num(k)}${sup('e', poly([[k, 1]]))}`) }); }
    else if (t === 6) { const aa = Math.abs(a); out.push({ q: `גזרו: ${m(`f(x) = ln(${lin(aa, b)})`)}`, a: m(`f'(x) = ${frac(aa, lin(aa, b))}`) }); }
    else { out.push({ q: `גזרו: ${m(`f(x) = x · ${sup('e', 'x')}`)}`, a: m(`f'(x) = ${sup('e', 'x')}(x + 1)`) }); }
  }
  return out;
};

H.ratStudy = (r, units) => {
  const out = [];
  for (let i = 0; i < 8; i++) {
    const a = r.nz(-4, 4), c = r.nz(-6, 6); let b; do b = r.nz(-9, 9); while (b === a * c);
    const der = a * c - b;
    out.push({ q: `נתונה הפונקציה ${m(`f(x) = ${frac(lin(a, b), xpa(c))}`)}. מצאו: א. תחום הגדרה. ב. אסימפטוטות. ג. נקודות חיתוך עם הצירים. ד. תחומי עלייה וירידה.`, a: `א. ${m(`x ≠ ${num(-c)}`)}. ב. ${m(`x = ${num(-c)}`)}, ${m(`y = ${num(a)}`)}. ג. ${m(`(${new F(-b, a).html()}, 0)`)}, ${m(`(0, ${new F(b, c).html()})`)}. ד. ${der > 0 ? 'עולה' : 'יורדת'} בכל תחום ההגדרה (${m(`f'(x) = ${frac(num(der), sup(`(${xpa(c)})`, 2))}`)})` });
  }
  if (units >= 5) for (let i = 0; i < 4; i++) {
    const k = r.ri(1, 6);
    out.push({ q: `נתונה הפונקציה ${m(`f(x) = x + ${frac(k * k, 'x')}`)}. מצאו תחום הגדרה, אסימפטוטות, ונקודות קיצון.`, a: `${m('x ≠ 0')}; אסימפטוטות ${m('x = 0')} ו-${m('y = x')}; מינימום ${m(`(${k}, ${2 * k})`)}, מקסימום ${m(`(${MINUS}${k}, ${MINUS}${2 * k})`)}` });
  }
  return out;
};

H.optimize = (r, units) => {
  const out = [];
  const nT = units >= 5 ? 6 : 4;
  for (let i = 0; i < 12; i++) {
    const t = i % nT;
    if (t === 0) { const P = 4 * r.ri(5, 30); const what = r.pick(['היקף מלבן הוא', 'מכופפים חוט למלבן, ואורך החוט (היקף המלבן) הוא']); out.push({ q: `${what} ${m(P)} ס"מ. מה המידות של המלבן ששטחו מקסימלי, ומה השטח?`, a: `ריבוע שצלעו ${m(P / 4)} ס"מ, שטח ${m(P * P / 16)} סמ"ר` }); }
    else if (t === 1) { const S = 2 * r.ri(5, 40); out.push({ q: `סכום שני מספרים חיוביים הוא ${m(S)}. מה המספרים שמכפלתם מקסימלית?`, a: `${m(S / 2)} ו-${m(S / 2)} (מכפלה ${m(S * S / 4)})` }); }
    else if (t === 2) { const Lf = 4 * r.ri(10, 50); const by = r.pick(['לאורך נהר (צד הנהר לא מגודר)', 'לאורך קיר של בית (צד הקיר לא מגודר)']); out.push({ q: `רוצים לגדר שטח מלבני ${by} עם ${m(Lf)} מטר גדר. מה מידות השטח המקסימלי?`, a: `${m(Lf / 4)} מ' (שתי הצלעות הניצבות) ו-${m(Lf / 2)} מ' (הצלע המקבילה), שטח ${m(Lf * Lf / 8)} מ"ר`, fig: G.fenceRiver(by.includes('נהר') ? 'נהר' : 'קיר') }); }
    else if (t === 3) { const S = 2 * r.ri(3, 25); out.push({ q: `סכום שני מספרים הוא ${m(S)}. מה המספרים שסכום ריבועיהם מינימלי?`, a: `${m(S / 2)} ו-${m(S / 2)}` }); }
    else if (t === 4) { const k = r.ri(2, 12); out.push({ q: `מכפלת שני מספרים חיוביים היא ${m(k * k)}. מה המספרים שסכומם מינימלי?`, a: `${m(k)} ו-${m(k)} (סכום ${m(2 * k)})` }); }
    else { const k = r.ri(2, 8); out.push({ q: `מפח ריבועי שצלעו ${m(6 * k)} ס"מ חותכים ריבוע קטן בכל פינה ומקפלים לקופסה פתוחה. מה צלע הריבוע שחותכים כדי שנפח הקופסה יהיה מקסימלי, ומה הנפח?`, a: `צלע ${m(k)} ס"מ, נפח ${m(16 * k ** 3)} סמ"ק`, fig: G.boxCut(6 * k) }); }
  }
  return out;
};

// ---------- גדילה ודעיכה, מעריכיות ולוגריתמים ----------
H.growth = (r, units) => {
  const out = [];
  const things = [['ערך מכונית', 10], ['ערך מחשב נייד', 1], ['ערך טלפון', 1], ['ערך מכונה במפעל', 20]];
  const pops = [['אוכלוסיית עיר גדלה', 'שנים', 'שנתי'], ['מספר המנויים לערוץ גדל', 'חודשים', 'חודשי'], ['מספר החיידקים בתרבית גדל', 'שעות', 'לשעה']];
  for (let i = 0; i < 15; i++) {
    const t = i % (units >= 4 ? 5 : 4);
    const M0 = 100 * r.ri(5, 100), p = r.pick([2, 3, 4, 5, 6, 8, 10, 12, 15]), n = r.ri(2, 10);
    if (t === 0) { const where = r.pick(['בחשבון חיסכון', 'בתוכנית חיסכון בבנק', 'בקרן השקעות']); out.push({ q: `${where} הופקדו ${m(M0)} ₪ בריבית שנתית של ${m(p + '%')}. כמה כסף יהיה שם אחרי ${m(n)} שנים?`, a: m(`≈ ${dec(M0 * (1 + p / 100) ** n)}`) + ' ₪' }); }
    else if (t === 1) { const [th, f] = r.pick(things); out.push({ q: `${th} הוא ${m(M0 * f)} ₪ והוא יורד ב-${m(p + '%')} בכל שנה. מה הערך אחרי ${m(n)} שנים?`, a: m(`≈ ${dec(M0 * f * (1 - p / 100) ** n)}`) + ' ₪' }); }
    else if (t === 2) { const h = r.ri(2, 30), k = r.ri(2, 5); const g = r.pick([16, 64, 128, 256]) * r.ri(1, 4); out.push({ q: `זמן מחצית החיים של חומר הוא ${m(h)} שנים. היו ${m(g)} גרם. כמה יישאר אחרי ${m(h * k)} שנים?`, a: m(new F(g, 2 ** k).html()) + ' גרם' }); }
    else if (t === 3) { const [pw, unit, adj] = r.pick(pops); const M1 = M0 * (1 + p / 100) ** n; out.push({ q: `${pw} מ-${m(M0)} ל-${m(dec(M1, 0))} תוך ${m(n)} ${unit}, באחוז קבוע בכל תקופה. מה אחוז הגידול ה${adj}?`, a: m(`≈ ${p}%`) }); }
    else { out.push({ q: `סכום כסף מושקע בריבית שנתית של ${m(p + '%')}. אחרי כמה שנים הוא יוכפל?`, a: m(`t = ${frac('log 2', `log ${dec(1 + p / 100, 2)}`)} ≈ ${dec(Math.log(2) / Math.log(1 + p / 100))}`) + ' שנים' }); }
  }
  return out;
};

H.expLog = (r, units) => {
  const out = [];
  for (let i = 0; i < 16; i++) {
    const t = i % (units >= 5 ? 8 : 6);
    if (t === 0) { const b = r.pick([2, 3, 5]), e = r.ri(2, b === 2 ? 7 : 4); out.push({ q: `פתרו: ${m(`${sup(b, 'x')} = ${b ** e}`)}`, a: m(`x = ${e}`) }); }
    else if (t === 1) { const b = r.pick([2, 3]), e = r.ri(2, 4), c = r.nz(-3, 3); out.push({ q: `פתרו: ${m(`${sup(b, xpa(c))} = ${b ** e}`)}`, a: m(`x = ${num(e - c)}`) }); }
    else if (t === 2) { const b = r.pick([2, 3, 10]), e = r.ri(-2, 4); const v = e >= 0 ? String(b ** e) : frac(1, b ** -e); out.push({ q: `חשבו: ${m(`log<sub>${b}</sub>${v}`)}`, a: m(num(e)) }); }
    else if (t === 3) { const b = r.pick([2, 3]), e = r.ri(1, 4), c = r.nz(-5, 5); out.push({ q: `פתרו: ${m(`log<sub>${b}</sub>(${xpa(c)}) = ${e}`)}`, a: m(`x = ${num(b ** e - c)}`) }); }
    else if (t === 4) { const a = r.pick([2, 4, 5, 20, 25]); const b = 100 / a; out.push({ q: `חשבו: ${m(`log ${a} + log ${b}`)}`, a: m('2') }); }
    else if (t === 5) { const b = r.pick([2, 3]); const k = r.ri(1, 3); out.push({ q: `פתרו: ${m(`${sup(b, '2x')} ${MINUS} ${b ** k + 1}·${sup(b, 'x')} + ${b ** k} = 0`)}`, a: m(`x = 0, x = ${k}`) }); }
    else if (t === 6) { const k = r.ri(1, 4); out.push({ q: `פתרו: ${m(`ln x = ${k}`)}`, a: m(`x = ${sup('e', k)}`) }); }
    else { const k = r.ri(2, 9); out.push({ q: `פתרו: ${m(`${sup('e', 'x')} = ${k}`)}`, a: m(`x = ln ${k} ≈ ${dec(Math.log(k))}`) }); }
  }
  return out;
};

// ---------- אינטגרלים ----------
const intC = c => { const n = c.length; return c.map((v, i) => new F(v, n - i)).concat([new F(0)]); };
H.integral = (r, units) => {
  const out = [];
  for (let i = 0; i < 10; i++) {
    const c = randPoly(r, r.ri(1, 3)); const t = i % 2;
    if (t === 0) out.push({ q: `חשבו: ${m(`∫(${polyc(c)})dx`)}`, a: m(`${poly(intC(c).map((v, k, arr) => [v, arr.length - 1 - k]))} + C`) });
    else { const a = r.ri(-2, 1), b = a + r.ri(1, 3); const I = intC(c); const val = x => I.reduce((s, v) => s.mul(x).add(v), new F(0)); out.push({ q: `חשבו: ${m(`∫<sub>${num(a)}</sub><sup>${num(b)}</sup>(${polyc(c)})dx`)}`, a: m(val(b).sub(val(a)).html()) }); }
  }
  for (let i = 0; i < 4; i++) {
    const p = r.ri(-4, 2), q = p + r.ri(1, 5);
    out.push({ q: `מצאו את השטח הכלוא בין הגרף ${m(`y = ${polyc([-1, p + q, -p * q])}`)} לציר ${m('x')}.`, a: m(new F((q - p) ** 3, 6).html()) });
  }
  if (units >= 5) {
    const extra = [
      [`∫${sup('e', '2x')}dx`, `${frac(1, 2)}${sup('e', '2x')} + C`],
      [`∫${frac(1, 'x')}dx`, 'ln|x| + C'],
      [`∫cos(3x)dx`, `${frac(1, 3)}sin(3x) + C`],
      [`∫sin x dx`, `${MINUS}cos x + C`],
      [`∫<sub>0</sub><sup>1</sup>${sup('e', 'x')}dx`, `e ${MINUS} 1 ≈ ${dec(Math.E - 1)}`],
      [`∫<sub>1</sub><sup>e</sup>${frac(1, 'x')}dx`, '1'],
      [`∫<sub>0</sub><sup>π</sup>sin x dx`, '2'],
      [`∫${frac(2, `2x + 1`)}dx`, 'ln|2x + 1| + C']
    ];
    for (const [q, a] of extra) out.push({ q: `חשבו: ${m(q)}`, a: m(a) });
  }
  return out;
};

// ---------- מספרים מרוכבים ----------
H.complex = (r) => {
  const out = [];
  const cx = (a, b) => (b === 0 ? num(a) : a === 0 ? (b === 1 ? 'i' : b === -1 ? MINUS + 'i' : num(b) + 'i') : `${num(a)} ${b < 0 ? MINUS : '+'} ${Math.abs(b) === 1 ? '' : Math.abs(b)}i`);
  for (let i = 0; i < 14; i++) {
    const a = r.ri(-6, 6), b = r.nz(-6, 6), c = r.ri(-6, 6), d = r.nz(-6, 6); const t = i % 6;
    if (t === 0) out.push({ q: m(`(${cx(a, b)}) + (${cx(c, d)})`), a: m(cx(a + c, b + d)) });
    else if (t === 1) out.push({ q: m(`(${cx(a, b)})(${cx(c, d)})`), a: m(cx(a * c - b * d, a * d + b * c)) });
    else if (t === 2) { const pa = a * c - b * d, pb = a * d + b * c; out.push({ q: m(`${frac(cx(pa, pb), cx(c, d))}`), a: m(cx(a, b)) }); }
    else if (t === 3) { const [p, q, h] = r.pick(TRIPLES.slice(0, 5)); const s1 = r.pick([1, -1]), s2 = r.pick([1, -1]); out.push({ q: `מצאו את הערך המוחלט של ${m(cx(s1 * p, s2 * q))}`, a: m(h) }); }
    else if (t === 4) { const n = r.ri(5, 60); const v = ['1', 'i', MINUS + '1', MINUS + 'i'][n % 4]; out.push({ q: m(sup('i', n)), a: m(v) }); }
    else { const k = r.ri(1, 9); out.push({ q: `פתרו: ${m(`${sup('z', 2)} = ${MINUS}${k * k}`)}`, a: m(`z = ±${k === 1 ? '' : k}i`) }); }
  }
  const polar = [['1 + i', '√2 cis 45°'], ['1 ' + MINUS + ' i', '√2 cis 315°'], ['√3 + i', '2 cis 30°'], ['2i', '2 cis 90°'], [MINUS + '3', '3 cis 180°'], ['1 + √3i', '2 cis 60°']];
  for (const [q, a] of polar) out.push({ q: `כתבו בהצגה קוטבית: ${m(q)}`, a: m(a) });
  return out;
};

// ---------- וקטורים ----------
H.vectors = (r) => {
  const out = [];
  const nice = [[1, 2, 2, 3], [2, 3, 6, 7], [1, 4, 8, 9], [2, 6, 9, 11], [4, 4, 7, 9], [2, 2, 1, 3]];
  const v3 = v => `(${v.map(num).join(', ')})`;
  for (let i = 0; i < 14; i++) {
    const u = [r.ri(-5, 5), r.ri(-5, 5), r.ri(-5, 5)], w = [r.ri(-5, 5), r.ri(-5, 5), r.ri(-5, 5)]; const t = i % 6;
    const dot = u[0] * w[0] + u[1] * w[1] + u[2] * w[2];
    if (t === 0) { const k = r.nz(-3, 3); out.push({ q: `${m(`u = ${v3(u)}`)}, ${m(`v = ${v3(w)}`)}. חשבו את ${m(`u + ${k === 1 ? '' : k === -1 ? MINUS : num(k)}v`)}.`, a: m(v3(u.map((x, j) => x + k * w[j]))) }); }
    else if (t === 1) out.push({ q: `חשבו את המכפלה הסקלרית של ${m(v3(u))} ו-${m(v3(w))}.`, a: m(num(dot)) });
    else if (t === 2) { const [a, b, c, L] = r.pick(nice); const s = [r.pick([1, -1]), r.pick([1, -1]), r.pick([1, -1])]; out.push({ q: `מה אורך הווקטור ${m(v3([a * s[0], b * s[1], c * s[2]]))}?`, a: m(L) }); }
    else if (t === 3) { const lu = Math.hypot(...u), lw = Math.hypot(...w); if (!lu || !lw) { i--; continue; } out.push({ q: `מצאו את הזווית בין ${m(v3(u))} ל-${m(v3(w))}.`, a: m(`≈ ${dec(Math.acos(dot / (lu * lw)) * 180 / Math.PI, 1)}°`) }); }
    else if (t === 4) { const k = r.nz(-6, 6); const base = [r.nz(-4, 4), r.nz(-4, 4), r.nz(-4, 4)]; const need = base[0] * 2 + base[1] * k; if (need % base[2] !== 0) { i--; continue; } out.push({ q: `לאיזה ${m('t')} הווקטורים ${m(v3(base))} ו-${m(`(2, ${num(k)}, t)`)} מאונכים?`, a: m(`t = ${num(-need / base[2])}`) }); }
    else { const A = u, B = u.map((x, j) => x + 2 * w[j]); out.push({ q: `${m(`A${v3(A)}`)}, ${m(`B${v3(B)}`)}. מצאו את ${m('AB→')} ואת אמצע הקטע ${m('AB')}.`, a: m(`AB→ = ${v3(B.map((x, j) => x - A[j]))}, אמצע ${v3(A.map((x, j) => x + w[j]))}`) }); }
  }
  return out;
};

// ---------- בעיות מילוליות (3 יח') ----------
H.motion = (r) => {
  const out = [];
  for (let i = 0; i < 14; i++) {
    const t = i % 7;
    if (t === 0) { const [who, verb, lo, hi] = r.pick([['מכונית', 'נסעה', 40, 100], ['משאית', 'נסעה', 40, 80], ['רכבת', 'נסעה', 60, 120], ['ספינה', 'שטה', 20, 40]]); const v = r.ri(lo, hi), h = r.ri(2, 6); out.push({ q: `${who} ${verb} ${m(h)} שעות במהירות ${m(v)} קמ"ש. איזה מרחק עברה?`, a: m(v * h) + ' ק"מ' }); }
    else if (t === 1) { const [who, lo1, hi1, lo2, hi2] = r.pick([['שתי מכוניות יצאו', 40, 70, 50, 90], ['שני רוכבי אופניים יצאו', 10, 18, 12, 24], ['שתי רכבות יצאו', 60, 90, 70, 110]]); const v1 = r.ri(lo1, hi1), v2 = r.ri(lo2, hi2), h = r.ri(1, 4); out.push({ q: `${who} באותו זמן זה לקראת זה משתי ערים שהמרחק ביניהן ${m((v1 + v2) * h)} ק"מ. מהירויותיהם ${m(v1)} ו-${m(v2)} קמ"ש. אחרי כמה שעות ייפגשו?`, a: m(h) + ' שעות' }); }
    else if (t === 2) { const [who, lo, hi] = r.pick([['רוכב אופניים', 10, 25], ['רץ', 8, 14], ['הולך רגל', 4, 6], ['רוכב קורקינט', 12, 20]]); const v = r.ri(lo, hi), d = v * r.ri(2, 5); out.push({ q: `${who} עבר ${m(d)} ק"מ ב-${m(d / v)} שעות. מה מהירותו?`, a: m(v) + ' קמ"ש' }); }
    else if (t === 3) { const v = 10 * r.ri(4, 8), dv = 10 * r.ri(1, 3), h = r.ri(2, 5); const D = v * h; const h2 = D / (v + dv); if (!Number.isInteger(h2 * 2)) { i--; continue; } out.push({ q: `נהג נסע ${m(D)} ק"מ ב-${m(h)} שעות. בדרך חזרה הגביר את מהירותו ב-${m(dv)} קמ"ש. כמה זמן נמשכה הדרך חזרה?`, a: m(dec(h2)) + ' שעות' }); }
    else if (t === 4) { const v1 = 10 * r.ri(4, 7), h1 = r.ri(1, 2), tt = r.ri(2, 4); const dv = v1 * h1 / tt; if (!Number.isInteger(dv)) { i--; continue; } out.push({ q: `משאית יצאה מעיר במהירות ${m(v1)} קמ"ש. כעבור ${m(h1)} ${h1 === 1 ? 'שעה' : 'שעות'} יצאה אחריה מכונית מאותה עיר ובאותה דרך במהירות ${m(v1 + dv)} קמ"ש. כמה שעות אחרי יציאתה תשיג המכונית את המשאית?`, a: m(tt) + ' שעות' }); }
    else if (t === 5) { const [a, b] = r.pick([[3, 6], [4, 12], [6, 12], [10, 15], [12, 24], [20, 30], [6, 3], [12, 4], [15, 10]]); const [w, job] = r.pick([['ברז אחד ממלא בריכה', 'ברז שני ממלא אותה'], ['פועל אחד צובע דירה', 'פועל שני צובע אותה'], ['מדפסת אחת מדפיסה חוברת', 'מדפסת שנייה מדפיסה אותה']]); out.push({ q: `${w} ב-${m(a)} שעות, ו${job} ב-${m(b)} שעות. בכמה שעות יסיימו את העבודה אם יעבדו יחד?`, a: m(a * b / (a + b)) + ' שעות' }); }
    else { const vb = r.ri(10, 25), vc = r.ri(2, 6), h = r.ri(2, 4); if (vc >= vb) { i--; continue; } const D = (vb - vc) * h; out.push({ q: `מהירות סירה במים עומדים היא ${m(vb)} קמ"ש ומהירות הזרם בנהר ${m(vc)} קמ"ש. כמה זמן ייקח לסירה לשוט ${m(D)} ק"מ נגד הזרם?`, a: m(h) + ' שעות' }); }
  }
  return out;
};

module.exports = { H };

// בדיקה עצמאית של דפי העבודה: קורא את הטקסט של כל שאלה ותשובה (לא את הקוד שיצר אותם),
// ומחשב מחדש: מציב פתרונות במשוואות, גוזר ומבצע אינטגרציה מספרית, ומחשב מחדש בעיות מילוליות מהמספרים שבטקסט.
// הרצה: node tools/worksheets/verify.js
const { sheets } = require('./build');
const { rng } = require('./lib');

// ---------- HTML → טקסט ----------
function mathSpans(html) {
  const out = []; const open = '<span class="m" dir="ltr">';
  let i = 0;
  while ((i = html.indexOf(open, i)) >= 0) {
    let j = i + open.length, depth = 1, k = j;
    while (depth > 0) {
      const o = html.indexOf('<span', k), c = html.indexOf('</span>', k);
      if (o >= 0 && o < c) { depth++; k = o + 5; } else { depth--; k = c + 7; }
    }
    out.push(plain(html.slice(j, k - 7)));
    i = k;
  }
  return out;
}
function plain(h) {
  let s = h;
  for (let n = 0; n < 5; n++) s = s.replace(/<span class="fr"><span>((?:(?!<span)[\s\S])*?)<\/span><span>((?:(?!<span)[\s\S])*?)<\/span><\/span>/g, '(($1)/($2))');
  s = s.replace(/<sup>(.*?)<\/sup>/g, '^($1)').replace(/<sub>(.*?)<\/sub>/g, '_($1)').replace(/<br>/g, ' ; ').replace(/<\/?[a-z][^>]*>/g, '');
  return s.replace(/−/g, '-').replace(/·/g, '*').replace(/&gt;/g, '>').replace(/&lt;/g, '<').trim();
}
const text = h => plain(h);
// מספרים מטקסט (כולל שברים (a)/(b) ושליליים)
function nums(t) {
  const s = t.replace(/([֐-׿])-/g, "$1 ").replace(/\(\((-?\d+)\)\/\((\d+)\)\)/g, (_, a, b) => String(+a / +b)).replace(/(\d),(\d{3})/g, '$1$2');
  return (s.match(/-?\d+(\.\d+)?(e-?\d+)?/g) || []).map(Number);
}

// ---------- מפרש ביטויים (ממשי ומרוכב) ----------
const C = (re, im = 0) => ({ re, im });
const cadd = (a, b) => C(a.re + b.re, a.im + b.im), csub = (a, b) => C(a.re - b.re, a.im - b.im);
const cmul = (a, b) => C(a.re * b.re - a.im * b.im, a.re * b.im + a.im * b.re);
const cdiv = (a, b) => { const d = b.re * b.re + b.im * b.im; return C((a.re * b.re + a.im * b.im) / d, (a.im * b.re - a.re * b.im) / d); };
function cpow(a, b) {
  if (Math.abs(b.im) < 1e-12 && Number.isInteger(b.re) && Math.abs(a.im) > 1e-12) {
    let r = C(1), n = Math.abs(b.re); for (let k = 0; k < n; k++) r = cmul(r, a); return b.re < 0 ? cdiv(C(1), r) : r;
  }
  return C(Math.pow(a.re, b.re));
}
const FUNCS = ['sqrt', 'sin', 'cos', 'tan', 'ln', 'log', 'abs', 'cis'];
function tokenize(s) {
  s = s.replace(/√/g, ' sqrt ').replace(/π/g, ' pi ').replace(/°/g, ' deg ');
  const t = []; let i = 0;
  while (i < s.length) {
    const ch = s[i];
    if (/\s/.test(ch)) { i++; continue; }
    if (/[0-9.]/.test(ch)) { let j = i; while (j < s.length && /[0-9.]/.test(s[j])) j++; t.push({ k: 'n', v: +s.slice(i, j) }); i = j; continue; }
    if (/[a-zA-Z]/.test(ch)) {
      const f = FUNCS.concat(['pi', 'deg']).find(fn => s.startsWith(fn, i));
      if (f) { t.push({ k: f === 'pi' || f === 'deg' ? 'c' : 'f', v: f }); i += f.length; continue; }
      t.push({ k: ch === 'e' || ch === 'i' ? 'c' : 'v', v: ch }); i++; continue;
    }
    if ('+-*/^()_|'.includes(ch)) { t.push({ k: ch }); i++; continue; }
    throw new Error('bad char ' + ch + ' in ' + s);
  }
  return t;
}
function parse(src) {
  const t = tokenize(src); let p = 0;
  const peek = () => t[p], eat = k => { if (!t[p] || t[p].k !== k) throw new Error(`expected ${k} in ${src}`); return t[p++]; };
  const startsPrimary = tk => tk && (tk.k === 'n' || tk.k === 'v' || tk.k === 'c' || tk.k === 'f' || tk.k === '(' );
  function expr() { let a = term(); while (peek() && (peek().k === '+' || peek().k === '-')) { const op = t[p++].k; const b = term(); const L = a, R = b; a = op === '+' ? e => cadd(L(e), R(e)) : e => csub(L(e), R(e)); } return a; }
  function term() {
    let a = unary();
    for (;;) {
      const tk = peek();
      if (tk && (tk.k === '*' || tk.k === '/')) { p++; const b = unary(); const L = a, R = b; a = tk.k === '*' ? e => cmul(L(e), R(e)) : e => cdiv(L(e), R(e)); }
      else if (startsPrimary(tk)) { const b = power(); const L = a, R = b; a = e => cmul(L(e), R(e)); }
      else return a;
    }
  }
  function unary() { if (peek() && peek().k === '-') { p++; const a = unary(); return e => csub(C(0), a(e)); } if (peek() && peek().k === '+') { p++; return unary(); } return power(); }
  function power() { const b = primary(); if (peek() && peek().k === '^') { p++; const ex = unaryPrimary(); return e => cpow(b(e), ex(e)); } return b; }
  function unaryPrimary() { if (peek() && peek().k === '-') { p++; const a = unaryPrimary(); return e => csub(C(0), a(e)); } return primary(); }
  function fnArg(name) {
    if (name === 'sqrt') return primary();
    if (peek() && peek().k === '(') return primary();
    // sin x, sin 2x: מכפלה של איברים בלי + / −
    let a = power(); while (startsPrimary(peek()) && peek().k !== 'f') { const b = power(); const L = a, R = b; a = e => cmul(L(e), R(e)); } return a;
  }
  function primary() {
    const tk = t[p++];
    if (!tk) throw new Error('unexpected end in ' + src);
    if (tk.k === 'n') return () => C(tk.v);
    if (tk.k === 'v') return e => { if (!(tk.v in e)) throw new Error('unknown var ' + tk.v); return C(e[tk.v]); };
    if (tk.k === 'c') { const v = tk.v === 'e' ? C(Math.E) : tk.v === 'i' ? C(0, 1) : tk.v === 'pi' ? C(Math.PI) : C(Math.PI / 180); return () => v; }
    if (tk.k === '(') { const a = expr(); eat(')'); return a; }
    if (tk.k === '|') { const a = expr(); eat('|'); return e => C(Math.hypot(a(e).re, a(e).im)); }
    if (tk.k === 'f') {
      let base = null, ex = null;
      if (tk.v === 'log' && peek() && peek().k === '_') { p++; base = primary(); }
      if (peek() && peek().k === '^') { p++; ex = primary(); }
      const arg = fnArg(tk.v);
      const D = Math.PI / 180;
      const f = {
        sqrt: x => Math.sqrt(x), sin: x => Math.sin(x), cos: x => Math.cos(x), tan: x => Math.tan(x), ln: x => Math.log(x), abs: x => Math.abs(x)
      };
      return e => {
        const a = arg(e);
        let r;
        if (tk.v === 'log') r = C(Math.log(a.re) / Math.log(base ? base(e).re : 10));
        else if (tk.v === 'cis') r = C(Math.cos(a.re * D), Math.sin(a.re * D));
        else r = C(f[tk.v](e.__deg && 'sin cos tan'.includes(tk.v) ? a.re * D : a.re));
        return ex ? cpow(r, ex(e)) : r;
      };
    }
    throw new Error(`unexpected ${tk.k} in ${src}`);
  }
  const res = expr();
  if (p !== t.length) throw new Error('trailing tokens in ' + src);
  return res;
}
const ev = (src, env = {}) => parse(src)(env);
const evr = (src, env = {}) => { const v = ev(src, env); if (Math.abs(v.im) > 1e-7 * (1 + Math.abs(v.re))) return NaN; return v.re; };
const close = (a, b, tol = 1e-6) => Number.isFinite(a) && Number.isFinite(b) && Math.abs(a - b) <= tol * Math.max(1, Math.abs(a), Math.abs(b));
const rnd = rng(7);
const pts = (n = 6) => Array.from({ length: n * 3 }, (_, k) => ({ x: (0.37 + rnd.next() * (k % 3 === 2 ? 14 : 2.3)) * (rnd.next() < 0.5 ? -1 : 1), y: 0.53 + rnd.next() * 1.7 }));
function equiv(a, b, opts = {}) {
  let tested = 0;
  for (const env of pts(10)) {
    const u = evr(a, env), v = evr(b, env);
    if (!Number.isFinite(u) || !Number.isFinite(v)) continue;
    tested++;
    if (!close(u, v, opts.tol || 1e-6)) return false;
  }
  return tested >= 3;
}
const rhs = s => (s.includes('=') ? s.slice(s.lastIndexOf('=') + 1) : s).trim();
const lhs = s => s.slice(0, s.indexOf('=')).trim();
// "x = 3, x = -2" / "x = ±4" / "z = ±3i"
function sols(a, v = 'x') {
  const out = [];
  for (const part of a.split(',')) {
    const m = part.match(new RegExp(`${v}\\s*=\\s*(.*)`)); if (!m) continue;
    let s = m[1].trim();
    if (s.startsWith('±')) { s = s.slice(1); out.push(s, `-(${s})`); } else out.push(s);
  }
  return out;
}
const deriv = (f, x, h = 1e-5) => (f(x + h) - f(x - h)) / (2 * h);
function simpson(f, a, b, n = 2000) { const h = (b - a) / n; let s = f(a) + f(b); for (let i = 1; i < n; i++) s += (i % 2 ? 4 : 2) * f(a + i * h); return s * h / 3; }
const choose = (n, k) => { let r = 1; for (let i = 1; i <= k; i++) r = r * (n - k + i) / i; return Math.round(r); };
const rad = d => d * Math.PI / 180;
const has = (t, s) => t.includes(s);

// ---------- בודקים לפי סוג ----------
function checkEquation(qm, am) {
  const eq = qm[qm.length - 1]; const L = lhs(eq), R = rhs(eq);
  const ss = sols(am[0]); if (!ss.length) return 'no solutions parsed';
  for (const s of ss) { const x = evr(s); const d = evr(`(${L}) - (${R})`, { x }); if (!close(d, 0, 1e-7) || !Number.isFinite(d)) return `x=${s} gives ${d}`; }
  return true;
}
function checkIneq(q, a) {
  const m = q.match(/(.*?)(<|>|≤|≥)(.*)/); const L = m[1], op = m[2], R = m[3];
  const qt = x => { const d = evr(`(${L}) - (${R})`, { x }); return op === '<' ? d < -1e-9 : op === '>' ? d > 1e-9 : op === '≤' ? d <= 1e-9 : d >= -1e-9; };
  const conds = a.split('או').map(c => c.trim());
  const at = (x, c) => {
    const parts = c.split(/(<|>|≤|≥)/).map(s => s.trim());
    for (let i = 1; i < parts.length; i += 2) {
      const u = parts[i - 1] === 'x' ? x : evr(parts[i - 1]), v = parts[i + 1] === 'x' ? x : evr(parts[i + 1]), o = parts[i];
      const ok = o === '<' ? u < v - 1e-9 : o === '>' ? u > v + 1e-9 : o === '≤' ? u <= v + 1e-9 : u >= v - 1e-9; if (!ok) return false;
    }
    return true;
  };
  for (let x = -15; x <= 15; x += 0.25) if (qt(x) !== conds.some(c => at(x, c))) return `mismatch at x=${x}`;
  return true;
}

function check(s, q) {
  const qm = mathSpans(q.q), am = mathSpans(q.a), qt = text(q.q), at = text(q.a);
  const id = s.id;
  const N = nums(qt), A = nums(at);
  const eqA = (...vals) => vals.every((v, i) => close(A[i], v, 1e-6)) ? true : `expected ${vals.join(', ')} got ${A.join(', ')}`;
  const approxA = (v, i = 0, tol = 0.006) => (Math.abs(A[i] - v) <= Math.max(0.006, tol * Math.abs(v)) ? true : `expected ≈${v} got ${A[i]}`);

  if (/^g7-(add|mul|order)/.test(id)) return close(evr(qm[0].replace(/:/g, '/')), evr(am[0])) || `${qm[0]} != ${am[0]}`;
  if (/^g7-collect|^g8-dist|^g9-short|^g9-factor|^g8-pow|^g9-roots/.test(id)) {
    const Q = qm[qm.length - 1].replace(/:/g, '/'); return equiv(Q, am[0]) || `${Q} !≡ ${am[0]}`;
  }
  if (/^g7-eq|^g8-eq|^g8-fraceq|^g9-quad-|^g10-rateq/.test(id)) return checkEquation(qm, am);
  if (/^g8-sys/.test(id)) {
    const [e1, e2] = qm; const m = am[0].match(/x = (-?[\d.]+), y = (-?[\d.]+)/); const env = { x: +m[1], y: +m[2] };
    for (const e of [e1, e2]) if (!close(evr(lhs(e), env), evr(rhs(e), env))) return `system fails ${e}`;
    return true;
  }
  if (/^g9-ineq|^g10-quadineq/.test(id)) return checkIneq(qm[0], at);
  if (/deriv|adv/.test(id) && (has(qt, 'גזרו') || has(qt, 'f\'('))) {
    if (has(qt, 'גזרו')) {
      const f = rhs(qm[0]), fp = rhs(am[0]);
      let tested = 0;
      for (const { x } of pts(12).concat([9.3, 12.7, 16.1, 21.4].map(x => ({ x })))) { const fx = t => evr(f, { x: t }); const d = deriv(fx, x), v = evr(fp, { x }); if (!Number.isFinite(d) || !Number.isFinite(v)) continue; tested++; if (!close(d, v, 1e-4)) return `f'=${fp} wrong at ${x}: ${d} vs ${v}`; }
      return tested >= 3 || 'too few points';
    }
  }
  if (has(qt, 'חשבו את f\'(')) { const f = rhs(qm[0]); const x0 = evr(qm[1].match(/f'\((.*)\)/)[1]); return close(deriv(t => evr(f, { x: t }), x0), evr(am[0]), 1e-5) || 'f\'(k) wrong'; }
  if (has(qt, 'משוואת המשיק')) {
    const f = rhs(qm[0]); const x0 = evr(rhs(qm[1])); const L = rhs(am[0]);
    const fx = t => evr(f, { x: t }), lx = t => evr(L, { x: t });
    return (close(fx(x0), lx(x0)) && close(deriv(fx, x0), deriv(lx, x0), 1e-5)) || `tangent wrong ${L}`;
  }
  if (/-int$/.test(id)) {
    if (has(qt, 'השטח הכלוא')) { const f = rhs(qm[0]); return close(simpson(x => Math.max(0, evr(f, { x })), -15, 15, 60000), evr(am[0]), 1e-4) || 'area wrong'; }
    const Q = qm[0];
    const def = Q.match(/^∫_\((.*?)\)\^\((.*?)\)(.*)dx$/);
    if (def) { const a = evr(def[1]), b = evr(def[2]); const I = simpson(x => evr(def[3], { x }), a, b); const ans = evr(am[0].split('≈')[0]); return close(I, ans, 1e-4) || `definite ${I} vs ${ans}`; }
    const ind = Q.match(/^∫(.*)dx$/); const F = am[0].replace(/\+ C$/, '');
    let tested = 0;
    for (const { x } of pts(10)) { const d = deriv(t => evr(F, { x: t }), x), v = evr(ind[1], { x }); if (!Number.isFinite(d) || !Number.isFinite(v)) continue; tested++; if (!close(d, v, 1e-4)) return `antiderivative wrong ${F}`; }
    return tested >= 3 || 'few pts';
  }
  if (/explog/.test(id)) {
    if (has(qt, 'חשבו')) { const e = qm[0].replace(/log_\((\d+)\)\(\((\d+)\)\/\((\d+)\)\)/, 'log_($1)(($2)/($3))').replace(/log_\((\d+)\)(\d+)/, 'log_($1)($2)').replace(/log (\d+)/g, 'log($1)'); return close(evr(e), evr(am[0])) || `${e} != ${am[0]}`; }
    const eq = qm[0].replace(/log_\((\d+)\)\(/g, 'log_($1)(');
    for (const sx of sols(am[0].split('≈')[0])) { const x = evr(sx); if (!close(evr(lhs(eq), { x }), evr(rhs(eq), { x }), 1e-7)) return `explog x=${sx} fails ${eq}`; }
    return true;
  }
  if (id === 'g12-5-complex') {
    if (has(qt, 'הערך המוחלט')) { const z = ev(qm[0]); return close(Math.hypot(z.re, z.im), A[A.length - 1]) || 'abs'; }
    if (has(qt, 'קוטבית')) { const z = ev(qm[0]); const w = ev(am[0].replace('cis', '*cis').replace(/°/g, '')); return (close(z.re, w.re) && close(z.im, w.im)) || `polar ${qm[0]} vs ${am[0]}`; }
    if (has(qt, 'פתרו')) { const k2 = -evr(rhs(qm[0])); for (const sz of sols(am[0], 'z')) { const z = ev(sz); const z2 = cmul(z, z); if (!close(z2.re, -k2) || !close(z2.im, 0)) return 'z^2'; } return true; }
    const z = ev(qm[0]), w = ev(am[0]); return (close(z.re, w.re) && close(z.im, w.im)) || `${qm[0]} = ${z.re}+${z.im}i vs ${am[0]}`;
  }
  if (id === 'g11-5-trigeq') {
    const eq = qm[0]; const f = d => evr(`(${lhs(eq)}) - (${rhs(eq)})`, { x: rad(d) });
    const want = new Set(); for (let d = 0; d < 360; d++) if (Math.abs(f(d)) < 1e-9) want.add(d);
    const got = new Set();
    for (const part of am[0].split(/,\s*(?=x)/)) {
      const m = part.match(/x = (±)?(?:(-?\d+)° \+ )?(\d+)°k/); if (!m) return 'unparsed ' + part;
      const base = +(m[2] || 0), per = +m[3]; const bases = m[1] ? [base, -base] : [base];
      for (const b of bases) for (let k = -3; k <= 3; k++) { const d = ((b + per * k) % 360 + 360) % 360; got.add(d); }
    }
    const A1 = [...want].sort((a, b) => a - b).join(), B1 = [...got].sort((a, b) => a - b).join();
    return A1 === B1 || `trig ${eq}: want ${A1} got ${B1}`;
  }

  // ---------- תבניות מילוליות ----------
  if (has(qt, 'מתוך') && has(qt, 'כמה הם')) return eqA(N[0] * N[1] / 100);
  if (has(qt, 'הוזל ב-') && has(qt, 'מה המחיר החדש')) return eqA(N[0] * (1 - N[1] / 100));
  if (has(qt, 'התייקר ב-') && has(qt, 'מה המחיר החדש')) return eqA(N[0] * (1 + N[1] / 100));
  if (has(qt, 'הם כמה אחוזים')) return eqA(100 * N[0] / N[1]);
  if (has(qt, 'אחרי הנחה של')) return eqA(N[1] / (1 - N[0] / 100));
  if (has(qt, 'ואחר כך הוזל')) { const net = (1 + N[0] / 100) * (1 - N[1] / 100) - 1; const exp = Math.round(net * 10000) / 100; if (exp === 0) return has(at, 'אין שינוי') || 'net'; return (close(A[0], Math.abs(exp)) && has(at, exp > 0 ? 'עלייה' : 'ירידה')) || `net ${exp} vs ${at}`; }
  if (has(qt, 'מצאו את x:')) { const [a, b, c] = nums(qm[1].replace(/[()\/]/g, ' ')); return eqA(a * c / b); }
  if (has(qt, 'כמה לא')) return eqA(N[0] * (1 - N[1] / 100));
  if (has(qt, 'בכמה אחוזים')) return eqA(100 * (N[1] - N[0]) / N[0]);
  if (has(qt, 'באותו קצב')) return eqA(N[0] * N[1] / N[2]);
  if (has(qt, 'מחלקים') && has(qt, 'ביחס')) { const [tot, a, b] = N; return eqA(tot * a / (a + b), tot * b / (a + b)); }
  if (has(qt, 'קנה מידה')) return eqA(N[N.length - 1]);
  if (has(qt, 'מתכון')) return eqA(N[1] / N[0] * N[2]);
  if (has(qt, 'זוויות צמודות')) return eqA(180 - N[0]);
  if (has(qt, 'הקודקודית')) return eqA(N[0]);
  if (has(qt, 'מה גודל הזווית השלישית')) return eqA(180 - N[0] - N[1]);
  if (has(qt, 'זווית הראש')) return eqA((180 - N[0]) / 2);
  if (has(qt, 'מלבן שאורכו')) return eqA(N[0] * N[1], 2 * (N[0] + N[1]));
  if (has(qt, 'משולש שבסיסו')) return eqA(N[0] * N[1] / 2);
  if (has(qt, 'מקבילית')) return eqA(N[0] * N[1]);
  if (has(qt, 'טרפז')) return eqA((N[0] + N[1]) * N[2] / 2);
  if (has(qt, 'ריבוע שהיקפו')) return eqA((N[0] / 4) ** 2);
  if (has(qt, 'מעגל שרדיוסו')) { const r = N[0]; return (close(A[0], r * r) && close(A[1], Math.PI * r * r, 1e-3) && close(A[2], 2 * r) && close(A[3], 2 * Math.PI * r, 1e-3)) || 'circle'; }
  if (has(qt, 'וההפרש ביניהם')) return eqA((N[0] + N[1]) / 2, (N[0] - N[1]) / 2);
  if (has(qt, 'גדול פי') && has(qt, 'וסכומם')) { const [k, S] = N; return eqA(S * k / (k + 1), S / (k + 1)); }
  if (has(qt, 'בני כמה הם היום')) { const [k, n, j] = N; const s0 = n * (j - 1) / (k - j); return eqA(s0, k * s0); }
  if (has(qt, 'גלגלים')) { const [n, W] = N; const c = (W - 2 * n) / 2; return eqA(c, n - c); }
  if (has(qt, 'כרטיס לילד')) { const [n, pa, pb, I] = N; const a = (pb * n - I) / (pb - pa); return eqA(a, n - a); }
  if (has(qt, 'עולים יחד')) { const [d, , , A0] = N; const pen = (A0 - 3 * d) / 5; return eqA(pen + d, pen); }
  if (has(qt, 'אורך מלבן גדול')) { const [d, P] = N; const w = (P / 2 - d) / 2; return eqA(w, w + d); }
  if (has(qt, 'עוקבים')) { const S = N[0]; return eqA(S / 3 - 1, S / 3, S / 3 + 1); }
  if (has(qt, 'מצאו את השיפוע')) { const [x1, y1, x2, y2] = N; return eqA((y2 - y1) / (x2 - x1)); }
  if (has(qt, 'מה ערך הפונקציה')) { const f = rhs(qm[0]); return eqA(evr(f, { x: evr(rhs(qm[1])) })); }
  if (has(qt, 'עבור איזה')) { const f = rhs(qm[0]); const x = A[0]; return close(evr(f, { x }), evr(rhs(qm[2]))) || 'x for y'; }
  if (has(qt, 'מצאו את משוואת הישר העובר בנקודות')) {
    const [x1, y1, x2, y2] = N; const L = rhs(am[0]);
    if (!close(evr(L, { x: x1 }), y1) || !close(evr(L, { x: x2 }), y2)) return 'line eq';
    const yi = A[A.length - 3] ?? null; void yi;
    const pY = am.find(t => /^\(0, /.test(t)), pX = am.find(t => /, 0\)$/.test(t)); const by = nums(pY)[1], xi = nums(pX)[0];
    return (close(evr(L, { x: 0 }), by) && close(evr(L, { x: xi }), 0)) || 'intercepts';
  }
  if (has(qt, 'נתונה הפרבולה')) {
    const f = rhs(qm[0]); const fx = x => evr(f, { x });
    const xs = am.find(t => t.includes(', 0)')).match(/\((-?[\d.]+), 0\)/g).map(s => +s.match(/-?[\d.]+/)[0]);
    if (!xs.every(x => close(fx(x), 0))) return 'roots';
    const yint = nums(am.find(t => /^\(0, /.test(t)))[1]; if (!close(fx(0), yint)) return 'yint';
    const [vx, vy] = nums(am[am.length - 1]); const a2 = deriv(x => deriv(fx, x), 0, 1e-3);
    if (!close(deriv(fx, vx), 0, 1e-5) || !close(fx(vx), vy)) return 'vertex';
    return has(at, a2 > 0 ? 'מינימום' : 'מקסימום') || 'min/max';
  }
  if (has(qt, 'אורכי הניצבים הם')) return eqA(Math.hypot(N[0], N[1]));
  if (has(qt, 'היתר') && has(qt, 'ואחד הניצבים')) return eqA(Math.sqrt(N[0] ** 2 - N[1] ** 2));
  if (has(qt, 'האלכסון')) return eqA(Math.hypot(N[0], N[1]));
  if (has(qt, 'היתר') && has(qt, 'וזווית חדה')) return approxA(N[0] * Math.sin(rad(N[1])));
  if (has(qt, 'מה אורך הניצב שמול הזווית')) return approxA(N[1] * Math.tan(rad(N[0])));
  if (has(qt, 'מה אורך היתר')) return approxA(N[1] / Math.cos(rad(N[0])));
  if (has(qt, 'הניצבים') && has(qt, 'מה גודל הזווית')) return Math.abs(Math.atan(N[0] / N[1]) * 180 / Math.PI - A[0]) <= 0.051 || 'angle';
  if (has(qt, 'אמצע הקטע שקצותיו')) { const [x1, y1, x2, y2] = N; return eqA((x1 + x2) / 2, (y1 + y2) / 2); }
  if (has(qt, 'מה המרחק בין הנקודות')) { const [x1, y1, x2, y2] = N; return eqA(Math.hypot(x2 - x1, y2 - y1)); }
  if (has(qt, 'ששיפועו')) { const L = rhs(am[0]); const [mm, x1, y1] = N; return (close(evr(L, { x: x1 }), y1) && close(deriv(x => evr(L, { x }), 0), mm, 1e-5)) || 'slope-point'; }
  if (has(qt, 'המאונך לישר')) { const L0 = rhs(qm[0]), L = rhs(am[0]); const [x1, y1] = nums(qm[1]); const m0 = deriv(x => evr(L0, { x }), 0), m1 = deriv(x => evr(L, { x }), 0); return (close(m0 * m1, -1, 1e-5) && close(evr(L, { x: x1 }), y1)) || 'perp'; }
  if (has(qt, 'נקודות החיתוך של הפרבולה')) { const f = rhs(qm[0]), g = rhs(qm[1]); const P = am[0].match(/\((-?[\d.]+), (-?[\d.]+)\)/g).map(s => nums(s)); if (P.length !== 2) return 'pts'; return P.every(([x, y]) => close(evr(f, { x }), y) && close(evr(g, { x }), y)) || 'intersection'; }
  if (has(qt, 'בצורת קודקוד')) { const f = rhs(qm[0]), g = rhs(am[0]); if (!equiv(f, g)) return 'vertex form'; const [vx, vy] = nums(am[1]); return (close(deriv(x => evr(f, { x }), vx), 0, 1e-5) && close(evr(f, { x: vx }), vy)) || 'vertex'; }

  // סדרות
  if (has(qt, 'סדרה חשבונית') || has(qt, 'בסדרה חשבונית')) {
    if (has(qt, 'וההפרש') && /מצאו את a/.test(qt)) { const [a1, d, n] = [N[1], N[2], N[3]]; return eqA(a1 + (n - 1) * d); }
    const t2 = qt;
    if (has(t2, 'סכום')) { const a1 = N[1], d = N[2], n = N[3]; return eqA(n * (2 * a1 + (n - 1) * d) / 2); }
    if (has(t2, 'מצאו את האיבר הראשון')) { const [k, ak, j, aj] = N; const d = (aj - ak) / (j - k); return eqA(1, ak - (k - 1) * d, d); }
    if (has(t2, 'מה המקום')) { const a1 = N[1], d = N[2], v = N[3]; return eqA((v - a1) / d + 1); }
    return 'arith?';
  }
  if (has(qt, 'סדרה הנדסית אינסופית')) { const a1 = N[1], q0 = N[2]; return close(evr(am[0]), a1 / (1 - q0)) || 'inf geo'; }
  if (has(qt, 'בסדרה הנדסית חיובית')) { const a2 = N[1], a4 = N[3]; const q0 = Math.sqrt(a4 / a2); return eqA(1, a2 / q0, q0); }
  if (has(qt, 'בסדרה הנדסית')) {
    const a1 = N[1], q0 = N[2];
    if (has(qt, 'סכום')) { const n = N[3]; return eqA(a1 * (q0 ** n - 1) / (q0 - 1)); }
    const n = N[3]; return eqA(a1 * q0 ** (n - 1));
  }
  // הסתברות
  if (has(qt, 'מטילים קובייה')) return close(evr(am[0]), (6 - N[0]) / 6) || 'die';
  if (has(qt, 'שתי קוביות')) { let c = 0; for (let a = 1; a <= 6; a++) for (let b = 1; b <= 6; b++) if (a + b === N[0]) c++; return close(evr(am[0]), c / 36) || 'dice'; }
  if (has(qt, 'מטבע הוגן 3')) return close(evr(am[0]), choose(3, N[1]) / 8) || 'coins';
  if (has(qt, 'מוציאים כדור אחד')) return close(evr(am[0]), N[0] / (N[0] + N[1])) || 'urn1';
  if (has(qt, 'מחזירים')) return close(evr(am[0]), (N[0] / (N[0] + N[1])) ** 2) || 'urn2';
  if (has(qt, 'יירד גשם')) return eqA(100 - N[0]);
  if (has(qt, 'בלי החזרה')) { const [R, B] = N, T = R + B; return close(evr(am[0]), 2 * R * B / (T * (T - 1))) || 'norepl'; }
  if (has(qt, 'בלתי תלויים')) { const pa = evr(qm[2].split('=')[1]), pb = evr(qm[3].split('=')[1]); const [x, y] = am[0].split(';').map(s => evr(s)); return (close(x, pa * pb) && close(y, pa + pb - pa * pb)) || 'indep'; }
  if (has(qt, 'בשכבה')) { const [a, b, c, d] = [N[0], N[1], N[3], N[4]]; return (close(evr(am[0]), (a + b) / (a + b + c + d)) && close(evr(am[1]), b / (b + d))) || `table ${N}`; }
  if (has(qt, 'לפגיעה במטרה')) { const p0 = evr(qm[0]), n = N[1], k = N[2]; return close(evr(am[0].split('≈')[0]), choose(n, k) * p0 ** k * (1 - p0) ** (n - k)) || 'bernoulli'; }
  if (has(qt, 'פגומים')) { const pS = evr(qm[0]), pp = evr(qm[1]), pf = evr(qm[2]); const tot = pS * pp + (1 - pS) * pf; return (close(evr(am[0]), tot) && close(evr(am[1]), pS * pp / tot)) || 'bayes'; }
  if (has(qt, 'נתונים:')) {
    const d = qm[0].split(',').map(Number); const n = d.length; const mean = d.reduce((a, b) => a + b) / n; const so = d.slice().sort((a, b) => a - b);
    const sd = Math.sqrt(d.reduce((a, v) => a + (v - mean) ** 2, 0) / n);
    return (close(A[0], mean) && close(A[1], so[(n - 1) / 2]) && close(A[2], so[n - 1] - so[0]) && Math.abs(A[3] - sd) < 0.006) || 'stats';
  }
  if (has(qt, 'הציון התקן')) { const [mu, s0, v] = N; return eqA((v - mu) / s0); }
  if (has(qt, 'גובה עצים')) return approxA(68.26);
  if (has(qt, 'גדולים מ-')) return approxA(15.87);
  if (has(qt, 'איזה אחוז מהנתונים בין')) return approxA(81.85);
  if (has(qt, 'מוצרים. המשקל')) { const [Nn] = N; return Math.abs(A[0] - Nn * 0.0227) <= 0.5 || 'normal count'; }
  // טריגונומטריה כללית
  if (has(qt, 'מצאו את BC')) { const [c, b, Aa] = N; return approxA(Math.sqrt(b * b + c * c - 2 * b * c * Math.cos(rad(Aa)))); }
  if (has(qt, 'מצאו את AC ואת')) { const [Aa, Bb, a] = N; return (approxA(a * Math.sin(rad(Bb)) / Math.sin(rad(Aa))) === true && close(A[1], 180 - Aa - Bb)) || 'sine law'; }
  if (has(qt, 'אורכי צלעות משולש')) { const [a, b, c] = N; return approxA(Math.acos((a * a + b * b - c * c) / (2 * a * b)) * 180 / Math.PI, 0, 0.002); }
  if (has(qt, 'מה שטח המשולש')) { const [b, c, Aa] = N; return approxA(0.5 * b * c * Math.sin(rad(Aa))); }
  // מעגל
  if (has(qt, 'המרכז והרדיוס')) {
    const eq = qm[0]; const [cx, cy, R] = A; const f = (x, y) => evr(`(${lhs(eq)}) - (${rhs(eq)})`, { x, y });
    for (let k = 0; k < 8; k++) { const t = k * 0.7; if (!close(f(cx + R * Math.cos(t), cy + R * Math.sin(t)), 0, 1e-7)) return 'circle center/radius'; }
    return close(f(cx, cy), -R * R) || 'center';
  }
  if (has(qt, 'משוואת המעגל')) {
    const eq = am[0]; const f = (x, y) => evr(`(${lhs(eq)}) - (${rhs(eq)})`, { x, y });
    const cx = N[0], cy = N[1];
    if (has(qt, 'ורדיוסו')) { const R = N[2]; return (close(f(cx + R, cy), 0) && close(f(cx, cy), -R * R)) || 'circle eq'; }
    const px = N[2], py = N[3]; return (close(f(px, py), 0) && f(cx, cy) < 0 && close(f(cx + 1e-3, cy), f(cx - 1e-3, cy), 1e-6)) || 'circle through';
  }
  // חקירה
  if (has(qt, 'נקודות הקיצון וקבעו')) {
    const f = rhs(qm[0]); const fx = x => evr(f, { x });
    const mx = nums(am[0]), mn = nums(am[1]);
    if (!close(deriv(fx, mx[0]), 0, 1e-4) || !close(fx(mx[0]), mx[1]) || !close(deriv(fx, mn[0]), 0, 1e-4) || !close(fx(mn[0]), mn[1])) return 'extrema';
    if (!(fx(mx[0]) > fx(mx[0] + 0.1) && fx(mx[0]) > fx(mx[0] - 0.1))) return 'max type';
    const rising = deriv(fx, Math.min(mx[0], mn[0]) - 1) > 0; const incPart = at.split('עולה:')[1].split('יורדת:')[0];
    return (rising ? incPart.includes('או') : !incPart.includes('או')) || 'intervals';
  }
  if (has(qt, 'תחום הגדרה. ב.')) {
    const f = rhs(qm[0]); const fx = x => evr(f, { x });
    const xa = nums(am[0])[0]; if (Number.isFinite(fx(xa))) return 'domain';
    if (nums(am[1])[0] !== xa) return 'vasym';
    if (!close(fx(1e7), nums(am[2])[0], 1e-5)) return 'hasym';
    const xi = evr(am[3].match(/^\((.*), 0\)$/)[1]); const yi = evr(am[4].match(/^\(0, (.*)\)$/)[1]);
    if (!close(fx(xi), 0, 1e-9) || !close(fx(0), yi)) return 'intercepts';
    const inc = deriv(fx, xa + 1) > 0; return has(at, inc ? 'עולה' : 'יורדת') || 'mono';
  }
  if (has(qt, 'מצאו תחום הגדרה, אסימפטוטות, ונקודות קיצון')) {
    const f = rhs(qm[0]); const fx = x => evr(f, { x }); const mn = nums(am[3]), mx = nums(am[4]);
    return (close(deriv(fx, mn[0]), 0, 1e-4) && close(fx(mn[0]), mn[1]) && close(fx(mx[0]), mx[1]) && fx(mn[0] + 0.1) > fx(mn[0]) && fx(mx[0] + 0.1) < fx(mx[0])) || 'x+k/x';
  }
  if (has(qt, 'חותכים ריבוע')) { const k = N[0] / 6; return eqA(k, 16 * k ** 3); }
  if (has(qt, 'ששטחו מקסימלי')) { const P = N[0]; return eqA(P / 4, P * P / 16); }
  if (has(qt, 'שמכפלתם מקסימלית')) { const S = N[0]; return eqA(S / 2, S / 2, S * S / 4); }
  if (has(qt, 'לא מגודר')) { const L = N[0]; return eqA(L / 4, L / 2, L * L / 8); }
  if (has(qt, 'סכום ריבועיהם')) { const S = N[0]; return eqA(S / 2, S / 2); }
  if (has(qt, 'שסכומם מינימלי')) { const P = N[0]; return eqA(Math.sqrt(P), Math.sqrt(P), 2 * Math.sqrt(P)); }
  // גדילה ודעיכה
  if (has(qt, 'הופקדו')) { const [M0, p, n] = N; return approxA(M0 * (1 + p / 100) ** n, 0, 1e-6); }
  if (has(qt, 'יורד ב-')) { const [M0, p, n] = N; return approxA(M0 * (1 - p / 100) ** n, 0, 1e-6); }
  if (has(qt, 'מחצית החיים')) { const [h, g, t] = N; return close(evr(am[0]), g / 2 ** (t / h)) || 'half-life'; }
  if (has(qt, 'באחוז קבוע')) { const [M0, M1, n] = N; return Math.abs(((M1 / M0) ** (1 / n) - 1) * 100 - A[0]) < 0.05 || 'growth rate'; }
  if (has(qt, 'יוכפל')) { const p = N[0]; return approxA(Math.log(2) / Math.log(1 + p / 100), A.length - 1); }
  // וקטורים
  if (has(qt, 'חשבו את u +') || has(qt, 'חשבו את u -') || /חשבו את u/.test(qt)) {
    const u = N.slice(0, 3), v = N.slice(3, 6); const k = (qm[2].match(/u \+ (-?\d*)v/) || [])[1]; const kk = k === '' ? 1 : k === '-' ? -1 : +k;
    return eqA(...u.map((x, j) => x + kk * v[j]));
  }
  if (has(qt, 'המכפלה הסקלרית')) return eqA(N[0] * N[3] + N[1] * N[4] + N[2] * N[5]);
  if (has(qt, 'מה אורך הווקטור')) return eqA(Math.hypot(N[0], N[1], N[2]));
  if (has(qt, 'מצאו את הזווית בין')) { const u = N.slice(0, 3), v = N.slice(3, 6); const c = (u[0] * v[0] + u[1] * v[1] + u[2] * v[2]) / (Math.hypot(...u) * Math.hypot(...v)); return approxA(Math.acos(c) * 180 / Math.PI, 0, 0.002); }
  if (has(qt, 'מאונכים')) { const [a, b, c, , k] = N; return eqA(-(2 * a + k * b) / c); }
  if (has(qt, 'ואת אמצע הקטע')) { const P = N.slice(0, 3), Q = N.slice(3, 6); return eqA(...Q.map((x, j) => x - P[j]), ...Q.map((x, j) => (x + P[j]) / 2)); }
  // תנועה
  if (has(qt, 'איזה מרחק עברה')) return eqA(N[0] * N[1]);
  if (has(qt, 'ייפגשו')) { const [D, v1, v2] = N; return eqA(D / (v1 + v2)); }
  if (has(qt, 'מה מהירותו')) return eqA(N[0] / N[1]);
  if (has(qt, 'תשיג')) { const [v1, h1, v2] = N; return eqA(v1 * h1 / (v2 - v1)); }
  if (has(qt, 'יעבדו יחד')) { const [a, b] = N; return eqA(a * b / (a + b)); }
  if (has(qt, 'נגד הזרם')) { const [vb, vc, D] = N; return eqA(D / (vb - vc)); }
  if (has(qt, 'בדרך חזרה')) { const [D, h, dv] = N; return approxA(D / (D / h + dv)); }
  return 'NO CHECKER';
}

let bad = 0, total = 0; const noCheck = [];
for (const s of sheets.filter(s => !s.field)) { // מדעי המחשב נבדק ב-verify-cs.js
  const qs = s.gen(rng(s.seed)).flatMap(q => q.parts || [q]); // מבחן: כל סעיף נבדק לפי הדף שממנו הגיע
  qs.forEach((q, i) => {
    total++;
    let r;
    try { r = check(q.src ? { id: q.src } : s, q); } catch (e) { r = 'ERROR ' + e.message; }
    if (r !== true) { bad++; if (r === 'NO CHECKER') noCheck.push(`${s.id}#${i + 1}`); else console.log(`${s.id} #${i + 1}: ${r}\n   Q: ${text(q.q)}\n   A: ${text(q.a)}`); }
  });
}
console.log(`\nchecked ${total}, problems ${bad}, without checker ${noCheck.length}`);
if (noCheck.length) console.log(noCheck.slice(0, 40).join(' '));

// בדיקת הבודק: משנים ספרה אחת בכל תשובה, ומוודאים שהבודק תופס את זה
if (process.argv.includes('--mutate')) {
  let caught = 0, tried = 0; const missed = {};
  for (const s of sheets.filter(s => !s.field)) {
    const qs = s.gen(rng(s.seed)).flatMap(q => q.parts || [q]); // מבחן: כל סעיף נבדק לפי הדף שממנו הגיע
    for (const q of qs) {
      const a2 = q.a.replace(/(>[^<]*?)(\d)/, (_, pre, d) => pre + ((+d + 3) % 10));
      if (a2 === q.a) continue;
      tried++;
      let r; try { r = check(q.src ? { id: q.src } : s, { q: q.q, a: a2 }); } catch (e) { r = 'err'; }
      if (r !== true) caught++; else missed[s.id] = (missed[s.id] || 0) + 1;
    }
  }
  console.log(`mutations caught ${caught}/${tried}`, missed);
}

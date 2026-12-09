// דפי עבודה במדעי המחשב, כיתות ז'-י"ב. כל קטע קוד נכתב פעם אחת בתחביר מקוצר (@P, @LEN, ...)
// ומוצג גם ב-Java וגם ב-C#. הפלט הצפוי מחושב כאן ב-JS, ו-verify-cs.js מריץ את הקוד האמיתי בשתי השפות ומשווה.
const CS = {};

// ---------- תרגום התחביר המקוצר לשתי השפות ----------
const cap = s => s[0].toUpperCase() + s.slice(1);
function splitArgs(s) {
  const out = []; let depth = 0, cur = '', q = null;
  for (const ch of s) {
    if (q) { cur += ch; if (ch === q) q = null; continue; }
    if (ch === '"' || ch === "'") { q = ch; cur += ch; continue; }
    if ('({['.includes(ch)) depth++;
    if (')}]'.includes(ch)) depth--;
    if (ch === ',' && depth === 0) { out.push(cur.trim()); cur = ''; continue; }
    cur += ch;
  }
  if (cur.trim() !== '' || out.length) out.push(cur.trim());
  return out;
}
const isNum = s => /^-?\d+$/.test(s);
const RULES = {
  P: (J, a) => J ? `System.out.println(${a[0] ?? ''})` : `Console.WriteLine(${a[0] ?? ''})`,
  W: (J, a) => J ? `System.out.print(${a[0]})` : `Console.Write(${a[0]})`,
  STR: J => J ? 'String' : 'string',
  BOOL: J => J ? 'boolean' : 'bool',
  LEN: (J, a) => J ? `${a[0]}.length` : `${a[0]}.Length`,
  SLEN: (J, a) => J ? `${a[0]}.length()` : `${a[0]}.Length`,
  CH: (J, a) => J ? `${a[0]}.charAt(${a[1]})` : `${a[0]}[${a[1]}]`,
  SUB: (J, a) => J ? `${a[0]}.substring(${a[1]}, ${a[2]})`
    : `${a[0]}.Substring(${a[1]}, ${isNum(a[1]) && isNum(a[2]) ? +a[2] - +a[1] : a[1] === '0' ? a[2] : `${a[2]} - ${a[1]}`})`,
  SUB1: (J, a) => J ? `${a[0]}.substring(${a[1]})` : `${a[0]}.Substring(${a[1]})`,
  UP: (J, a) => J ? `${a[0]}.toUpperCase()` : `${a[0]}.ToUpper()`,
  IDX: (J, a) => J ? `${a[0]}.indexOf(${a[1]})` : `${a[0]}.IndexOf(${a[1]})`,
  MAX: (J, a) => `Math.${J ? 'max' : 'Max'}(${a.join(', ')})`,
  MIN: (J, a) => `Math.${J ? 'min' : 'Min'}(${a.join(', ')})`,
  ABS: (J, a) => `Math.${J ? 'abs' : 'Abs'}(${a[0]})`,
  FN: (J, a) => J ? a[0] : cap(a[0]),
  EACH: (J, a) => J ? `for (${a[0]} : ${a[1]})` : `foreach (${a[0]} in ${a[1]})`,
  T2: J => J ? 'int[][]' : 'int[,]',
  AT: (J, a) => J ? `${a[0]}[${a[1]}][${a[2]}]` : `${a[0]}[${a[1]}, ${a[2]}]`,
  ROWS: (J, a) => J ? `${a[0]}.length` : `${a[0]}.GetLength(0)`,
  COLS: (J, a) => J ? `${a[0]}[0].length` : `${a[0]}.GetLength(1)`,
};
function render(src, lang) {
  const J = lang === 'java';
  let out = '', i = 0;
  while (i < src.length) {
    const mm = /^@([A-Z0-9]+)/.exec(src.slice(i));
    if (!mm) { out += src[i++]; continue; }
    const name = mm[1]; i += mm[0].length;
    let args = [];
    if (src[i] === '(') {
      let depth = 0, j = i, q = null;
      for (; j < src.length; j++) {
        const ch = src[j];
        if (q) { if (ch === q) q = null; continue; }
        if (ch === '"' || ch === "'") { q = ch; continue; }
        if (ch === '(') depth++;
        if (ch === ')' && --depth === 0) break;
      }
      args = splitArgs(src.slice(i + 1, j)).map(a => render(a, lang));
      i = j + 1;
    }
    if (!RULES[name]) throw new Error('unknown marker @' + name);
    out += RULES[name](J, args);
  }
  return out;
}
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
const ind = (s, n = 4) => s.split('\n').map(l => (l ? ' '.repeat(n) + l : l)).join('\n');

// קטע קוד: decl = מחלקות ופעולות (לא חובה), body = הפקודות. out = הפלט הצפוי.
function prog(text, { decl = '', body, out }) {
  const show = lang => esc([decl && render(decl, lang).trim(), render(body, lang).trim()].filter(Boolean).join('\n\n'));
  const q = `${text}<div class="code2"><div class="code"><div class="lang">Java</div><pre>${show('java')}</pre></div><div class="code"><div class="lang">C#</div><pre>${show('cs')}</pre></div></div>`;
  const o = String(out).replace(/[ \t]+$/gm, '').replace(/\n+$/, '');
  const a = o.includes('\n') ? `<pre class="out">${esc(o)}</pre>` : `<span class="mono">${esc(o)}</span>`;
  return { q, a, run: { decl, body, out: o } };
}
const WHAT = 'מה יודפס?';
// רשימה של שאלות בלי חזרות על אותו קוד
function collect(n, r, makers) {
  const out = [], seen = new Set();
  let guard = 0;
  while (out.length < n && guard++ < n * 40) {
    const q = r.pick(makers)();
    if (seen.has(q.q)) continue;
    seen.add(q.q); out.push(q);
  }
  return out;
}
// כל סוג לפחות פעם אחת, ואז עוד לפי הסדר
function rotate(n, r, makers) {
  const out = [], seen = new Set();
  let k = 0, guard = 0;
  while (out.length < n && guard++ < n * 40) {
    const q = makers[k % makers.length](); k++;
    if (seen.has(q.q)) continue;
    seen.add(q.q); out.push(q);
  }
  return out;
}

// ---------- בסיסי ספירה (בלי קוד) ----------
CS.base = (r, lvl) => {
  const box = (s, b) => `<span class="mono">${s}</span><sub>${b}</sub>`;
  const mk = {
    d2b: () => { const n = r.ri(lvl === 'בסיסי' ? 5 : 40, lvl === 'בסיסי' ? 63 : 255); return { q: `המירו לבסיס 2: ${box(n, 10)}`, a: box(n.toString(2), 2), base: { from: 10, to: 2, v: String(n), ans: n.toString(2) } }; },
    b2d: () => { const n = r.ri(lvl === 'בסיסי' ? 5 : 40, lvl === 'בסיסי' ? 63 : 255); const s = n.toString(2); return { q: `המירו לבסיס 10: ${box(s, 2)}`, a: box(n, 10), base: { from: 2, to: 10, v: s, ans: String(n) } }; },
    h2d: () => { const n = r.ri(20, 255); const s = n.toString(16).toUpperCase(); return { q: `המירו לבסיס 10: ${box(s, 16)}`, a: box(n, 10), base: { from: 16, to: 10, v: s, ans: String(n) } }; },
    d2h: () => { const n = r.ri(20, 255); const s = n.toString(16).toUpperCase(); return { q: `המירו לבסיס 16: ${box(n, 10)}`, a: box(s, 16), base: { from: 10, to: 16, v: String(n), ans: s } }; },
    b2h: () => { const n = r.ri(40, 255); const s = n.toString(2), h = n.toString(16).toUpperCase(); return { q: `המירו לבסיס 16: ${box(s, 2)}`, a: box(h, 16), base: { from: 2, to: 16, v: s, ans: h } }; },
    add: () => { const x = r.ri(5, 40), y = r.ri(5, 40); const sx = x.toString(2), sy = y.toString(2), s = (x + y).toString(2); return { q: `חברו בבסיס 2: ${box(sx, 2)} + ${box(sy, 2)}`, a: box(s, 2), base: { add: [sx, sy], ans: s } }; },
    d2o: () => { const n = r.ri(9, 120); const s = n.toString(8); return { q: `המירו לבסיס 8: ${box(n, 10)}`, a: box(s, 8), base: { from: 10, to: 8, v: String(n), ans: s } }; },
  };
  const list = lvl === 'בסיסי' ? [mk.d2b, mk.b2d, mk.d2b, mk.b2d, mk.d2o] : [mk.d2b, mk.b2d, mk.h2d, mk.d2h, mk.b2h, mk.add];
  return rotate(lvl === 'בסיסי' ? 18 : 18, r, list);
};

// ---------- משתנים והשמה ----------
CS.vars = r => rotate(12, r, [
  () => { const a = r.ri(2, 20), b = r.ri(2, 20);
    return prog(WHAT, { body: `int a = ${a};\nint b = ${b};\na = a + b;\nb = a - b;\na = a - b;\n@P(a + " " + b);`, out: `${b} ${a}` }); },
  () => { const x = r.ri(3, 12), k = r.ri(2, 5), mm = r.ri(1, 9), d = r.ri(2, 4);
    return prog(WHAT, { body: `int x = ${x};\nx = x * ${k};\nx = x - ${mm};\nx = x / ${d};\n@P(x);`, out: Math.trunc((x * k - mm) / d) }); },
  () => { const n = r.ri(102, 987);
    return prog(WHAT, { body: `int n = ${n};\n@P(n % 10);\n@P(n / 10 % 10);\n@P(n / 100);`, out: `${n % 10}\n${Math.trunc(n / 10) % 10}\n${Math.trunc(n / 100)}` }); },
  () => { const a = r.ri(10, 60), b = r.ri(3, 9);
    return prog(WHAT, { body: `int a = ${a};\nint b = ${b};\n@P(a / b);\n@P(a % b);`, out: `${Math.trunc(a / b)}\n${a % b}` }); },
  () => { const s = r.ri(2, 15), k = r.ri(2, 9);
    return prog(WHAT, { body: `int t = ${s};\nt += ${k};\nt *= 2;\nt--;\n@P(t);`, out: (s + k) * 2 - 1 }); },
  () => { const a = r.ri(1, 9), b = r.ri(1, 9);
    return prog(WHAT, { body: `int a = ${a};\nint b = ${b};\n@P("sum=" + a + b);\n@P(a + b + "!");\n@P("sum=" + (a + b));`, out: `sum=${a}${b}\n${a + b}!\nsum=${a + b}` }); },
  () => { const a = r.ri(2, 9), b = r.ri(2, 9), c = r.ri(2, 9);
    return prog(WHAT, { body: `int x = ${a};\nint y = ${b};\nint z = ${c};\nx = y;\ny = z;\nz = x;\n@P(x + " " + y + " " + z);`, out: `${b} ${c} ${b}` }); },
  () => { const a = r.ri(2, 6), b = r.ri(2, 6);
    return prog(WHAT, { body: `int a = ${a};\nint b = a * ${b};\na = b - a;\nb = b + a;\n@P(a);\n@P(b);`, out: `${a * b - a}\n${a * b + (a * b - a)}` }); },
]);

// ---------- תנאים ----------
CS.ifs = (r, lvl) => {
  const basic = [
    () => { const x = r.ri(1, 30), k = r.ri(5, 25);
      return prog(WHAT, { body: `int x = ${x};\nif (x > ${k})\n    @P("big");\nelse\n    @P("small");`, out: x > k ? 'big' : 'small' }); },
    () => { const g = r.ri(40, 100);
      return prog(WHAT, { body: `int g = ${g};\nif (g >= 90)\n    @P("A");\nelse if (g >= 75)\n    @P("B");\nelse if (g >= 55)\n    @P("C");\nelse\n    @P("D");`, out: g >= 90 ? 'A' : g >= 75 ? 'B' : g >= 55 ? 'C' : 'D' }); },
    () => { const x = r.ri(3, 40);
      return prog(WHAT, { body: `int x = ${x};\nif (x % 2 == 0)\n    x = x / 2;\nelse\n    x = 3 * x + 1;\n@P(x);`, out: x % 2 === 0 ? x / 2 : 3 * x + 1 }); },
    () => { const a = r.ri(1, 20), b = r.ri(1, 20), c = r.ri(1, 20);
      return prog(WHAT, { body: `int a = ${a}, b = ${b}, c = ${c};\nint m = a;\nif (b > m)\n    m = b;\nif (c > m)\n    m = c;\n@P(m);`, out: Math.max(a, b, c) }); },
    () => { const x = r.ri(-10, 10);
      return prog(WHAT, { body: `int x = ${x};\nif (x < 0)\n    x = -x;\nx = x + 1;\n@P(x);`, out: Math.abs(x) + 1 }); },
  ];
  const adv = [
    () => { const a = r.ri(1, 20), b = r.ri(1, 20);
      const o = (a > b && a % 2 === 0) ? 'one' : (a < b || b % 3 === 0) ? 'two' : 'three';
      return prog(WHAT, { body: `int a = ${a}, b = ${b};\nif (a > b && a % 2 == 0)\n    @P("one");\nelse if (a < b || b % 3 == 0)\n    @P("two");\nelse\n    @P("three");`, out: o }); },
    () => { const x = r.ri(1, 50);
      const o = !(x > 10) ? 'low' : (x % 5 === 0 ? 'five' : 'other');
      return prog(WHAT, { body: `int x = ${x};\nif (!(x > 10))\n    @P("low");\nelse if (x % 5 == 0)\n    @P("five");\nelse\n    @P("other");`, out: o }); },
    () => { const y = r.pick([1900, 2000, 2024, 2023, 2100, 2016, 2019, 2400]);
      const leap = (y % 4 === 0 && y % 100 !== 0) || y % 400 === 0;
      return prog(WHAT, { body: `int y = ${y};\nif ((y % 4 == 0 && y % 100 != 0) || y % 400 == 0)\n    @P("leap");\nelse\n    @P("regular");`, out: leap ? 'leap' : 'regular' }); },
    () => { const a = r.ri(1, 15), b = r.ri(1, 15);
      let c = 0; if (a > 5) c++; if (b > 5) c++; if (a + b > 20) c += 2;
      return prog(WHAT, { body: `int a = ${a}, b = ${b};\nint c = 0;\nif (a > 5)\n    c++;\nif (b > 5)\n    c++;\nif (a + b > 20)\n    c += 2;\n@P(c);`, out: c }); },
    () => { const x = r.ri(1, 30), y = r.ri(1, 30);
      let o; if (x > 10) { if (y > 10) o = x + y; else o = x - y; } else o = x * 2;
      return prog(WHAT, { body: `int x = ${x}, y = ${y};\nif (x > 10) {\n    if (y > 10)\n        @P(x + y);\n    else\n        @P(x - y);\n} else {\n    @P(x * 2);\n}`, out: o }); },
    () => { const h = r.ri(0, 23);
      const o = h >= 6 && h < 12 ? 'morning' : h >= 12 && h < 18 ? 'noon' : 'night';
      return prog(WHAT, { body: `int h = ${h};\nif (h >= 6 && h < 12)\n    @P("morning");\nelse if (h >= 12 && h < 18)\n    @P("noon");\nelse\n    @P("night");`, out: o }); },
  ];
  return rotate(12, r, lvl === 'בסיסי' ? basic : adv);
};

// ---------- לולאת for ----------
CS.forLoop = (r, lvl) => {
  const basic = [
    () => { const a = r.ri(0, 5), s = r.ri(2, 4), b = a + s * r.ri(3, 5);
      const o = []; for (let i = a; i <= b; i += s) o.push(i);
      return prog(WHAT, { body: `for (int i = ${a}; i <= ${b}; i += ${s})\n    @W(i + " ");`, out: o.join(' ') }); },
    () => { const n = r.ri(4, 12); let s = 0; for (let i = 1; i <= n; i++) s += i;
      return prog(WHAT, { body: `int sum = 0;\nfor (int i = 1; i <= ${n}; i++)\n    sum += i;\n@P(sum);`, out: s }); },
    () => { const n = r.ri(20, 60), k = r.ri(3, 7); let c = 0; for (let i = 1; i <= n; i++) if (i % k === 0) c++;
      return prog(WHAT, { body: `int count = 0;\nfor (int i = 1; i <= ${n}; i++)\n    if (i % ${k} == 0)\n        count++;\n@P(count);`, out: c }); },
    () => { const n = r.ri(3, 6); let p = 1; for (let i = 1; i <= n; i++) p *= i;
      return prog(WHAT, { body: `int p = 1;\nfor (int i = 1; i <= ${n}; i++)\n    p = p * i;\n@P(p);`, out: p }); },
    () => { const n = r.ri(15, 40), d = r.ri(3, 6); let c = 0; for (let i = n; i > 0; i -= d) c++;
      return prog(WHAT, { body: `int count = 0;\nfor (int i = ${n}; i > 0; i -= ${d})\n    count++;\n@P(count);`, out: c }); },
    () => { const n = r.ri(4, 7); const o = []; for (let i = n; i >= 1; i--) o.push(i * i);
      return prog(WHAT, { body: `for (int i = ${n}; i >= 1; i--)\n    @W(i * i + " ");`, out: o.join(' ') }); },
  ];
  const adv = [
    () => { const n = r.ri(15, 40); let s = 0; for (let i = 1; i <= n; i++) if (i % 3 === 0 || i % 5 === 0) s += i;
      return prog(WHAT, { body: `int s = 0;\nfor (int i = 1; i <= ${n}; i++)\n    if (i % 3 == 0 || i % 5 == 0)\n        s += i;\n@P(s);`, out: s }); },
    () => { const n = r.ri(6, 10); let a = 0, b = 1; for (let i = 0; i < n; i++) { const t = a + b; a = b; b = t; }
      return prog(WHAT, { body: `int a = 0, b = 1;\nfor (int i = 0; i < ${n}; i++) {\n    int t = a + b;\n    a = b;\n    b = t;\n}\n@P(a);`, out: a }); },
    () => { const n = r.pick([12, 18, 20, 24, 28, 30, 36, 45]); const o = []; for (let i = 1; i <= n; i++) if (n % i === 0) o.push(i);
      return prog(WHAT, { body: `int n = ${n};\nfor (int i = 1; i <= n; i++)\n    if (n % i == 0)\n        @W(i + " ");`, out: o.join(' ') }); },
    () => { const b = r.ri(2, 3), e = r.ri(3, 6); let p = 1; for (let i = 0; i < e; i++) p *= b;
      return prog(WHAT, { body: `int p = 1;\nfor (int i = 0; i < ${e}; i++)\n    p *= ${b};\n@P(p);`, out: p }); },
    () => { const n = r.ri(5, 9); let s = 0; for (let i = 1; i <= n; i++) s += (i % 2 === 0 ? i : -i);
      return prog(WHAT, { body: `int s = 0;\nfor (int i = 1; i <= ${n}; i++) {\n    if (i % 2 == 0)\n        s += i;\n    else\n        s -= i;\n}\n@P(s);`, out: s }); },
    () => { const n = r.ri(4, 8), x = r.ri(2, 5); let m = 0, last = 0; for (let i = 1; i <= n; i++) { last = (i * x) % 7; if (last > m) m = last; }
      return prog(WHAT, { body: `int max = 0;\nfor (int i = 1; i <= ${n}; i++) {\n    int v = i * ${x} % 7;\n    if (v > max)\n        max = v;\n}\n@P(max);`, out: m }); },
  ];
  return rotate(12, r, lvl === 'בסיסי' ? basic : adv);
};

// ---------- לולאת while ----------
CS.whileLoop = (r, lvl) => {
  const basic = [
    () => { const n = r.ri(1000, 99999); let s = 0, x = n; while (x > 0) { s += x % 10; x = Math.trunc(x / 10); }
      return prog(WHAT, { body: `int n = ${n};\nint s = 0;\nwhile (n > 0) {\n    s += n % 10;\n    n = n / 10;\n}\n@P(s);`, out: s }); },
    () => { const x0 = r.ri(1, 5), lim = r.ri(40, 300); let x = x0, c = 0; while (x < lim) { x *= 2; c++; }
      return prog(WHAT, { body: `int x = ${x0};\nint count = 0;\nwhile (x < ${lim}) {\n    x = x * 2;\n    count++;\n}\n@P(count + " " + x);`, out: `${c} ${x}` }); },
    () => { const n = r.ri(100, 99999); let c = 0, x = n; while (x > 0) { c++; x = Math.trunc(x / 10); }
      return prog(WHAT, { body: `int n = ${n};\nint digits = 0;\nwhile (n > 0) {\n    digits++;\n    n /= 10;\n}\n@P(digits);`, out: c }); },
    () => { const a = r.ri(30, 90), d = r.ri(4, 9); let x = a; const o = []; while (x > 0) { o.push(x); x -= d; }
      return prog(WHAT, { body: `int x = ${a};\nwhile (x > 0) {\n    @W(x + " ");\n    x -= ${d};\n}`, out: o.join(' ') }); },
    () => { const s = r.ri(20, 60); let sum = 0, i = 0; while (sum < s) { i++; sum += i; }
      return prog(WHAT, { body: `int sum = 0, i = 0;\nwhile (sum < ${s}) {\n    i++;\n    sum += i;\n}\n@P(i + " " + sum);`, out: `${i} ${sum}` }); },
  ];
  const adv = [
    () => { const n = r.ri(1000, 98765); let rev = 0, x = n; while (x > 0) { rev = rev * 10 + x % 10; x = Math.trunc(x / 10); }
      return prog(WHAT, { body: `int n = ${n};\nint rev = 0;\nwhile (n > 0) {\n    rev = rev * 10 + n % 10;\n    n /= 10;\n}\n@P(rev);`, out: rev }); },
    () => { let a = r.ri(20, 120), b = r.ri(10, 90); const a0 = a, b0 = b; while (b !== 0) { const t = a % b; a = b; b = t; }
      return prog(WHAT, { body: `int a = ${a0}, b = ${b0};\nwhile (b != 0) {\n    int t = a % b;\n    a = b;\n    b = t;\n}\n@P(a);`, out: a }); },
    () => { const n0 = r.ri(3, 15); let n = n0, c = 0; while (n !== 1) { n = n % 2 === 0 ? n / 2 : 3 * n + 1; c++; }
      return prog(WHAT, { body: `int n = ${n0};\nint steps = 0;\nwhile (n != 1) {\n    if (n % 2 == 0)\n        n = n / 2;\n    else\n        n = 3 * n + 1;\n    steps++;\n}\n@P(steps);`, out: c }); },
    () => { const n = r.ri(10000, 99999), dgt = r.ri(1, 9); let c = 0, x = n; while (x > 0) { if (x % 10 > dgt) c++; x = Math.trunc(x / 10); }
      return prog(WHAT, { body: `int n = ${n};\nint count = 0;\nwhile (n > 0) {\n    if (n % 10 > ${dgt})\n        count++;\n    n /= 10;\n}\n@P(count);`, out: c }); },
    () => { const n = r.ri(20, 200); let x = n; const o = []; while (x > 0) { o.push(x % 2); x = Math.trunc(x / 2); }
      return prog(WHAT, { body: `int n = ${n};\nwhile (n > 0) {\n    @W(n % 2);\n    n = n / 2;\n}`, out: o.join('') }); },
    () => { const n = r.pick([84, 90, 60, 126, 150, 72, 98, 132]); let x = n, d = 2; const o = []; while (x > 1) { if (x % d === 0) { o.push(d); x /= d; } else d++; }
      return prog(WHAT, { body: `int n = ${n};\nint d = 2;\nwhile (n > 1) {\n    if (n % d == 0) {\n        @W(d + " ");\n        n = n / d;\n    } else {\n        d++;\n    }\n}`, out: o.join(' ') }); },
  ];
  return rotate(12, r, lvl === 'בסיסי' ? basic : adv);
};

// ---------- לולאות מקוננות ----------
CS.nested = r => rotate(12, r, [
  () => { const a = r.ri(2, 6), b = r.ri(2, 6);
    return prog(WHAT, { body: `int count = 0;\nfor (int i = 0; i < ${a}; i++)\n    for (int j = 0; j < ${b}; j++)\n        count++;\n@P(count);`, out: a * b }); },
  () => { const n = r.ri(4, 8); let c = 0; for (let i = 0; i < n; i++) for (let j = 0; j < i; j++) c++;
    return prog(WHAT, { body: `int count = 0;\nfor (int i = 0; i < ${n}; i++)\n    for (int j = 0; j < i; j++)\n        count++;\n@P(count);`, out: c }); },
  () => { const n = r.ri(3, 5); const o = []; for (let i = 1; i <= n; i++) o.push('*'.repeat(i));
    return prog(WHAT, { body: `for (int i = 1; i <= ${n}; i++) {\n    for (int j = 1; j <= i; j++)\n        @W("*");\n    @P();\n}`, out: o.join('\n') }); },
  () => { const n = r.ri(3, 5); const o = []; for (let i = n; i >= 1; i--) { let s = ''; for (let j = 1; j <= i; j++) s += j; o.push(s); }
    return prog(WHAT, { body: `for (int i = ${n}; i >= 1; i--) {\n    for (int j = 1; j <= i; j++)\n        @W(j);\n    @P();\n}`, out: o.join('\n') }); },
  () => { const a = r.ri(2, 4), b = r.ri(2, 4); const o = []; for (let i = 1; i <= a; i++) { const l = []; for (let j = 1; j <= b; j++) l.push(i * j); o.push(l.join(' ')); }
    return prog(WHAT, { body: `for (int i = 1; i <= ${a}; i++) {\n    for (int j = 1; j <= ${b}; j++)\n        @W(i * j + " ");\n    @P();\n}`, out: o.join('\n') }); },
  () => { const n = r.ri(3, 6); let s = 0; for (let i = 1; i <= n; i++) for (let j = i; j <= n; j++) s += 1;
    return prog(WHAT, { body: `int s = 0;\nfor (int i = 1; i <= ${n}; i++)\n    for (int j = i; j <= ${n}; j++)\n        s++;\n@P(s);`, out: s }); },
  () => { const n = r.ri(10, 30); let c = 0; for (let i = 2; i <= n; i++) { let p = true; for (let d = 2; d * d <= i; d++) if (i % d === 0) p = false; if (p) c++; }
    return prog(`${WHAT} (מה הקוד סופר?)`, { body: `int count = 0;\nfor (int i = 2; i <= ${n}; i++) {\n    int div = 0;\n    for (int d = 2; d * d <= i; d++)\n        if (i % d == 0)\n            div++;\n    if (div == 0)\n        count++;\n}\n@P(count);`, out: c }); },
]);

// ---------- מערכים ----------
const arrLit = a => `{${a.join(', ')}}`;
CS.arrays = (r, lvl) => {
  const arr = (n, lo = 1, hi = 20) => Array.from({ length: n }, () => r.ri(lo, hi));
  const basic = [
    () => { const a = arr(r.ri(5, 7)); return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nint sum = 0;\nfor (int i = 0; i < @LEN(a); i++)\n    sum += a[i];\n@P(sum);`, out: a.reduce((s, x) => s + x, 0) }); },
    () => { const a = arr(r.ri(5, 7)); let mi = 0; a.forEach((x, i) => { if (x > a[mi]) mi = i; });
      return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nint m = 0;\nfor (int i = 1; i < @LEN(a); i++)\n    if (a[i] > a[m])\n        m = i;\n@P(m + " " + a[m]);`, out: `${mi} ${a[mi]}` }); },
    () => { const a = arr(r.ri(6, 8)); return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nint count = 0;\n@EACH(int x, a)\n    if (x % 2 == 0)\n        count++;\n@P(count);`, out: a.filter(x => x % 2 === 0).length }); },
    () => { const a = arr(5); return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nfor (int i = @LEN(a) - 1; i >= 0; i -= 2)\n    @W(a[i] + " ");`, out: a.map((x, i) => i).reverse().filter(i => (a.length - 1 - i) % 2 === 0).map(i => a[i]).join(' ') }); },
    () => { const n = r.ri(4, 6), k = r.ri(2, 4); const a = Array.from({ length: n }, (_, i) => i * k);
      return prog(WHAT, { body: `int[] a = new int[${n}];\nfor (int i = 0; i < @LEN(a); i++)\n    a[i] = i * ${k};\n@P(a[${n - 1}] + a[1]);`, out: a[n - 1] + a[1] }); },
  ];
  const adv = [
    () => { const a = arr(5); const b = a.slice(); for (let i = 1; i < b.length; i++) b[i] += b[i - 1];
      return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nfor (int i = 1; i < @LEN(a); i++)\n    a[i] = a[i] + a[i - 1];\n@EACH(int x, a)\n    @W(x + " ");`, out: b.join(' ') }); },
    () => { const a = arr(r.ri(5, 6)); const b = a.slice(); for (let i = 0; i < Math.trunc(b.length / 2); i++) { const t = b[i]; b[i] = b[b.length - 1 - i]; b[b.length - 1 - i] = t; }
      return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nint n = @LEN(a);\nfor (int i = 0; i < n / 2; i++) {\n    int t = a[i];\n    a[i] = a[n - 1 - i];\n    a[n - 1 - i] = t;\n}\n@EACH(int x, a)\n    @W(x + " ");`, out: b.join(' ') }); },
    () => { const a = arr(5); const b = a.slice(); const f = b[0]; for (let i = 0; i < b.length - 1; i++) b[i] = b[i + 1]; b[b.length - 1] = f;
      return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nint first = a[0];\nfor (int i = 0; i < @LEN(a) - 1; i++)\n    a[i] = a[i + 1];\na[@LEN(a) - 1] = first;\n@EACH(int x, a)\n    @W(x + " ");`, out: b.join(' ') }); },
    () => { const a = arr(7, 1, 9); let best = 1, cur = 1; for (let i = 1; i < a.length; i++) { cur = a[i] > a[i - 1] ? cur + 1 : 1; if (cur > best) best = cur; }
      return prog(`${WHAT} (מה הקוד מחשב?)`, { body: `int[] a = ${arrLit(a)};\nint best = 1, cur = 1;\nfor (int i = 1; i < @LEN(a); i++) {\n    if (a[i] > a[i - 1])\n        cur++;\n    else\n        cur = 1;\n    if (cur > best)\n        best = cur;\n}\n@P(best);`, out: best }); },
    () => { const a = arr(6, 1, 5); const c = new Array(6).fill(0); a.forEach(x => c[x]++);
      return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nint[] c = new int[6];\n@EACH(int x, a)\n    c[x]++;\nfor (int i = 1; i < @LEN(c); i++)\n    @W(c[i] + " ");`, out: c.slice(1).join(' ') }); },
    () => { const a = arr(6, 1, 30); const t = r.ri(8, 22); let s = 0, n = 0; a.forEach(x => { if (x > t) { s += x; n++; } });
      return prog(WHAT, { body: `int[] a = ${arrLit(a)};\nint s = 0, n = 0;\nfor (int i = 0; i < @LEN(a); i++) {\n    if (a[i] > ${t}) {\n        s += a[i];\n        n++;\n    }\n}\n@P(n + " " + s);`, out: `${n} ${s}` }); },
  ];
  return rotate(10, r, lvl === 'בסיסי' ? basic : adv);
};

// ---------- מחרוזות ----------
const WORDS = ['computer', 'banana', 'program', 'tutorial', 'variable', 'sunshine', 'elephant', 'network', 'keyboard', 'abracadabra', 'mississippi', 'notebook'];
CS.strings = r => rotate(12, r, [
  () => { const s = r.pick(WORDS); return prog(WHAT, { body: `@STR s = "${s}";\n@P(@SLEN(s));\n@P(@CH(s, 0));\n@P(@CH(s, @SLEN(s) - 1));`, out: `${s.length}\n${s[0]}\n${s[s.length - 1]}` }); },
  () => { const s = r.pick(WORDS), a = r.ri(0, 3), b = a + r.ri(2, 4);
    return prog(WHAT, { body: `@STR s = "${s}";\n@P(@SUB(s, ${a}, ${b}));`, out: s.slice(a, b) }); },
  () => { const s = r.pick(WORDS), ch = r.pick([...new Set(s)]);
    return prog(WHAT, { body: `@STR s = "${s}";\nint count = 0;\nfor (int i = 0; i < @SLEN(s); i++)\n    if (@CH(s, i) == '${ch}')\n        count++;\n@P(count);`, out: [...s].filter(c => c === ch).length }); },
  () => { const s = r.pick(WORDS); return prog(WHAT, { body: `@STR s = "${s}";\n@STR r = "";\nfor (int i = 0; i < @SLEN(s); i++)\n    r = @CH(s, i) + r;\n@P(r);`, out: [...s].reverse().join('') }); },
  () => { const s = r.pick(WORDS); return prog(WHAT, { body: `@STR s = "${s}";\n@STR r = "";\nfor (int i = 0; i < @SLEN(s); i += 2)\n    r += @CH(s, i);\n@P(r);`, out: [...s].filter((c, i) => i % 2 === 0).join('') }); },
  () => { const s = r.pick(WORDS), ch = r.pick([...new Set(s)]);
    return prog(WHAT, { body: `@STR s = "${s}";\n@P(@IDX(s, '${ch}'));\n@P(@UP(@SUB1(s, ${Math.min(3, s.length - 2)})));`, out: `${s.indexOf(ch)}\n${s.slice(Math.min(3, s.length - 2)).toUpperCase()}` }); },
  () => { const s = r.pick(WORDS); let v = 0; for (const c of s) if ('aeiou'.includes(c)) v++;
    return prog(WHAT, { body: `@STR s = "${s}";\n@STR v = "aeiou";\nint count = 0;\nfor (int i = 0; i < @SLEN(s); i++)\n    if (@IDX(v, @CH(s, i)) >= 0)\n        count++;\n@P(count);`, out: v }); },
  () => { const w = r.pick(['level', 'radar', 'rotor', 'stats', 'kayak', 'apple', 'table', 'civic', 'house', 'refer']);
    let ok = true; for (let i = 0; i < w.length / 2; i++) if (w[i] !== w[w.length - 1 - i]) ok = false;
    return prog(WHAT, { body: `@STR s = "${w}";\nint ok = 1;\nfor (int i = 0; i < @SLEN(s) / 2; i++)\n    if (@CH(s, i) != @CH(s, @SLEN(s) - 1 - i))\n        ok = 0;\n@P(ok);`, out: ok ? 1 : 0 }); },
]);

// ---------- פעולות ----------
CS.methods = r => rotate(10, r, [
  () => { const a = r.ri(1, 5), b = r.ri(1, 5), c = r.ri(1, 5), k = r.ri(2, 3); const f = (x, y) => x * k + y;
    return prog(WHAT, { decl: `public static int @FN(f)(int x, int y) {\n    return x * ${k} + y;\n}`, body: `@P(@FN(f)(${a}, ${b}));\n@P(@FN(f)(@FN(f)(${a}, ${b}), ${c}));`, out: `${f(a, b)}\n${f(f(a, b), c)}` }); },
  () => { const n = r.ri(3, 9);
    return prog(WHAT, { decl: `public static void @FN(change)(int x) {\n    x = x * 10;\n    @P(x);\n}`, body: `int a = ${n};\n@FN(change)(a);\n@P(a);`, out: `${n * 10}\n${n}` }); },
  () => { const a = Array.from({ length: 4 }, () => r.ri(1, 9));
    return prog(WHAT, { decl: `public static void @FN(doubleAll)(int[] arr) {\n    for (int i = 0; i < @LEN(arr); i++)\n        arr[i] *= 2;\n}`, body: `int[] a = ${arrLit(a)};\n@FN(doubleAll)(a);\n@P(a[0] + a[3]);`, out: (a[0] + a[3]) * 2 }); },
  () => { const n = r.ri(100, 9999); let s = 0, x = n; while (x > 0) { s += x % 10; x = Math.trunc(x / 10); }
    return prog(WHAT, { decl: `public static int @FN(digitSum)(int n) {\n    int s = 0;\n    while (n > 0) {\n        s += n % 10;\n        n /= 10;\n    }\n    return s;\n}`, body: `int x = @FN(digitSum)(${n});\n@P(x);\n@P(@FN(digitSum)(x * 10 + 1));`, out: (() => { let y = s * 10 + 1, t = 0; while (y > 0) { t += y % 10; y = Math.trunc(y / 10); } return `${s}\n${t}`; })() }); },
  () => { const a = r.ri(1, 30), b = r.ri(1, 30), c = r.ri(1, 30); const mx = (x, y) => (x > y ? x : y);
    return prog(WHAT, { decl: `public static int @FN(bigger)(int x, int y) {\n    if (x > y)\n        return x;\n    return y;\n}`, body: `@P(@FN(bigger)(@FN(bigger)(${a}, ${b}), ${c}));`, out: mx(mx(a, b), c) }); },
  () => { const n = r.ri(2, 30), m2 = r.ri(2, 30); const isP = x => { if (x < 2) return false; for (let d = 2; d * d <= x; d++) if (x % d === 0) return false; return true; };
    return prog(WHAT, { decl: `public static @BOOL @FN(isPrime)(int n) {\n    if (n < 2)\n        return false;\n    for (int d = 2; d * d <= n; d++)\n        if (n % d == 0)\n            return false;\n    return true;\n}`, body: `int count = 0;\nfor (int i = ${n}; i <= ${n + m2}; i++)\n    if (@FN(isPrime)(i))\n        count++;\n@P(count);`, out: (() => { let c = 0; for (let i = n; i <= n + m2; i++) if (isP(i)) c++; return c; })() }); },
  () => { const w = r.pick(WORDS), ch = r.pick([...new Set(w)]);
    return prog(WHAT, { decl: `public static int @FN(countChar)(@STR s, char c) {\n    int n = 0;\n    for (int i = 0; i < @SLEN(s); i++)\n        if (@CH(s, i) == c)\n            n++;\n    return n;\n}`, body: `@P(@FN(countChar)("${w}", '${ch}'));`, out: [...w].filter(c => c === ch).length }); },
]);

// ---------- מערך דו-ממדי ----------
CS.grid = r => {
  const mat = (R, C) => Array.from({ length: R }, () => Array.from({ length: C }, () => r.ri(1, 9)));
  const lit = M => `{${M.map(row => `{${row.join(', ')}}`).join(', ')}}`;
  return rotate(10, r, [
    () => { const M = mat(3, 4), k = r.ri(0, 2); return prog(WHAT, { body: `@T2 m = ${lit(M)};\nint s = 0;\nfor (int j = 0; j < @COLS(m); j++)\n    s += @AT(m, ${k}, j);\n@P(s);`, out: M[k].reduce((a, b) => a + b, 0) }); },
    () => { const M = mat(3, 3); return prog(WHAT, { body: `@T2 m = ${lit(M)};\nint s = 0;\nfor (int i = 0; i < @ROWS(m); i++)\n    s += @AT(m, i, i);\n@P(s);`, out: M[0][0] + M[1][1] + M[2][2] }); },
    () => { const M = mat(3, 4), t = r.ri(3, 7); return prog(WHAT, { body: `@T2 m = ${lit(M)};\nint count = 0;\nfor (int i = 0; i < @ROWS(m); i++)\n    for (int j = 0; j < @COLS(m); j++)\n        if (@AT(m, i, j) > ${t})\n            count++;\n@P(count);`, out: M.flat().filter(x => x > t).length }); },
    () => { const M = mat(3, 4); const o = []; for (let j = 0; j < 4; j++) o.push(Math.max(M[0][j], M[1][j], M[2][j]));
      return prog(WHAT, { body: `@T2 m = ${lit(M)};\nfor (int j = 0; j < @COLS(m); j++) {\n    int max = @AT(m, 0, j);\n    for (int i = 1; i < @ROWS(m); i++)\n        if (@AT(m, i, j) > max)\n            max = @AT(m, i, j);\n    @W(max + " ");\n}`, out: o.join(' ') }); },
    () => { const M = mat(3, 3); return prog(WHAT, { body: `@T2 m = ${lit(M)};\nint s = 0;\nfor (int i = 0; i < @ROWS(m); i++)\n    s += @AT(m, i, @ROWS(m) - 1 - i);\n@P(s);`, out: M[0][2] + M[1][1] + M[2][0] }); },
    () => { const R = r.ri(2, 3), C = r.ri(3, 4); const o = []; for (let i = 0; i < R; i++) { const l = []; for (let j = 0; j < C; j++) l.push((i + 1) * (j + 1)); o.push(l.join(' ')); }
      const M = o.map(l => l.split(' ').map(Number));
      return prog(WHAT, { body: `@T2 m = ${lit(M)};\nfor (int i = 0; i < @ROWS(m); i++) {\n    int rowSum = 0;\n    for (int j = 0; j < @COLS(m); j++)\n        rowSum += @AT(m, i, j);\n    @P(rowSum);\n}`, out: M.map(row => row.reduce((a, b) => a + b, 0)).join('\n') }); },
  ]);
};

// ---------- רקורסיה ----------
CS.recursion = (r, lvl) => {
  const basic = [
    () => { const n = r.ri(3, 6), k = r.ri(2, 4); const f = x => (x === 0 ? 1 : k * f(x - 1));
      return prog(WHAT, { decl: `public static int @FN(f)(int n) {\n    if (n == 0)\n        return 1;\n    return ${k} * @FN(f)(n - 1);\n}`, body: `@P(@FN(f)(${n}));`, out: f(n) }); },
    () => { const n = r.ri(100, 99999); const f = x => (x === 0 ? 0 : x % 10 + f(Math.trunc(x / 10)));
      return prog(WHAT, { decl: `public static int @FN(g)(int n) {\n    if (n == 0)\n        return 0;\n    return n % 10 + @FN(g)(n / 10);\n}`, body: `@P(@FN(g)(${n}));`, out: f(n) }); },
    () => { const n = r.ri(3, 6); const o = []; const f = x => { if (x === 0) return; o.push(x); f(x - 1); };  f(n);
      return prog(WHAT, { decl: `public static void @FN(show)(int n) {\n    if (n == 0)\n        return;\n    @W(n + " ");\n    @FN(show)(n - 1);\n}`, body: `@FN(show)(${n});`, out: o.join(' ') }); },
    () => { const n = r.ri(3, 6); const o = []; const f = x => { if (x === 0) return; f(x - 1); o.push(x); }; f(n);
      return prog(WHAT, { decl: `public static void @FN(show)(int n) {\n    if (n == 0)\n        return;\n    @FN(show)(n - 1);\n    @W(n + " ");\n}`, body: `@FN(show)(${n});`, out: o.join(' ') }); },
    () => { const n = r.ri(3, 8), a = r.ri(2, 5), b = r.ri(1, 4); const f = x => (x === 1 ? a : f(x - 1) + b);
      return prog(WHAT, { decl: `public static int @FN(h)(int n) {\n    if (n == 1)\n        return ${a};\n    return @FN(h)(n - 1) + ${b};\n}`, body: `@P(@FN(h)(${n}));`, out: f(n) }); },
    () => { const x = r.ri(2, 4), n = r.ri(2, 5); const f = (b, e) => (e === 0 ? 1 : b * f(b, e - 1));
      return prog(WHAT, { decl: `public static int @FN(power)(int b, int e) {\n    if (e == 0)\n        return 1;\n    return b * @FN(power)(b, e - 1);\n}`, body: `@P(@FN(power)(${x}, ${n}));`, out: f(x, n) }); },
  ];
  const adv = [
    () => { const n = r.ri(6, 11); const f = x => (x <= 1 ? x : f(x - 1) + f(x - 2));
      return prog(WHAT, { decl: `public static int @FN(fib)(int n) {\n    if (n <= 1)\n        return n;\n    return @FN(fib)(n - 1) + @FN(fib)(n - 2);\n}`, body: `@P(@FN(fib)(${n}));`, out: f(n) }); },
    () => { const a = r.ri(20, 150), b = r.ri(10, 100); const g = (x, y) => (y === 0 ? x : g(y, x % y));
      return prog(WHAT, { decl: `public static int @FN(gcd)(int a, int b) {\n    if (b == 0)\n        return a;\n    return @FN(gcd)(b, a % b);\n}`, body: `@P(@FN(gcd)(${a}, ${b}));`, out: g(a, b) }); },
    () => { const s = r.pick(WORDS); const f = t => (t.length <= 1 ? t : f(t.slice(1)) + t[0]);
      return prog(WHAT, { decl: `public static @STR @FN(rev)(@STR s) {\n    if (@SLEN(s) <= 1)\n        return s;\n    return @FN(rev)(@SUB1(s, 1)) + @CH(s, 0);\n}`, body: `@P(@FN(rev)("${s}"));`, out: f(s) }); },
    () => { const n = r.ri(3, 6); let c = 0; const f = x => { c++; if (x <= 1) return; f(x - 1); f(x - 1); }; f(n);
      return prog(`${WHAT} (כמה פעמים הפעולה נקראת?)`, { decl: `static int calls = 0;\n\npublic static void @FN(t)(int n) {\n    calls++;\n    if (n <= 1)\n        return;\n    @FN(t)(n - 1);\n    @FN(t)(n - 1);\n}`, body: `@FN(t)(${n});\n@P(calls);`, out: c }); },
    () => { const a = Array.from({ length: r.ri(5, 7) }, () => r.ri(1, 20)); const f = (arr, i) => (i === arr.length ? 0 : (arr[i] % 2 === 0 ? arr[i] : 0) + f(arr, i + 1));
      return prog(WHAT, { decl: `public static int @FN(sumEven)(int[] a, int i) {\n    if (i == @LEN(a))\n        return 0;\n    if (a[i] % 2 == 0)\n        return a[i] + @FN(sumEven)(a, i + 1);\n    return @FN(sumEven)(a, i + 1);\n}`, body: `int[] a = ${arrLit(a)};\n@P(@FN(sumEven)(a, 0));`, out: f(a, 0) }); },
    () => { const R = r.ri(2, 4), C = r.ri(2, 4); const f = (x, y) => (x === 0 || y === 0 ? 1 : f(x - 1, y) + f(x, y - 1));
      return prog(WHAT, { decl: `public static int @FN(paths)(int r, int c) {\n    if (r == 0 || c == 0)\n        return 1;\n    return @FN(paths)(r - 1, c) + @FN(paths)(r, c - 1);\n}`, body: `@P(@FN(paths)(${R}, ${C}));`, out: f(R, C) }); },
    () => { const n = r.ri(10, 120); const f = x => (x < 2 ? String(x) : f(Math.trunc(x / 2)) + (x % 2));
      return prog(WHAT, { decl: `public static @STR @FN(bin)(int n) {\n    if (n < 2)\n        return "" + n;\n    return @FN(bin)(n / 2) + (n % 2);\n}`, body: `@P(@FN(bin)(${n}));`, out: f(n) }); },
  ];
  return rotate(10, r, lvl === 'בסיסי' ? basic : adv);
};

// ---------- מיון וחיפוש ----------
CS.sorting = r => {
  const arr = n => r.shuffle(Array.from({ length: 12 }, (_, i) => (i + 1) * r.ri(1, 3) + r.ri(0, 2))).slice(0, n);
  return rotate(10, r, [
    () => { const a = arr(6); const b = a.slice(); for (let j = 0; j < b.length - 1; j++) if (b[j] > b[j + 1]) [b[j], b[j + 1]] = [b[j + 1], b[j]];
      return prog(`${WHAT} (סבב אחד של מיון בועות)`, { body: `int[] a = ${arrLit(a)};\nfor (int j = 0; j < @LEN(a) - 1; j++) {\n    if (a[j] > a[j + 1]) {\n        int t = a[j];\n        a[j] = a[j + 1];\n        a[j + 1] = t;\n    }\n}\n@EACH(int x, a)\n    @W(x + " ");`, out: b.join(' ') }); },
    () => { const a = arr(6), k = r.ri(1, 2); const b = a.slice(); for (let i = 0; i < k; i++) { let m = i; for (let j = i + 1; j < b.length; j++) if (b[j] < b[m]) m = j; [b[i], b[m]] = [b[m], b[i]]; }
      return prog(`${WHAT} (${k === 1 ? 'סבב אחד' : 'שני סבבים'} של מיון בחירה)`, { body: `int[] a = ${arrLit(a)};\nfor (int i = 0; i < ${k}; i++) {\n    int m = i;\n    for (int j = i + 1; j < @LEN(a); j++)\n        if (a[j] < a[m])\n            m = j;\n    int t = a[i];\n    a[i] = a[m];\n    a[m] = t;\n}\n@EACH(int x, a)\n    @W(x + " ");`, out: b.join(' ') }); },
    () => { const a = Array.from({ length: 10 }, (_, i) => 3 + i * r.ri(2, 4)).map((x, i, s) => x + i); const sorted = a.slice().sort((x, y) => x - y);
      const x = r.next() < 0.7 ? r.pick(sorted) : sorted[0] + 1; let lo = 0, hi = sorted.length - 1, steps = 0, found = -1;
      while (lo <= hi) { steps++; const mid = Math.trunc((lo + hi) / 2); if (sorted[mid] === x) { found = mid; break; } if (sorted[mid] < x) lo = mid + 1; else hi = mid - 1; }
      return prog(`${WHAT} (חיפוש בינארי)`, { body: `int[] a = ${arrLit(sorted)};\nint x = ${x};\nint lo = 0, hi = @LEN(a) - 1, steps = 0, found = -1;\nwhile (lo <= hi && found == -1) {\n    steps++;\n    int mid = (lo + hi) / 2;\n    if (a[mid] == x)\n        found = mid;\n    else if (a[mid] < x)\n        lo = mid + 1;\n    else\n        hi = mid - 1;\n}\n@P(found + " " + steps);`, out: `${found} ${steps}` }); },
    () => { const a = arr(7); const x = r.next() < 0.75 ? r.pick(a) : 99; const i = a.indexOf(x);
      return prog(`${WHAT} (חיפוש סדרתי)`, { body: `int[] a = ${arrLit(a)};\nint pos = -1;\nfor (int i = 0; i < @LEN(a) && pos == -1; i++)\n    if (a[i] == ${x})\n        pos = i;\n@P(pos);`, out: i }); },
    () => { const a = arr(5); const b = a.slice(); let swaps = 0; for (let i = 0; i < b.length - 1; i++) for (let j = 0; j < b.length - 1 - i; j++) if (b[j] > b[j + 1]) { [b[j], b[j + 1]] = [b[j + 1], b[j]]; swaps++; }
      return prog(`${WHAT} (מיון בועות מלא)`, { body: `int[] a = ${arrLit(a)};\nint swaps = 0;\nfor (int i = 0; i < @LEN(a) - 1; i++)\n    for (int j = 0; j < @LEN(a) - 1 - i; j++)\n        if (a[j] > a[j + 1]) {\n            int t = a[j];\n            a[j] = a[j + 1];\n            a[j + 1] = t;\n            swaps++;\n        }\n@P(swaps);`, out: swaps }); },
    () => { const a = arr(6); const b = a.slice(); for (let i = 1; i < 3; i++) { const key = b[i]; let j = i - 1; while (j >= 0 && b[j] > key) { b[j + 1] = b[j]; j--; } b[j + 1] = key; }
      return prog(`${WHAT} (שני סבבים של מיון הכנסה)`, { body: `int[] a = ${arrLit(a)};\nfor (int i = 1; i < 3; i++) {\n    int key = a[i];\n    int j = i - 1;\n    while (j >= 0 && a[j] > key) {\n        a[j + 1] = a[j];\n        j--;\n    }\n    a[j + 1] = key;\n}\n@EACH(int x, a)\n    @W(x + " ");`, out: b.join(' ') }); },
  ]);
};

// ---------- מחלקות ועצמים ----------
CS.objects = r => rotate(8, r, [
  () => { const s = r.ri(0, 10), a = r.ri(2, 6), b = r.ri(2, 6);
    return prog(WHAT, { decl: `public class Counter {\n    private int count;\n    public Counter(int start) {\n        count = start;\n    }\n    public void @FN(add)(int k) {\n        count += k;\n    }\n    public int @FN(getCount)() {\n        return count;\n    }\n}`, body: `Counter c = new Counter(${s});\nc.@FN(add)(${a});\nc.@FN(add)(${b});\n@P(c.@FN(getCount)());`, out: s + a + b }); },
  () => { const s = r.ri(1, 9), k = r.ri(2, 9);
    return prog(`${WHAT} (שימו לב להפניות)`, { decl: `public class Box {\n    private int value;\n    public Box(int v) {\n        value = v;\n    }\n    public void @FN(setValue)(int v) {\n        value = v;\n    }\n    public int @FN(getValue)() {\n        return value;\n    }\n}`, body: `Box a = new Box(${s});\nBox b = a;\nb.@FN(setValue)(${k});\nBox c = new Box(${s});\n@P(a.@FN(getValue)() + " " + c.@FN(getValue)());`, out: `${k} ${s}` }); },
  () => { const bal = r.ri(10, 50) * 10, d = r.ri(1, 9) * 10, w = r.ri(1, 80) * 10;
    const after = bal + d, ok = w <= after, fin = ok ? after - w : after;
    return prog(WHAT, { decl: `public class Account {\n    private int balance;\n    public Account(int b) {\n        balance = b;\n    }\n    public void @FN(deposit)(int x) {\n        balance += x;\n    }\n    public int @FN(withdraw)(int x) {\n        if (x > balance)\n            return 0;\n        balance -= x;\n        return x;\n    }\n    public int @FN(getBalance)() {\n        return balance;\n    }\n}`, body: `Account a = new Account(${bal});\na.@FN(deposit)(${d});\n@P(a.@FN(withdraw)(${w}));\n@P(a.@FN(getBalance)());`, out: `${ok ? w : 0}\n${fin}` }); },
  () => { const x = r.ri(-5, 5), y = r.ri(-5, 5), dx = r.ri(1, 4), dy = r.ri(1, 4);
    return prog(WHAT, { decl: `public class Point {\n    private int x, y;\n    public Point(int x, int y) {\n        this.x = x;\n        this.y = y;\n    }\n    public void @FN(move)(int dx, int dy) {\n        x += dx;\n        y += dy;\n    }\n    public int @FN(dist)() {\n        return @ABS(x) + @ABS(y);\n    }\n}`, body: `Point p = new Point(${x}, ${y});\np.@FN(move)(${dx}, -${dy});\n@P(p.@FN(dist)());`, out: Math.abs(x + dx) + Math.abs(y - dy) }); },
  () => { const n = r.ri(2, 5);
    return prog(WHAT, { decl: `public class Item {\n    private static int created = 0;\n    private int id;\n    public Item() {\n        created++;\n        id = created;\n    }\n    public int @FN(getId)() {\n        return id;\n    }\n    public static int @FN(getCreated)() {\n        return created;\n    }\n}`, body: `Item first = new Item();\nItem last = first;\nfor (int i = 1; i < ${n}; i++)\n    last = new Item();\n@P(first.@FN(getId)() + " " + last.@FN(getId)() + " " + Item.@FN(getCreated)());`, out: `1 ${n} ${n}` }); },
  () => { const a = Array.from({ length: 4 }, () => r.ri(40, 100));
    const avg = Math.trunc(a.reduce((s, x) => s + x, 0) / a.length);
    return prog(WHAT, { decl: `public class Student {\n    private int[] grades;\n    public Student(int[] g) {\n        grades = g;\n    }\n    public int @FN(average)() {\n        int s = 0;\n        @EACH(int x, grades)\n            s += x;\n        return s / @LEN(grades);\n    }\n}`, body: `int[] g = ${arrLit(a)};\nStudent s = new Student(g);\n@P(s.@FN(average)());\ng[0] = 0;\n@P(s.@FN(average)());`, out: `${avg}\n${Math.trunc((a.reduce((s, x) => s + x, 0) - a[0]) / a.length)}` }); },
]);

// ---------- יעילות: כמה פעמים מתבצעת פעולה ----------
CS.counting = r => rotate(10, r, [
  () => { const n = r.pick([16, 32, 64, 100, 128, 200]); let c = 0; for (let i = 1; i < n; i *= 2) c++;
    return prog(`כמה פעמים מתבצעת הלולאה? ${WHAT}`, { body: `int n = ${n}, count = 0;\nfor (int i = 1; i < n; i *= 2)\n    count++;\n@P(count);`, out: c }); },
  () => { const n = r.ri(5, 12); let c = 0; for (let i = 0; i < n; i++) for (let j = i; j < n; j++) c++;
    return prog(WHAT, { body: `int n = ${n}, count = 0;\nfor (int i = 0; i < n; i++)\n    for (int j = i; j < n; j++)\n        count++;\n@P(count);`, out: c }); },
  () => { const n = r.ri(5, 12); let c = 0; for (let i = 0; i < n; i++) for (let j = 0; j < n; j += 2) c++;
    return prog(WHAT, { body: `int n = ${n}, count = 0;\nfor (int i = 0; i < n; i++)\n    for (int j = 0; j < n; j += 2)\n        count++;\n@P(count);`, out: c }); },
  () => { const n = r.pick([20, 40, 50, 81, 100, 150]); let c = 0; for (let i = n; i > 0; i = Math.trunc(i / 3)) c++;
    return prog(WHAT, { body: `int n = ${n}, count = 0;\nfor (int i = n; i > 0; i /= 3)\n    count++;\n@P(count);`, out: c }); },
  () => { const n = r.pick([8, 10, 16, 20, 32]); let c = 0; for (let i = 0; i < n; i++) for (let j = 1; j < n; j *= 2) c++;
    return prog(WHAT, { body: `int n = ${n}, count = 0;\nfor (int i = 0; i < n; i++)\n    for (int j = 1; j < n; j *= 2)\n        count++;\n@P(count);`, out: c }); },
  () => { const n = r.ri(10, 40); let c = 0; for (let i = 0; i < n; i++) c++; for (let j = 0; j < n; j++) c++;
    return prog(WHAT, { body: `int n = ${n}, count = 0;\nfor (int i = 0; i < n; i++)\n    count++;\nfor (int j = 0; j < n; j++)\n    count++;\n@P(count);`, out: c }); },
  () => { const n = r.ri(30, 100); let c = 0; for (let i = 1; i * i <= n; i++) c++;
    return prog(WHAT, { body: `int n = ${n}, count = 0;\nfor (int i = 1; i * i <= n; i++)\n    count++;\n@P(count);`, out: c }); },
]);

/** קוד בשתי השפות, זה לצד זה (לשאלות כתיבה ולפתרונות שלהן). */
const codePair = src => {
  const show = lang => esc(render(src, lang).trim());
  return `<div class="code2"><div class="code"><div class="lang">Java</div><pre>${show('java')}</pre></div><div class="code"><div class="lang">C#</div><pre>${show('cs')}</pre></div></div>`;
};

module.exports = { CS, render, codePair, rotate };

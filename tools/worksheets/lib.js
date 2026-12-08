// כלים משותפים ליצירת דפי עבודה: מספרים אקראיים קבועים, שברים, ועיצוב ביטויים מתמטיים ל-HTML.

function rng(seed) {
  let a = seed >>> 0;
  const next = () => {
    a = (a + 0x6D2B79F5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  const ri = (lo, hi) => lo + Math.floor(next() * (hi - lo + 1));
  const nz = (lo, hi) => { let v; do v = ri(lo, hi); while (v === 0); return v; };
  const pick = arr => arr[Math.floor(next() * arr.length)];
  const shuffle = arr => { const b = arr.slice(); for (let i = b.length - 1; i > 0; i--) { const j = Math.floor(next() * (i + 1)); [b[i], b[j]] = [b[j], b[i]]; } return b; };
  return { next, ri, nz, pick, shuffle };
}

const gcd = (a, b) => { a = Math.abs(a); b = Math.abs(b); while (b) [a, b] = [b, a % b]; return a || 1; };
const lcm = (a, b) => Math.abs(a * b) / gcd(a, b);

class F {
  constructor(n, d = 1) {
    if (d === 0) throw new Error('zero denominator');
    if (d < 0) { n = -n; d = -d; }
    const g = gcd(n, d);
    this.n = n / g; this.d = d / g;
  }
  static of(x) { return x instanceof F ? x : new F(x, 1); }
  add(o) { o = F.of(o); return new F(this.n * o.d + o.n * this.d, this.d * o.d); }
  sub(o) { o = F.of(o); return new F(this.n * o.d - o.n * this.d, this.d * o.d); }
  mul(o) { o = F.of(o); return new F(this.n * o.n, this.d * o.d); }
  div(o) { o = F.of(o); return new F(this.n * o.d, this.d * o.n); }
  neg() { return new F(-this.n, this.d); }
  isInt() { return this.d === 1; }
  val() { return this.n / this.d; }
  isZero() { return this.n === 0; }
  sign() { return Math.sign(this.n); }
  abs() { return new F(Math.abs(this.n), this.d); }
  html() {
    if (this.d === 1) return num(this.n);
    const s = this.n < 0 ? MINUS : '';
    return `${s}${frac(Math.abs(this.n), this.d)}`;
  }
}

const MINUS = '−';
const num = n => (n < 0 ? MINUS + Math.abs(n) : String(n));
const par = n => (n < 0 ? `(${num(n)})` : String(n));
const frac = (a, b) => `<span class="fr"><span>${a}</span><span>${b}</span></span>`;
const m = s => `<span class="m" dir="ltr">${typeof s === "number" ? num(s) : s}</span>`;
const sup = (b, e) => `${b}<sup>${e}</sup>`;
const dec = (x, p = 2) => {
  const r = Math.round(x * 10 ** p) / 10 ** p;
  return num(Number.isInteger(r) ? r : Number(r.toFixed(p)));
};
const fhtml = x => (x instanceof F ? x.html() : num(x));

// איבר בודד: מקדם + משתנה + חזקה. first = האם זה האיבר הראשון (משפיע על הסימן)
function term(c, v, p, first) {
  c = F.of(c);
  if (c.isZero()) return '';
  const neg = c.sign() < 0;
  const a = c.abs();
  let body;
  if (v === '' || p === 0) body = a.html();
  else {
    const vv = p === 1 ? v : sup(v, p);
    body = (a.n === 1 && a.d === 1) ? vv : a.html() + vv;
  }
  if (first) return (neg ? MINUS : '') + body;
  return (neg ? ` ${MINUS} ` : ' + ') + body;
}

// פולינום מרשימת [מקדם, חזקה] (או [מקדם, משתנה, חזקה])
function poly(terms, v = 'x') {
  let s = '';
  for (const t of terms) {
    const [c, vv, p] = t.length === 3 ? t : [t[0], v, t[1]];
    const part = term(c, vv, p, s === '');
    s += part;
  }
  return s === '' ? '0' : s;
}

// פולינום ממקדמים מהגבוה לנמוך
const polyc = (coefs, v = 'x') => poly(coefs.map((c, i) => [c, coefs.length - 1 - i]), v);

// x + a / x − a
const xpa = (a, v = 'x') => (a === 0 ? v : `${v} ${a < 0 ? MINUS : '+'} ${Math.abs(a)}`);
// ax + b
const lin = (a, b, v = 'x') => poly([[a, 1], [b, 0]], v);

module.exports = { rng, gcd, lcm, F, MINUS, num, par, frac, m, sup, dec, fhtml, term, poly, polyc, xpa, lin };

// סרטוטים קטנים (SVG) לשאלות גאומטריה. כל פונקציה מחזירה מחרוזת SVG שנכנסת לתיבת השאלה.
// הצורות מצוירות לפי הנתונים (זוויות ויחסי אורכים), עם תוויות של מה שנתון ו-"?" במה ששואלים.

const INK = '#1F2A44', SOFT = '#8A94A8', FILL = '#F3F5FA', ASK = '#C2410C';
const W = 150, H = 110, PAD = 18;

const f1 = x => (Math.round(x * 10) / 10).toString();
const rad = d => d * Math.PI / 180;

// מכווץ את הנקודות לתוך התיבה, שומר על יחס (y למעלה)
function fit(pts, w = W, h = H, pad = PAD) {
  const xs = pts.map(p => p[0]), ys = pts.map(p => p[1]);
  const x0 = Math.min(...xs), x1 = Math.max(...xs), y0 = Math.min(...ys), y1 = Math.max(...ys);
  const s = Math.min((w - 2 * pad) / (x1 - x0 || 1), (h - 2 * pad) / (y1 - y0 || 1));
  const ox = (w - (x1 - x0) * s) / 2, oy = (h - (y1 - y0) * s) / 2;
  return p => [ox + (p[0] - x0) * s, h - (oy + (p[1] - y0) * s)];
}

const svg = (body, w = W, h = H) =>
  `<svg class="fig" xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}" width="${w}" height="${h}" font-family="Heebo, Arial, sans-serif" font-size="11">${body}</svg>`;
const poly = (ps, extra = '') => `<polygon points="${ps.map(p => p.map(f1).join(',')).join(' ')}" fill="${FILL}" stroke="${INK}" stroke-width="1.4" stroke-linejoin="round" ${extra}/>`;
const line = (a, b, extra = '') => `<line x1="${f1(a[0])}" y1="${f1(a[1])}" x2="${f1(b[0])}" y2="${f1(b[1])}" stroke="${INK}" stroke-width="1.4" ${extra}/>`;
const dash = (a, b) => line(a, b, `stroke-dasharray="3 2.5" stroke="${SOFT}"`).replace(`stroke="${INK}" `, '');
const isAsk = t => String(t).includes('?');
const txt = (p, t, anchor = 'middle') =>
  `<text x="${f1(p[0])}" y="${f1(p[1] + 4)}" text-anchor="${anchor}" fill="${isAsk(t) ? ASK : INK}" direction="ltr">${t}</text>`;

// תווית באמצע קטע, מוזזת החוצה מהצורה (center = מרכז הצורה)
function sideLabel(a, b, t, center, off = 9) {
  const mx = (a[0] + b[0]) / 2, my = (a[1] + b[1]) / 2;
  let nx = -(b[1] - a[1]), ny = b[0] - a[0];
  const L = Math.hypot(nx, ny) || 1; nx /= L; ny /= L;
  if ((mx + nx - center[0]) ** 2 + (my + ny - center[1]) ** 2 < (mx - nx - center[0]) ** 2 + (my - ny - center[1]) ** 2) { nx = -nx; ny = -ny; }
  return txt([mx + nx * off, my + ny * off], t);
}

// קשת זווית בקודקוד v בין הכיוונים אל p ואל q, ותווית על חוצה הזווית
function angle(v, p, q, t, r = 13) {
  const a1 = Math.atan2(p[1] - v[1], p[0] - v[0]), a2 = Math.atan2(q[1] - v[1], q[0] - v[0]);
  let d = a2 - a1; while (d <= -Math.PI) d += 2 * Math.PI; while (d > Math.PI) d -= 2 * Math.PI;
  const s = [v[0] + r * Math.cos(a1), v[1] + r * Math.sin(a1)], e = [v[0] + r * Math.cos(a1 + d), v[1] + r * Math.sin(a1 + d)];
  const ad = Math.abs(d), mid = a1 + d / 2, lr = r + 9 + (ad < rad(50) ? 8 : 0) + (ad < rad(32) ? 9 : 0);
  const arc = `<path d="M${f1(s[0])},${f1(s[1])} A${r},${r} 0 0,${d > 0 ? 1 : 0} ${f1(e[0])},${f1(e[1])}" fill="none" stroke="${INK}" stroke-width="1"/>`;
  return arc + (t === '' ? '' : txt([v[0] + lr * Math.cos(mid), v[1] + lr * Math.sin(mid)], t));
}

// סימון זווית ישרה (ריבוע קטן) בקודקוד v
function rightMark(v, p, q, s = 7) {
  const u = (a) => { const L = Math.hypot(a[0] - v[0], a[1] - v[1]); return [(a[0] - v[0]) / L, (a[1] - v[1]) / L]; };
  const a = u(p), b = u(q);
  const p1 = [v[0] + a[0] * s, v[1] + a[1] * s], p2 = [p1[0] + b[0] * s, p1[1] + b[1] * s], p3 = [v[0] + b[0] * s, v[1] + b[1] * s];
  return `<polyline points="${[p1, p2, p3].map(p => p.map(f1).join(',')).join(' ')}" fill="none" stroke="${INK}" stroke-width="1"/>`;
}

const centroid = ps => [ps.reduce((s, p) => s + p[0], 0) / ps.length, ps.reduce((s, p) => s + p[1], 0) / ps.length];
const deg = t => (isAsk(t) ? t : `${t}°`);

// ---------------- זוויות ----------------

/** שתי זוויות צמודות על ישר */
function adjacent(a, labA, labB) {
  const o = [75, 80], L = 62;
  const ray = [o[0] + 55 * Math.cos(rad(a)), o[1] - 55 * Math.sin(rad(a))];
  // a היא הזווית בצד ימין (בין הקרן לחצי הישר הימני)
  const R = [o[0] + L, o[1]], Lp = [o[0] - L, o[1]];
  return svg(line(Lp, R) + line(o, ray) + angle(o, R, ray, deg(labA), 14) + angle(o, ray, Lp, deg(labB), 20));
}

/** שני ישרים נחתכים: זווית ידועה והקודקודית לה */
function vertical(a, labA, labB) {
  const o = [75, 55], L = 58, h = a / 2;
  const p1 = [o[0] + L * Math.cos(rad(h)), o[1] - L * Math.sin(rad(h))], p2 = [o[0] - L * Math.cos(rad(h)), o[1] + L * Math.sin(rad(h))];
  const q1 = [o[0] + L * Math.cos(rad(-h)), o[1] - L * Math.sin(rad(-h))], q2 = [o[0] - L * Math.cos(rad(-h)), o[1] + L * Math.sin(rad(-h))];
  return svg(line(p1, p2) + line(q1, q2) + angle(o, q1, p1, deg(labA), 14) + angle(o, q2, p2, deg(labB), 14));
}

/** משולש לפי שתי זוויות בסיס (B משמאל, C מימין); labels = [בקודקוד העליון, B, C] */
function triByAngles(B, C, labs, letters) {
  const A = 180 - B - C;
  const b = Math.sin(rad(B)) / Math.sin(rad(A)); // AC אם BC = 1
  const pB = [0, 0], pC = [1, 0], pA = [1 - b * Math.cos(rad(C)), b * Math.sin(rad(C))];
  const T = fit([pA, pB, pC]); const a = T(pA), bb = T(pB), c = T(pC);
  let s = poly([a, bb, c]);
  if (labs[0] != null) s += angle(a, bb, c, deg(labs[0]), 12);
  if (labs[1] != null) s += angle(bb, c, a, deg(labs[1]), 12);
  if (labs[2] != null) s += angle(c, a, bb, deg(labs[2]), 12);
  if (letters) { const ce = centroid([a, bb, c]); for (const [p, n] of [[a, 'A'], [bb, 'B'], [c, 'C']]) { const dx = p[0] - ce[0], dy = p[1] - ce[1], L = Math.hypot(dx, dy); s += txt([p[0] + dx / L * 9, p[1] + dy / L * 9], n); } }
  return svg(s);
}

// ---------------- שטחים ----------------

const clampRatio = (w, h, max = 3) => { const r = Math.max(1 / max, Math.min(max, w / h)); return [r, 1]; };

function rect(a, b, labA, labB, diag) {
  const [rw, rh] = clampRatio(a, b, 2.6);
  const T = fit([[0, 0], [rw, rh]]); const p = [T([0, 0]), T([rw, 0]), T([rw, rh]), T([0, rh])];
  const ce = centroid(p);
  let s = poly(p) + sideLabel(p[0], p[1], labA, ce) + sideLabel(p[1], p[2], labB, ce);
  if (diag) s += line(p[0], p[2]) + txt([ce[0] - 6, ce[1] - 6], diag);
  return svg(s);
}

function triHeight(base, h, labB, labH) {
  const [rw, rh] = clampRatio(base, h, 2.6);
  const apex = [rw * 0.35, rh];
  const T = fit([[0, 0], [rw, 0], apex]); const a = T([0, 0]), b = T([rw, 0]), c = T(apex), f = T([apex[0], 0]);
  const ce = centroid([a, b, c]);
  return svg(poly([a, b, c]) + dash(c, f) + rightMark(f, b, c, 5) + sideLabel(a, b, labB, ce) + txt([(c[0] + f[0]) / 2 + 9, (c[1] + f[1]) / 2], labH));
}

function parallelogram(a, h, labA, labH) {
  const [rw, rh] = clampRatio(a, h, 2.6); const sk = rh * 0.45;
  const P = [[0, 0], [rw, 0], [rw + sk, rh], [sk, rh]];
  const T = fit(P); const p = P.map(T); const f = T([sk, 0]);
  const ce = centroid(p);
  return svg(poly(p) + dash(p[3], f) + rightMark(f, p[1], p[3], 5) + sideLabel(p[0], p[1], labA, ce) + txt([(p[3][0] + f[0]) / 2 + 9, (p[3][1] + f[1]) / 2], labH));
}

function trapezoid(a, b, h, labA, labB, labH) {
  const big = Math.max(a, b), small = Math.min(a, b);
  const [rw, rh] = clampRatio(big, h, 2.6); const sw = rw * small / big; const off = (rw - sw) / 2;
  const P = [[0, 0], [rw, 0], [off + sw, rh], [off, rh]];
  const T = fit(P); const p = P.map(T); const f = T([off, 0]);
  const ce = centroid(p);
  const [lb, ls] = a >= b ? [labA, labB] : [labB, labA];
  return svg(poly(p) + dash(p[3], f) + rightMark(f, p[1], p[3], 5) + sideLabel(p[0], p[1], lb, ce) + sideLabel(p[2], p[3], ls, ce) + txt([(p[3][0] + f[0]) / 2 + 9, (p[3][1] + f[1]) / 2], labH));
}

function circle(labR) {
  const c = [75, 55], R = 40, e = [c[0] + R * Math.cos(rad(-25)), c[1] + R * Math.sin(rad(-25))];
  return svg(`<circle cx="${c[0]}" cy="${c[1]}" r="${R}" fill="${FILL}" stroke="${INK}" stroke-width="1.4"/><circle cx="${c[0]}" cy="${c[1]}" r="1.8" fill="${INK}"/>` + line(c, e) + txt([(c[0] + e[0]) / 2 - 2, (c[1] + e[1]) / 2 - 9], labR));
}

// ---------------- משולש ישר זווית ----------------
// ניצב אופקי (בסיס) באורך base, ניצב אנכי באורך leg; הזווית הישרה בצד ימין למטה.
// labs = { base, leg, hyp, ang } - ang היא הזווית בקודקוד השמאלי (בין הבסיס ליתר)
function rightTri(base, leg, labs) {
  const r = Math.max(0.35, Math.min(2.8, base / leg));
  const P = [[0, 0], [r, 0], [r, 1]];
  const T = fit(P); const [a, b, c] = P.map(T);
  const ce = centroid([a, b, c]);
  let s = poly([a, b, c]) + rightMark(b, a, c);
  if (labs.base != null) s += sideLabel(a, b, labs.base, ce);
  if (labs.leg != null) s += sideLabel(b, c, labs.leg, ce);
  if (labs.hyp != null) s += sideLabel(a, c, labs.hyp, ce);
  if (labs.ang != null) s += r < 0.75 ? angle(a, b, c, '', 16) + txt([a[0] - 16, a[1] - 8], deg(labs.ang)) : angle(a, b, c, deg(labs.ang), 16);
  return svg(s);
}

// ---------------- משולש ABC כללי ----------------
// נקודות לפי צלעות AB=c, AC=b והזווית A ביניהן. labs: { AB, AC, BC, A, B, C }
function triSAS(c, b, A, labs) {
  const pA = [0, 0], pB = [c, 0], pC = [b * Math.cos(rad(A)), b * Math.sin(rad(A))];
  const T = fit([pA, pB, pC]); const a = T(pA), bb = T(pB), cc = T(pC);
  const ce = centroid([a, bb, cc]);
  let s = poly([a, bb, cc]);
  if (labs.AB != null) s += sideLabel(a, bb, labs.AB, ce);
  if (labs.AC != null) s += sideLabel(a, cc, labs.AC, ce);
  if (labs.BC != null) s += sideLabel(bb, cc, labs.BC, ce);
  if (labs.A != null) s += angle(a, bb, cc, deg(labs.A), 12);
  if (labs.B != null) s += angle(bb, cc, a, deg(labs.B), 12);
  if (labs.C != null) s += angle(cc, a, bb, deg(labs.C), 12);
  if (labs.letters !== false) for (const [p, n] of [[a, 'A'], [bb, 'B'], [cc, 'C']]) { const dx = p[0] - ce[0], dy = p[1] - ce[1], L = Math.hypot(dx, dy); s += txt([p[0] + dx / L * 10, p[1] + dy / L * 10], n); }
  return svg(s);
}

/** משולש לפי שלוש צלעות: a = BC, b = AC, c = AB */
function triSSS(a, b, c, labs) {
  const A = Math.acos((b * b + c * c - a * a) / (2 * b * c)) * 180 / Math.PI;
  return triSAS(c, b, A, labs);
}

/** משולש לפי שתי זוויות A, B (ו-BC) */
function triAAS(A, B, labs) {
  const C = 180 - A - B; // AB = sin C, AC = sin B (יחסית)
  return triSAS(Math.sin(rad(C)), Math.sin(rad(B)), A, labs);
}

// ---------------- בעיות קיצון ----------------

function fenceRiver(word) {
  const p = [[25, 35], [125, 35], [125, 90], [25, 90]];
  let wave = 'M10,28'; for (let x = 10; x < 140; x += 10) wave += ` q5,-5 10,0`;
  const edge = word === 'נהר' ? `<path d="${wave}" fill="none" stroke="#3B82F6" stroke-width="1.6"/>` : `<rect x="10" y="24" width="130" height="6" fill="#C9CED8" stroke="${SOFT}"/>`;
  return svg(edge + txt([75, 15], word) +
    `<polyline points="${[p[0], p[3], p[2], p[1]].map(q => q.join(',')).join(' ')}" fill="${FILL}" stroke="${INK}" stroke-width="1.4"/>` +
    txt([16, 63], 'x') + txt([134, 63], 'x') + txt([75, 102], 'y'));
}

function boxCut(side) {
  const o = 28, L = 90, k = 16;
  let s = `<rect x="${o}" y="10" width="${L}" height="${L}" fill="${FILL}" stroke="${INK}" stroke-width="1.4"/>`;
  for (const [x, y] of [[o, 10], [o + L - k, 10], [o, 10 + L - k], [o + L - k, 10 + L - k]])
    s += `<rect x="${x}" y="${y}" width="${k}" height="${k}" fill="#fff" stroke="${SOFT}" stroke-dasharray="3 2.5"/>`;
  s += txt([o + k / 2, 10 + k / 2], 'x') + txt([o + L / 2, 10 + L + 6], side) ;
  return svg(s, 150, 112);
}

module.exports = { adjacent, vertical, triByAngles, rect, triHeight, parallelogram, trapezoid, circle, rightTri, triSAS, triSSS, triAAS, fenceRiver, boxCut };

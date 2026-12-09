// בדיקה של דפי מדעי המחשב: מריץ כל קטע קוד באמת ב-Java וב-C#, ומשווה את הפלט לתשובה שבדף.
// שאלות בסיסי ספירה נבדקות בחישוב נפרד. הרצה: node tools/worksheets/verify-cs.js
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const { sheets } = require('./build');
const { rng } = require('./lib');
const { render } = require('./cs');

// מחוץ לתיקיית הפרויקט: אחרת ה-csproj של האפליקציה אוסף גם את קבצי ה-C# של הבדיקה
const dir = path.join(require('os').tmpdir(), 'ofektutor-cs-verify');
fs.mkdirSync(dir, { recursive: true });
const ind = (s, n) => s.split('\n').map(l => (l ? ' '.repeat(n) + l : l)).join('\n');

const runs = []; let problems = 0, baseChecked = 0;
// הגדרת משתני הבדיקה בתחביר המקוצר
function declare(vals) {
  return Object.entries(vals).map(([k, x]) =>
    typeof x === 'number' ? `int ${k} = ${x};`
      : typeof x === 'string' ? `@STR ${k} = "${x}";`
        : x && x.ch ? `char ${k} = '${x.ch}';`
          : Array.isArray(x[0]) ? `@T2 ${k} = {${x.map(r => `{${r.join(', ')}}`).join(', ')}};`
            : `int[] ${k} = {${x.join(', ')}};`).join('\n');
}
for (const s of sheets.filter(s => s.field)) {
  s.gen(rng(s.seed)).flatMap(q => q.parts || [q]).forEach((q, i) => {
    if (q.run) runs.push({ where: `${s.id} #${i + 1}`, ...q.run });
    // כתיבת קוד: הפתרון רץ עם כל בדיקה (המשתנים מוגדרים לפני הקוד)
    else if (q.write) q.write.tests.forEach((t, k) => runs.push({ where: `${s.id} #${i + 1} test ${k + 1}`, decl: q.write.decl, body: [declare(t.vals), q.write.body, q.write.call].filter(Boolean).join('\n'), out: t.out }));
    else if (q.base) {
      const b = q.base; baseChecked++;
      const got = b.add ? (parseInt(b.add[0], 2) + parseInt(b.add[1], 2)).toString(2) : parseInt(b.v, b.from).toString(b.to).toUpperCase();
      if (got !== b.ans) { problems++; console.log(`${s.id} #${i + 1}: base answer ${b.ans}, expected ${got}`); }
    } else { problems++; console.log(`${s.id} #${i + 1}: no checker`); }
  });
}

const SEP = '@@END@@';
// --mutate: משנה כל תשובה עשירית, כדי לוודא שהבדיקה באמת תופסת טעויות
if (process.argv.includes('--mutate')) runs.forEach((r, k) => { if (k % 10 === 0) r.out = r.out + '1'; });
// Java: כל שאלה במחלקה פנימית משלה
const java = `public class Main {\n${runs.map((r, k) => `static class Q${k} {\n${ind(render(r.decl, 'java').replace(/^public class /gm, 'static class '), 4)}\n    static void run() {\n${ind(render(r.body, 'java'), 8)}\n    }\n}`).join('\n')}\npublic static void main(String[] args) {\n${runs.map((r, k) => `    Q${k}.run(); System.out.println("${SEP}");`).join('\n')}\n}\n}\n`;
fs.writeFileSync(path.join(dir, 'Main.java'), java);
const cs = `using System;\nclass Program {\n${runs.map((r, k) => `class Q${k} {\n${ind(render(r.decl, 'cs'), 4)}\n    public static void Run() {\n${ind(render(r.body, 'cs'), 8)}\n    }\n}`).join('\n')}\nstatic void Main() {\n    Console.OutputEncoding = System.Text.Encoding.UTF8;\n${runs.map((r, k) => `    Q${k}.Run(); Console.WriteLine("${SEP}");`).join('\n')}\n}\n}\n`;
const proj = path.join(dir, 'csrun');
fs.mkdirSync(proj, { recursive: true });
fs.writeFileSync(path.join(proj, 'csrun.csproj'), `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><Nullable>disable</Nullable><ImplicitUsings>disable</ImplicitUsings><NoWarn>CS0162;CS0219</NoWarn></PropertyGroup></Project>`);
fs.writeFileSync(path.join(proj, 'Program.cs'), cs);

const norm = s => s.replace(/\r/g, '').replace(/[ \t]+$/gm, '').replace(/\n+$/, '');
function compare(lang, output) {
  const parts = output.replace(/\r/g, '').split(SEP + '\n');
  runs.forEach((r, k) => {
    const got = norm(parts[k] ?? '');
    if (got !== r.out) { problems++; console.log(`${r.where} [${lang}]: sheet says\n${r.out}\nprogram printed\n${got}\n`); }
  });
}
const jdk = fs.readdirSync('C:/Program Files/Microsoft').find(d => d.startsWith('jdk-17'));
const javaExe = jdk ? `C:/Program Files/Microsoft/${jdk}/bin/java.exe` : 'java';
compare('Java', execFileSync(javaExe, ['Main.java'], { cwd: dir, encoding: 'utf8', maxBuffer: 1 << 26 }));
compare('C#', execFileSync('dotnet', ['run', '-c', 'Release'], { cwd: proj, encoding: 'utf8', maxBuffer: 1 << 26 }));
console.log(`code questions ${runs.length} (run in Java and C#), base questions ${baseChecked}, problems ${problems}`);
process.exit(problems ? 1 : 0);

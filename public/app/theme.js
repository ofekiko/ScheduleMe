// מראה: אוטומטי (לפי המכשיר) / בהיר (כחול 2) / כהה (כחול 2 כהה - גרפיט).
// נטען לפני הציור כדי שלא יהבהב מסך בהיר. הבחירה נשמרת בדפדפן (localStorage): auto / blue2 / blue3.
// בחירות ישנות (light / blue1 / dark) עוברות לבהיר / כהה החדשים.
// הערכה = מחלקה על <html>: blue2 לבהיר, dark + graphite לכהה (ב-app.css). menu.js משתמש ב-window.appearance.
(function () {
    var KEY = "appearance";
    var mq = window.matchMedia("(prefers-color-scheme: dark)");
    var COLORS = { blue2: "#FAFAF8", blue3: "#17191D" };
    // test = בהיר שטוח לבדיקה: על <html> יש blue2 + test, והשינויים רק ב-html.test (סוף app.css)
    function normalize(v) { return v === "blue2" || v === "light" || v === "blue1" ? "blue2" : v === "blue3" || v === "dark" ? "blue3" : v === "test" ? "test" : "auto"; }
    function pref() { try { return normalize(localStorage.getItem(KEY)); } catch (e) { return "auto"; } }
    /** הערכה שמוצגת בפועל: באוטומטי - לפי המכשיר, ברגע זה. */
    function effective() { var p = pref(); return p === "auto" ? (mq.matches ? "blue3" : "blue2") : p; }
    function apply() {
        var dark = effective() === "blue3";
        var root = document.documentElement;
        root.classList.toggle("dark", dark);
        root.classList.toggle("graphite", dark);
        root.classList.toggle("blue2", !dark);
        root.classList.toggle("test", effective() === "test");
        root.classList.remove("blue1", "blue3");
        root.style.colorScheme = dark ? "dark" : "light";
        var meta = document.querySelector('meta[name="theme-color"]');
        if (meta) meta.setAttribute("content", COLORS[dark ? "blue3" : "blue2"]);
    }
    // באוטומטי: כשהמכשיר מחליף מצב, האתר עובר איתו מיד
    if (mq.addEventListener) mq.addEventListener("change", apply); else if (mq.addListener) mq.addListener(apply);
    // גיבוי: חלק מהדפדפנים לא שולחים את האירוע תמיד - בודקים שוב כשחוזרים לדף (אחרי שינוי מצב בהגדרות הטלפון)
    document.addEventListener("visibilitychange", function () { if (!document.hidden) apply(); });
    window.addEventListener("focus", apply);
    window.addEventListener("pageshow", apply);
    window.appearance = {
        get: pref,
        effective: effective,
        set: function (v) { try { localStorage.setItem(KEY, normalize(v)); } catch (e) { } apply(); }
    };
    apply();
})();

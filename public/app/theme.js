// מראה: בהיר / כהה / כחול 1 / כחול 2 / כחול כהה (נשמר כ-blue3). כל עוד לא נבחר כלום - בהיר או כהה לפי המכשיר.
// נטען לפני הציור כדי שלא יהבהב מסך בהיר. הבחירה נשמרת בדפדפן (localStorage).
// הערכה = מחלקה על <html>: dark / blue1 / blue2 (ב-app.css). כחול כהה = dark + graphite (הגרסה הכהה של כחול 2). menu.js משתמש ב-window.appearance.
(function () {
    var KEY = "appearance";
    var mq = window.matchMedia("(prefers-color-scheme: dark)");
    var COLORS = { light: "#E3EDFF", dark: "#16234A", blue1: "#DCE7FB", blue2: "#FAFAF8", blue3: "#17191D" };
    function pref() { try { return localStorage.getItem(KEY) || "auto"; } catch (e) { return "auto"; } }
    function effective() { var p = pref(); return p === "auto" || !COLORS[p] ? (mq.matches ? "dark" : "light") : p; }
    function apply() {
        var e = effective();
        var root = document.documentElement;
        var dark = e === "dark" || e === "blue3";
        root.classList.toggle("dark", dark);
        root.classList.toggle("blue1", e === "blue1");
        root.classList.toggle("blue2", e === "blue2");
        root.classList.toggle("blue3", false);
        root.classList.toggle("graphite", e === "blue3");
        root.style.colorScheme = dark ? "dark" : "light";
        var meta = document.querySelector('meta[name="theme-color"]');
        if (meta) meta.setAttribute("content", COLORS[e]);
    }
    if (mq.addEventListener) mq.addEventListener("change", apply); else if (mq.addListener) mq.addListener(apply);
    window.appearance = {
        get: pref,
        effective: effective,
        set: function (v) { try { localStorage.setItem(KEY, v); } catch (e) { } apply(); }
    };
    apply();
})();

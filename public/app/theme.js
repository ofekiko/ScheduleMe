// מראה: בהיר / כהה / כחול 1 / כחול 2 / כחול 3. כל עוד לא נבחר כלום - בהיר או כהה לפי המכשיר.
// נטען לפני הציור כדי שלא יהבהב מסך בהיר. הבחירה נשמרת בדפדפן (localStorage).
// הערכה = מחלקה על <html>: dark / blue1 / blue2 (ב-app.css). כחול 3 = blue2 + blue3 (כחול 2 עם עומק). menu.js משתמש ב-window.appearance.
(function () {
    var KEY = "appearance";
    var mq = window.matchMedia("(prefers-color-scheme: dark)");
    var COLORS = { light: "#E3EDFF", dark: "#16234A", blue1: "#DCE7FB", blue2: "#FAFAF8", blue3: "#E2E5EE" };
    function pref() { try { return localStorage.getItem(KEY) || "auto"; } catch (e) { return "auto"; } }
    function effective() { var p = pref(); return p === "auto" || !COLORS[p] ? (mq.matches ? "dark" : "light") : p; }
    function apply() {
        var e = effective();
        var root = document.documentElement;
        root.classList.toggle("dark", e === "dark");
        root.classList.toggle("blue1", e === "blue1");
        root.classList.toggle("blue2", e === "blue2" || e === "blue3");
        root.classList.toggle("blue3", e === "blue3");
        root.style.colorScheme = e === "dark" ? "dark" : "light";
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

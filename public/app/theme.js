// מראה: אוטומטי (לפי המכשיר) / בהיר / כהה. נטען לפני הציור כדי שלא יהבהב מסך בהיר.
// הבחירה נשמרת בדפדפן (localStorage). מצב כהה = המחלקה dark על <html> (ב-app.css).
(function () {
    var KEY = "appearance";
    var mq = window.matchMedia("(prefers-color-scheme: dark)");
    function pref() { try { return localStorage.getItem(KEY) || "auto"; } catch (e) { return "auto"; } }
    function apply() {
        var p = pref();
        var dark = p === "dark" || (p !== "light" && mq.matches);
        var root = document.documentElement;
        root.classList.toggle("dark", dark);
        root.style.colorScheme = dark ? "dark" : "light";
        var meta = document.querySelector('meta[name="theme-color"]');
        if (meta) meta.setAttribute("content", dark ? "#0B1222" : "#EEF0FF");
    }
    if (mq.addEventListener) mq.addEventListener("change", apply); else if (mq.addListener) mq.addListener(apply);
    window.appearance = {
        get: pref,
        set: function (v) { try { localStorage.setItem(KEY, v); } catch (e) { } apply(); }
    };
    apply();
})();

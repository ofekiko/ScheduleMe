// ==========================================
// "איך זה עובד": שלושה מסכים קצרים בחלון מלמטה - קביעת שיעור, ביטול והעברה, רשימת המתנה והתראות.
// מופיע פעם אחת בכניסה הראשונה (לכל חשבון, בכל דפדפן), ואפשר לפתוח שוב מהתפריט.
// אותו טקסט כמו באפליקציה (Controls/StudentGuide.cs).
// ==========================================
import { h, icon, formSheet } from "./ui.js";
import { state } from "./state.js";
import { enablePush, pushState } from "./push.js";

const seenKey = () => "guide_seen_" + (state.user && state.user.uid);

/** בכניסה הראשונה של החשבון בדפדפן הזה - מציג את המדריך. */
export function showGuideIfFirstTime() {
    if (!state.user || localStorage.getItem(seenKey())) return;
    try { localStorage.setItem(seenKey(), "1"); } catch { }
    showGuide();
}

export async function showGuide() {
    const hours = state.rules.cancelMinHours;
    const steps = [
        ["event_available", "קביעת שיעור",
            "ב\"קביעת שיעור\" בוחרים יום ושעה פנויה, ואז אורך, מקצוע ומקום. המחיר מופיע ליד כל אורך. שיעור לאותו יום נשלח לאישור של אופק."],
        ["swap_horiz", "ביטול והעברה",
            `לוחצים על השיעור כדי להעביר או לבטל אותו - בלי עלות עד ${hours} שעות לפני. ביטול מאוחר יותר עולה 50 ₪, ופחות משעתיים לפני 100 ₪.`],
        ["notifications_active", "רשימת המתנה והתראות",
            "השעה שרציתם תפוסה? הצטרפו לרשימת ההמתנה. כשהיא מתפנה, מי שנרשם ראשון מקבל הודעה והשעה שמורה לו לשעה. כדאי להפעיל התראות כדי לא לפספס."]
    ];
    let i = 0;
    while (i < steps.length) {
        const [ic, title, text] = steps[i];
        const last = i === steps.length - 1;
        const pushOn = pushState() === "on";
        const next = last ? (pushOn ? "סיום" : "הפעלת התראות") : "הבא";
        const content = h("div", { class: "guide" },
            h("div", { class: "guide-art" }, icon(ic)),
            h("p", { class: "guide-text" }, text),
            h("div", { class: "guide-dots" }, steps.map((_, d) => h("i", { class: d === i ? "on" : "" }))));
        const ok = await formSheet(title, content, next, i === 0 ? "דילוג" : "חזרה");
        if (!ok) { if (i === 0) return; i--; continue; }
        if (last) { if (!pushOn) await enablePush(); return; }
        i++;
    }
}

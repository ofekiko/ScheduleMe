// ==========================================
// "פרטי השיעור" - אותה תצוגה בכל מקום (מסך הבית, היומן, השיעורים שלי):
// שורות נקיות - אייקון · כותרת באפור · ערך. בלי אימוג'ים ובלי הדגשה.
// ==========================================
import { h, icon, HEB_DAYS, dayOfWeek, dm, lengthText, toMinutes, fromMinutes } from "./ui.js";

/** כותרת החלון: המקצוע (ובחשבון משפחתי גם שם הילד). */
export const detailTitle = l => `${l.Subject || "שיעור"}${l.KidId && l.StudentName ? ` · ${l.StudentName}` : ""}`;

export const timeRange = l => `${l.StartTimeString}–${fromMinutes(toMinutes(l.StartTimeString) + l.DurationMinutes)}`;

/** withNote: false כשההערה מוצגת בנפרד (בשיעור שהתקיים). */
export function detailRows(l, { withNote = true } = {}) {
    const files = (l.Files || []).length;
    const row = (ic, label, value) => h("div", { class: "detail-row" }, icon(ic), h("span", { class: "detail-label" }, label), h("span", { class: "detail-value" }, value));
    return h("div", { class: "detail-list" },
        l.KidId && l.StudentName ? row("person", "תלמיד/ה", l.StudentName) : null,
        row("event", "תאריך", `יום ${HEB_DAYS[dayOfWeek(l.DateString)]}, ${dm(l.DateString)}`),
        // "19:30–21:00 (שעה וחצי)" - המשך בסוגריים בצבע בהיר יותר, כפרט משני
        row("schedule", "שעה", h("span", {}, h("bdi", { dir: "ltr" }, timeRange(l)), " ", h("span", { class: "detail-sub" }, `(${lengthText(l.DurationMinutes)})`))),
        row(l.IsOnline ? "videocam" : "home", "מיקום", l.IsOnline ? "אונליין · Google Meet" : "פרונטלי"),
        l.IsRecurring ? row("repeat", "תדירות", "שיעור קבוע, כל שבוע")
            : l.RecurringRequested ? row("hourglass_top", "תדירות", "כל שבוע באותה שעה (בקשה לאופק)") : null,
        withNote && l.StudentNotes ? row("notes", "הערה", l.StudentNotes) : null,
        withNote && files ? row("attach_file", "קבצים", files === 1 ? "קובץ אחד מצורף" : `${files} קבצים מצורפים`) : null);
}

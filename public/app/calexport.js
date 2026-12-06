// ==========================================
// "הוספה ליומן שלי": באייפון/מק - קובץ אירוע (.ics) שנפתח ביומן של אפל; בשאר - Google Calendar.
// רק השיעור הזה (גם בשיעור קבוע) - אירוע חוזר לא היה מתעדכן כשמבטלים שבוע.
// ==========================================
import { toMinutes, fromMinutes } from "./ui.js";

const isApple = () => /iphone|ipad|ipod|macintosh/i.test(navigator.userAgent);

export const eventTitle = l => `שיעור ${l.Subject ? l.Subject + " " : ""}עם אופק${l.KidId && l.StudentName ? ` (${l.StudentName})` : ""}`;

export function addToCalendar(l) {
    const startMin = toMinutes(l.StartTimeString);
    const endMin = startMin + l.DurationMinutes;
    const stamp = (date, m) => `${date.replace(/-/g, "")}T${fromMinutes(m).replace(":", "")}00`;
    const start = stamp(l.DateString, startMin), end = stamp(l.DateString, endMin);
    const title = eventTitle(l);
    const location = l.IsOnline ? (l.OnlineLink || "אונליין") : "";
    const details = l.IsOnline ? "שיעור אונליין · נקבע ב-ScheduleMe" : "נקבע ב-ScheduleMe";

    if (isApple()) {
        const esc = s => String(s).replace(/[\\;,]/g, m => "\\" + m).replace(/\n/g, "\\n");
        const ics = [
            "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//ScheduleMe//HE", "CALSCALE:GREGORIAN",
            "BEGIN:VEVENT",
            `UID:${l.DateString}-${l.StartTimeString.replace(":", "")}-${l.Id || l.RecurringId || "lesson"}@schedule-me-tutor`,
            `DTSTAMP:${new Date().toISOString().replace(/[-:]/g, "").slice(0, 15)}Z`,
            `DTSTART;TZID=Asia/Jerusalem:${start}`, `DTEND;TZID=Asia/Jerusalem:${end}`,
            `SUMMARY:${esc(title)}`, `DESCRIPTION:${esc(details)}`, location ? `LOCATION:${esc(location)}` : null,
            "BEGIN:VALARM", "TRIGGER:-PT60M", "ACTION:DISPLAY", `DESCRIPTION:${esc(title)}`, "END:VALARM",
            "END:VEVENT", "END:VCALENDAR"
        ].filter(Boolean).join("\r\n");
        const url = URL.createObjectURL(new Blob([ics], { type: "text/calendar;charset=utf-8" }));
        const a = document.createElement("a");
        a.href = url; a.download = "lesson.ics";
        document.body.append(a); a.click(); a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 10000);
        return;
    }
    const q = new URLSearchParams({ action: "TEMPLATE", text: title, dates: `${start}/${end}`, ctz: "Asia/Jerusalem", details });
    if (location) q.set("location", location);
    window.open(`https://calendar.google.com/calendar/render?${q}`, "_blank");
}

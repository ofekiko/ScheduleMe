namespace OfekTutor;

/// <summary>
/// השעה בישראל, בלי קשר לאזור הזמן שמוגדר במכשיר.
/// השרת (bookLesson) משתמש באותו אזור זמן, כך שהמשבצות שמוצגות כ"פנויות" תואמות למה שהשרת יאשר.
/// </summary>
public static class IsraelTime
{
    private static readonly TimeZoneInfo? Zone = FindZone();

    private static TimeZoneInfo? FindZone()
    {
        foreach (var id in new[] { "Asia/Jerusalem", "Israel Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (Exception) { }
        }
        return null;
    }

    public static DateTime Now => Zone == null ? DateTime.Now : TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

    public static DateTime Today => Now.Date;

    /// <summary>זמן בשרת (מילישניות UTC) בשעון ישראל.</summary>
    public static DateTime FromUnixMs(long ms)
    {
        var utc = DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
        return Zone == null ? utc.ToLocalTime() : TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
    }

    /// <summary>
    /// השבוע (ראשון עד שבת) במספרים: "6.12 – 12.12". מוצג מימין לשמאל - יום ראשון בצד ימין, כמו סרגל הימים והחיצים
    /// (סימן RLM סביב המקף שומר על הכיוון).
    /// </summary>
    public static string WeekRangeText(DateTime weekStart)
    {
        DateTime end = weekStart.AddDays(6);
        const string rlm = "‏";
        return $"{rlm}{weekStart.Day}.{weekStart.Month}{rlm} – {rlm}{end.Day}.{end.Month}{rlm}";
    }
}

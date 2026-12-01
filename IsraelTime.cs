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
}

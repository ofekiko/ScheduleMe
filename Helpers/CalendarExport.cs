namespace OfekTutor;

/// <summary>
/// "הוספה ליומן שלי": מכניס שיעור ליומן האישי של התלמיד.
/// באנדרואיד - נפתח מסך "אירוע חדש" ביומן של הטלפון (Google / Samsung וכו'), כבר ממולא.
/// אם אין אפליקציית יומן (או ב-Windows) - נפתח Google Calendar בדפדפן.
/// רק השיעור הזה (גם בשיעור קבוע) - אירוע חוזר לא היה מתעדכן כשמבטלים שבוע.
/// </summary>
public static class CalendarExport
{
    private static TimeZoneInfo? Zone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem"); }
        catch { try { return TimeZoneInfo.FindSystemTimeZoneById("Israel Standard Time"); } catch { return null; } }
    }

    public static string EventTitle(ScheduleEntry l) =>
        $"שיעור {(string.IsNullOrEmpty(l.Subject) ? "" : l.Subject + " ")}עם אופק" + (l.KidId != null && !string.IsNullOrEmpty(l.StudentName) ? $" ({l.StudentName})" : "");

    public static async Task Add(ScheduleEntry l)
    {
        DateTime start = DateTime.Parse(l.DateString).Add(TimeSpan.Parse(l.StartTimeString));
        DateTime end = start.AddMinutes(l.DurationMinutes);
        string title = EventTitle(l);
        string location = l.IsOnline ? (l.OnlineLink ?? "אונליין") : "";
        string details = l.IsOnline ? "שיעור אונליין · נקבע ב-ScheduleMe" : "נקבע ב-ScheduleMe";

#if ANDROID
        try
        {
            var zone = Zone();
            long Ms(DateTime t) => new DateTimeOffset(t, zone?.GetUtcOffset(t) ?? TimeSpan.FromHours(2)).ToUnixTimeMilliseconds();
            var intent = new Android.Content.Intent(Android.Content.Intent.ActionInsert)
                .SetData(Android.Provider.CalendarContract.Events.ContentUri!)!
                .PutExtra(Android.Provider.CalendarContract.ExtraEventBeginTime, Ms(start))!
                .PutExtra(Android.Provider.CalendarContract.ExtraEventEndTime, Ms(end))!
                .PutExtra(Android.Provider.CalendarContract.Events.InterfaceConsts.Title, title)!
                .PutExtra(Android.Provider.CalendarContract.Events.InterfaceConsts.Description, details)!
                .PutExtra(Android.Provider.CalendarContract.Events.InterfaceConsts.EventLocation, location)!
                .PutExtra(Android.Provider.CalendarContract.Events.InterfaceConsts.EventTimezone, "Asia/Jerusalem")!;
            intent.AddFlags(Android.Content.ActivityFlags.NewTask);
            var activity = Platform.CurrentActivity;
            if (activity != null && intent.ResolveActivity(activity.PackageManager!) != null)
            {
                activity.StartActivity(intent);
                return;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("CalendarExport.Android", ex);
        }
#endif
        string Fmt(DateTime t) => t.ToString("yyyyMMdd'T'HHmmss");
        string url = "https://calendar.google.com/calendar/render?action=TEMPLATE" +
                     $"&text={Uri.EscapeDataString(title)}&dates={Fmt(start)}/{Fmt(end)}&ctz=Asia/Jerusalem" +
                     $"&details={Uri.EscapeDataString(details)}" + (location.Length > 0 ? $"&location={Uri.EscapeDataString(location)}" : "");
        await Launcher.OpenAsync(new Uri(url));
    }
}

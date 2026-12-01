using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OfekTutor;

/// <summary>
/// שגיאה שפונקציית הענן החזירה. Message היא הודעה בעברית שאפשר להציג למשתמש.
/// </summary>
public class CloudFunctionException : Exception
{
    public string Status { get; }
    public CloudFunctionException(string status, string message) : base(message) { Status = status; }
}

/// <summary>
/// שורה ביומן כפי ש-getSchedule מחזירה אותה.
/// שיעורים של תלמידים אחרים מגיעים רק עם שעה ומשך (IsMine=false), בלי שם או פרטים.
/// </summary>
public class ScheduleEntry
{
    public string DateString { get; set; } = "";
    public string StartTimeString { get; set; } = "";
    public int DurationMinutes { get; set; }
    public bool IsMine { get; set; }
    public bool IsRecurring { get; set; }
    public string? Subject { get; set; }
    public string? StudentNotes { get; set; }

    /// <summary>המפתח של שיעור רגיל ב-/Lessons (רק לשיעורים שלי).</summary>
    public string? Id { get; set; }

    /// <summary>המפתח של שיעור קבוע ב-/RecurringLessons (רק לשיעורים הקבועים שלי).</summary>
    public string? RecurringId { get; set; }

    // ---- שדות שמגיעים רק למורה ----

    /// <summary>"lesson" / "recurring" / "block" / "recurringBlock" (רק למורה).</summary>
    public string? Kind { get; set; }
    public string? StudentEmail { get; set; }

    /// <summary>שם התלמיד. לתלמיד עצמו מגיע רק בחשבון משפחתי (שם הילד).</summary>
    public string? StudentName { get; set; }

    /// <summary>בחשבון משפחתי: איזה ילד (גם לתלמיד, על השיעורים שלו).</summary>
    public string? KidId { get; set; }

    /// <summary>שם ההורה בחשבון משפחתי (רק למורה).</summary>
    public string? ParentName { get; set; }
    public string? StudentPhone { get; set; }
    public string? StudentAddress { get; set; }
    public string? Grade { get; set; }
    public string? Units { get; set; }

    /// <summary>שעת הסיום של חסימה (רק למורה).</summary>
    public string? EndTime { get; set; }

    public bool IsBlock => Kind == "block" || Kind == "recurringBlock";

    /// <summary>כמה זמן השיעור תופס ביומן, כולל ההפסקה שאחריו.</summary>
    public int TotalBlockedMinutes => DurationMinutes + 15;
}

public class ScheduleResult
{
    /// <summary>התאריך היום בישראל, לפי השרת.</summary>
    public string Today { get; set; } = "";
    public int NowMinutes { get; set; }

    /// <summary>עד כמה שעות לפני השיעור תלמיד יכול לבטל (נקבע בשרת, ב-RULES).</summary>
    public int CancelMinHours { get; set; } = 4;

    public Dictionary<string, List<ScheduleEntry>> Days { get; set; } = new();
    public List<ScheduleEntry>? History { get; set; }
}

/// <summary>
/// קריאה לפונקציות ענן מסוג Callable (https.onCall) דרך HTTP,
/// עם טוקן ההתחברות של המשתמש.
/// </summary>
public static class CloudFunctions
{
    private const string BaseUrl = "https://europe-west1-ofeks-app.cloudfunctions.net/";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static Task<ScheduleResult> GetSchedule(DateTime from, DateTime to, bool includeHistory = false) =>
        Call<ScheduleResult>("getSchedule", new
        {
            from = from.ToString("yyyy-MM-dd"),
            to = to.ToString("yyyy-MM-dd"),
            includeHistory
        });

    /// <summary>
    /// קובע שיעור. עם dryRun=true רק בודק שאפשר (בלי לשמור).
    /// זורק CloudFunctionException עם הסבר אם החוקים לא מאפשרים.
    /// </summary>
    public static Task BookLesson(DateTime date, string start, int duration, string? subject, string? notes, string? kidId, bool dryRun = false) =>
        Call<JsonNode>("bookLesson", new
        {
            date = date.ToString("yyyy-MM-dd"),
            start,
            duration,
            subject,
            notes = notes ?? "",
            kidId,
            dryRun
        });

    /// <summary>
    /// ביטול שיעור ע"י תלמיד: שיעור רגיל נמחק, שיעור קבוע מבוטל רק לתאריך הזה.
    /// השרת דוחה ביטול פחות מ-CancelMinHours שעות לפני השיעור.
    /// </summary>
    public static Task CancelLesson(ScheduleEntry lesson) =>
        lesson.Kind != null
            // שורה של המורה: Kind ו-Id מגיעים ישירות
            ? CancelLesson(lesson.DateString, lesson.Kind, lesson.Id!)
            : CancelLesson(lesson.DateString, lesson.IsRecurring ? "recurring" : "lesson", (lesson.IsRecurring ? lesson.RecurringId : lesson.Id)!);

    /// <summary>kind = "lesson" (נמחק) / "recurring" (מבוטל רק לתאריך הזה). כשהמורה מבטל, התלמיד מקבל פוש + מייל.</summary>
    public static Task CancelLesson(string date, string kind, string id) =>
        Call<JsonNode>("cancelLesson", new { date, kind, id });

    /// <summary>
    /// המורה מפסיק שיעור קבוע ("recurring") או חסימה קבועה ("recurringBlock") מ-fromDate והלאה.
    /// על שיעור קבוע התלמיד מקבל פוש + מייל.
    /// </summary>
    public static Task AdminStopRecurring(string kind, string id, DateTime fromDate) =>
        Call<JsonNode>("adminStopRecurring", new { kind, id, fromDate = fromDate.ToString("yyyy-MM-dd") });

    /// <summary>
    /// יצירה ע"י המורה: type = "lesson" / "recurringLesson" / "block" / "recurringBlock".
    /// לשיעורים: duration, subject, studentUid. לחסימות: endTime ("HH:mm").
    /// </summary>
    public static Task AdminCreate(string type, DateTime date, string start,
                                   int? duration = null, string? subject = null, string? studentUid = null, string? kidId = null,
                                   string? endTime = null) =>
        Call<JsonNode>("adminCreate", new
        {
            type,
            date = date.ToString("yyyy-MM-dd"),
            start,
            duration,
            subject,
            studentUid,
            kidId,
            endTime
        });

    private static async Task<T> Call<T>(string name, object data)
    {
        var user = FirebaseService.Auth.User ?? throw new CloudFunctionException("unauthenticated", "צריך להתחבר מחדש.");
        string token = await user.GetIdTokenAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + name);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent(JsonSerializer.Serialize(new { data }), Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await Http.SendAsync(request);
        }
        catch (Exception ex)
        {
            AppLog.Error($"CloudFunctions.{name}", ex);
            throw new CloudFunctionException("unavailable", "אין חיבור לשרת. בדוק את החיבור לאינטרנט ונסה שוב.");
        }

        string body = await response.Content.ReadAsStringAsync();
        JsonNode? json = null;
        try { json = JsonNode.Parse(body); } catch (JsonException) { }

        // פרוטוקול Callable: הצלחה = { "result": ... }, כישלון = { "error": { "status", "message" } }
        var error = json?["error"];
        if (!response.IsSuccessStatusCode || error != null)
        {
            string status = error?["status"]?.GetValue<string>() ?? response.StatusCode.ToString();
            string message = error?["message"]?.GetValue<string>() ?? "אירעה שגיאה בשרת. נסה שוב.";
            // שגיאה פנימית לא צריכה להגיע למשתמש כטקסט טכני
            if (status == "INTERNAL") message = "אירעה שגיאה בשרת. נסה שוב.";
            AppLog.Info($"CloudFunctions.{name} failed: {status} {message}");
            throw new CloudFunctionException(status, message);
        }

        var result = json?["result"];
        if (typeof(T) == typeof(JsonNode)) return (T)(object)(result ?? JsonValue.Create(true)!);
        return result.Deserialize<T>(JsonOptions) ?? throw new CloudFunctionException("INTERNAL", "תשובה לא צפויה מהשרת.");
    }
}

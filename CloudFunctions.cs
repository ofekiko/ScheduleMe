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

    /// <summary>עד מתי (מילישניות UTC) אפשר לבטל/להעביר בלי מגבלת השעות - רבע שעה אחרי הקביעה.</summary>
    public long? GraceUntil { get; set; }
    public bool IsRecurring { get; set; }
    public string? Subject { get; set; }
    public string? StudentNotes { get; set; }

    /// <summary>בהיסטוריה ("השיעורים שלי"): יש לשיעור סיכום של המורה.</summary>
    public bool HasNote { get; set; }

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

    /// <summary>קבצים שהתלמיד צירף לשיעור (המורה רואה בכל שיעור; התלמיד - בשיעורים שלו).</summary>
    public List<LessonFile>? Files { get; set; }
    public int FileCount => Files?.Count ?? 0;

    /// <summary>שיעור אונליין, והקישור אליו (רק לבעל השיעור ולמורה).</summary>
    public bool IsOnline { get; set; }
    public string? OnlineLink { get; set; }

    /// <summary>כמה זמן השיעור תופס ביומן, כולל ההפסקה שאחריו (לפי ההגדרות של המורה).</summary>
    public int TotalBlockedMinutes => DurationMinutes + ScheduleRules.Current.BreakMinutes;
}

/// <summary>
/// חוקי היומן כפי שהמורה הגדיר (מגיעים מהשרת עם כל טעינת יומן). זמנים בדקות מתחילת היום.
/// </summary>
public class ScheduleRules
{
    /// <summary>החוקים האחרונים שהגיעו מהשרת (עד אז - ברירות המחדל).</summary>
    public static ScheduleRules Current { get; set; } = new();

    public int BreakMinutes { get; set; } = 15;
    public int CancelMinHours { get; set; } = 4;
    public int DayStart { get; set; } = 10 * 60;
    public int LastStart { get; set; } = 21 * 60;
    public int FridayEnd { get; set; } = 14 * 60;
    public int MaxDaysAhead { get; set; } = 14;
    public int MinMinutesAhead { get; set; } = 60;
    public int SlotMinutes { get; set; } = 15;

    /// <summary>כמה חודשים אחרי השיעור הסיכום (והקבצים שלו) נמחק.</summary>
    public int NoteRetentionMonths { get; set; } = 3;

    /// <summary>כמה חודשים אחרי השיעור נמחקים קבצים שהתלמיד צירף.</summary>
    public int AttachmentRetentionMonths { get; set; } = 1;

    /// <summary>האם המורה הגדיר קישור לשיעורים אונליין (ואז אפשר לבחור אונליין בקביעה).</summary>
    public bool OnlineEnabled { get; set; }

    public TimeSpan FirstSlot => TimeSpan.FromMinutes(DayStart);

    /// <summary>המשבצת האחרונה שאפשר להתחיל בה ביום מסוים (בשישי - כך ששיעור של שעה כולל ההפסקה יסתיים בזמן).</summary>
    public TimeSpan LastSlot(DayOfWeek day) =>
        TimeSpan.FromMinutes(day == DayOfWeek.Friday ? Math.Min(LastStart, FridayEnd - 60 - BreakMinutes) : LastStart);
}

/// <summary>שורה ברשימת התשלומים: שיעור אחד שהתקיים (adminPayments).</summary>
public class PaymentRow
{
    /// <summary>המפתח ב-/Payments: "{date}_{kind}_{id}".</summary>
    public string Key { get; set; } = "";
    public string Date { get; set; } = "";
    public string Start { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string Kind { get; set; } = "";
    public string Subject { get; set; } = "";
    public string StudentEmail { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string? ParentName { get; set; }
    public string? StudentUid { get; set; }
    public decimal Price { get; set; }
    public bool CustomPrice { get; set; }
    public bool Paid { get; set; }
    public string? PaidDate { get; set; }
    public bool Receipt { get; set; }

    /// <summary>למי שייך החוב: בחשבון משפחתי - ההורה (כל הילדים יחד).</summary>
    public string PayerName => ParentName ?? StudentName;
}

public class PaymentSettings
{
    public decimal Price60 { get; set; }
    public decimal Price90 { get; set; }
    public decimal Price120 { get; set; }
    public string? StartDate { get; set; }
}

public class PaymentsResult
{
    public string Today { get; set; } = "";
    public PaymentSettings Settings { get; set; } = new();
    public List<PaymentRow> Rows { get; set; } = new();
    /// <summary>חודשים בטווח שחלק מהשיעורים שלהם נמחקו (אחרי 3 חודשים) - נשאר רק הסיכום.</summary>
    public List<ArchiveMonth> Archive { get; set; } = new();
}

/// <summary>סיכום של חודש שהשיעורים שלו נמחקו (/Earnings/{YYYY-MM}).</summary>
public class ArchiveMonth
{
    public string Month { get; set; } = "";
    public decimal Received { get; set; }
    public int Lessons { get; set; }
    public int Minutes { get; set; }
    public List<EarningsStudent> Students { get; set; } = new();
}

public class EarningsStudent
{
    public string Name { get; set; } = "";
    public decimal Received { get; set; }
    public int Lessons { get; set; }
}

/// <summary>סיכום הכנסות לשנה (adminEarnings).</summary>
public class YearEarnings
{
    public string Today { get; set; } = "";
    public int Year { get; set; }
    public decimal Received { get; set; }
    public decimal Unpaid { get; set; }
    public int Lessons { get; set; }
    public int Minutes { get; set; }
    public decimal MonthlyAverage { get; set; }
    public List<YearMonth> Months { get; set; } = new();
    public List<EarningsStudent> Students { get; set; } = new();
}

public class YearMonth
{
    public int Month { get; set; }
    public decimal Received { get; set; }
    public decimal Unpaid { get; set; }
    public int Lessons { get; set; }
    public int Minutes { get; set; }
    /// <summary>חלק מהשיעורים של החודש כבר נמחקו (נשאר הסיכום).</summary>
    public bool Archived { get; set; }
}

/// <summary>סיכום שיעור ושיעורי בית (/LessonNotes). StudentName/KidId רק בחשבון משפחתי.</summary>
public class LessonNote
{
    public string DateString { get; set; } = "";
    public string StartTime { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Homework { get; set; } = "";
    public string? KidId { get; set; }
    public string? StudentName { get; set; }
    public List<LessonFile>? Files { get; set; }
}

/// <summary>קובץ מצורף לסיכום. Path רק אצל המורה (התלמיד מקבל רק Url).</summary>
public class LessonFile
{
    public string Name { get; set; } = "";
    public string? Path { get; set; }
    public string? Url { get; set; }
    public long Size { get; set; }
    public string? ContentType { get; set; }

    public string SizeText => Size >= 1024 * 1024 ? $"{Size / 1024.0 / 1024.0:0.#} MB" : $"{Math.Max(1, Size / 1024)} KB";
}

public class LessonFilesResult
{
    public List<LessonFile> Files { get; set; } = new();
}

public class LessonNotesResult
{
    public List<LessonNote> Notes { get; set; } = new();
}

public class ScheduleResult
{
    /// <summary>התאריך היום בישראל, לפי השרת.</summary>
    public string Today { get; set; } = "";
    public int NowMinutes { get; set; }

    /// <summary>עד כמה שעות לפני השיעור תלמיד יכול לבטל (נקבע בשרת, ב-RULES).</summary>
    public int CancelMinHours { get; set; } = 4;

    public ScheduleRules? Rules { get; set; }

    public Dictionary<string, List<ScheduleEntry>> Days { get; set; } = new();
    public List<ScheduleEntry>? History { get; set; }

    /// <summary>תלמיד: הימים בטווח שהוא ברשימת ההמתנה שלהם.</summary>
    public List<string>? WaitlistDates { get; set; }

    /// <summary>תלמיד: השעה והאורך שביקש לכל יום (הרשמות ישנות ליום שלם - לא כאן).</summary>
    public Dictionary<string, WaitTime>? WaitlistTimes { get; set; }

    /// <summary>מורה: מי מחכה לכל יום.</summary>
    public Dictionary<string, List<string>>? WaitlistByDate { get; set; }
}

/// <summary>שעה ואורך שתלמיד מחכה להם ברשימת ההמתנה.</summary>
public class WaitTime
{
    public string Start { get; set; } = "";
    public int Duration { get; set; } = 60;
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

    public static async Task<ScheduleResult> GetSchedule(DateTime from, DateTime to, bool includeHistory = false)
    {
        var result = await Call<ScheduleResult>("getSchedule", new
        {
            from = from.ToString("yyyy-MM-dd"),
            to = to.ToString("yyyy-MM-dd"),
            includeHistory
        });
        if (result.Rules != null) ScheduleRules.Current = result.Rules;
        return result;
    }

    /// <summary>המורה: כל השיעורים שהתקיימו בטווח, עם המחיר ומצב התשלום והקבלה.</summary>
    public static Task<PaymentsResult> AdminPayments(DateTime from, DateTime to) =>
        Call<PaymentsResult>("adminPayments", new { from = from.ToString("yyyy-MM-dd"), to = to.ToString("yyyy-MM-dd") });

    /// <summary>סיכום הכנסות לשנה: כמה התקבל בכל חודש ומכל תלמיד (כולל חודשים שהשיעורים שלהם נמחקו).</summary>
    public static Task<YearEarnings> AdminEarnings(int year) => Call<YearEarnings>("adminEarnings", new { year });

    /// <summary>מוחק את החשבון של התלמיד המחובר: הפרופיל, השיעורים העתידיים וההתחברות.</summary>
    public static Task DeleteMyAccount() => Call<JsonNode>("deleteMyAccount", new { });

    /// <summary>
    /// קובע שיעור. עם dryRun=true רק בודק שאפשר (בלי לשמור).
    /// זורק CloudFunctionException עם הסבר אם החוקים לא מאפשרים.
    /// </summary>
    public static async Task<string?> BookLesson(DateTime date, string start, int duration, string? subject, string? notes, string? kidId, bool dryRun = false, bool online = false) =>
        (await Call<JsonNode>("bookLesson", new
        {
            date = date.ToString("yyyy-MM-dd"),
            start,
            duration,
            subject,
            notes = notes ?? "",
            kidId,
            online,
            dryRun
        }))?["id"]?.GetValue<string>();

    /// <summary>
    /// שיעור אונליין / פרונטלי. מורה: כל שיעור (בשיעור קבוע - כל הסדרה), אפשר קישור מיוחד.
    /// תלמיד: רק שיעור רגיל שלו, עם הקישור הקבוע. הצד השני מקבל הודעה.
    /// </summary>
    public static Task SetLessonOnline(ScheduleEntry lesson, bool online, string? link = null)
    {
        var (kind, id) = KeyOf(lesson);
        return Call<JsonNode>("setLessonOnline", new { date = lesson.DateString, kind, id, online, link });
    }

    /// <summary>רשימת המתנה: הודעה כשהשעה start (לאורך duration דקות) מתפנה ביום הזה.</summary>
    public static Task JoinWaitlist(DateTime date, string start, int duration) =>
        Call<JsonNode>("joinWaitlist", new { date = date.ToString("yyyy-MM-dd"), start, duration });

    public static Task LeaveWaitlist(DateTime date) =>
        Call<JsonNode>("leaveWaitlist", new { date = date.ToString("yyyy-MM-dd") });

    /// <summary>
    /// ביטול שיעור ע"י תלמיד: שיעור רגיל נמחק, שיעור קבוע מבוטל רק לתאריך הזה.
    /// השרת דוחה ביטול פחות מ-CancelMinHours שעות לפני השיעור.
    /// </summary>
    public static Task CancelLesson(ScheduleEntry lesson) =>
        lesson.Kind != null
            // שורה של המורה: Kind ו-Id מגיעים ישירות
            ? CancelLesson(lesson.DateString, lesson.Kind, lesson.Id!)
            : CancelLesson(lesson.DateString, lesson.IsRecurring ? "recurring" : "lesson", (lesson.IsRecurring ? lesson.RecurringId : lesson.Id)!);

    /// <summary>"lesson" / "recurring" והמפתח במסד - גם לשורה של המורה וגם לשורה של התלמיד.</summary>
    private static (string Kind, string Id) KeyOf(ScheduleEntry lesson) =>
        lesson.Kind != null
            ? (lesson.Kind, lesson.Id!)
            : (lesson.IsRecurring ? "recurring" : "lesson", (lesson.IsRecurring ? lesson.RecurringId : lesson.Id)!);

    /// <summary>
    /// העברת שיעור לזמן אחר. שיעור קבוע זז רק לתאריך הזה. עם dryRun=true רק בודק שאפשר.
    /// תלמיד: לפי חוקי הביטול והקביעה. מורה: רק בלי חפיפה. הצד השני מקבל הודעה.
    /// </summary>
    /// <param name="duration">אורך חדש לשיעור (null = נשאר כמו שהיה).</param>
    public static Task MoveLesson(ScheduleEntry lesson, DateTime newDate, string newStart, bool dryRun = false, int? duration = null)
    {
        var (kind, id) = KeyOf(lesson);
        return Call<JsonNode>("moveLesson", new
        {
            date = lesson.DateString, kind, id,
            newDate = newDate.ToString("yyyy-MM-dd"), newStart, dryRun, duration
        });
    }

    /// <summary>המורה: סיכום ושיעורי בית לשיעור שהתחיל (שניהם ריקים = מחיקה). בפעם הראשונה התלמיד מקבל הודעה.</summary>
    public static Task SaveLessonNote(ScheduleEntry lesson, string summary, string homework, IEnumerable<LessonFile>? files = null)
    {
        var (kind, id) = KeyOf(lesson);
        var fileList = (files ?? Enumerable.Empty<LessonFile>()).Select(f => new { path = f.Path, name = f.Name }).ToArray();
        return Call<JsonNode>("saveLessonNote", new { date = lesson.DateString, kind, id, summary, homework, files = fileList });
    }

    private const string StorageBucket = "ofeks-app.firebasestorage.app";
    public const long MaxFileBytes = 15 * 1024 * 1024;

    /// <summary>
    /// המורה: מעלה קובץ ל-Firebase Storage לתיקייה של הסיכום (LessonFiles/{noteKey}/).
    /// הקובץ נשמר בסיכום רק אחרי SaveLessonNote; קובץ שלא נשמר נמחק בשמירה הבאה.
    /// </summary>
    public static Task<LessonFile> UploadLessonFile(string noteKey, string fileName, Stream content, string? contentType) =>
        UploadFile($"LessonFiles/{noteKey}", fileName, content, contentType);

    /// <summary>התלמיד: מעלה קובץ לתיקייה שלו (StudentFiles/{uid}); הוא מצורף לשיעור רק אחרי SetLessonAttachments.</summary>
    public static Task<LessonFile> UploadStudentFile(string fileName, Stream content, string? contentType) =>
        UploadFile($"StudentFiles/{FirebaseService.CurrentUid}", fileName, content, contentType);

    /// <summary>התלמיד: רשימת הקבצים המלאה של השיעור (קבצים שלא ברשימה נמחקים). מחזיר את הרשימה החדשה.</summary>
    public static async Task<List<LessonFile>> SetLessonAttachments(ScheduleEntry lesson, IEnumerable<LessonFile> files)
    {
        var (kind, id) = KeyOf(lesson);
        var result = await Call<LessonFilesResult>("setLessonAttachments", new
        {
            date = lesson.DateString, kind, id,
            files = files.Select(f => new { path = f.Path, name = f.Name }).ToArray()
        });
        return result.Files;
    }

    private static async Task<LessonFile> UploadFile(string folder, string fileName, Stream content, string? contentType)
    {
        var user = FirebaseService.Auth.User ?? throw new CloudFunctionException("unauthenticated", "צריך להתחבר מחדש.");
        string token = await user.GetIdTokenAsync();

        // בנתיב רק אותיות באנגלית/ספרות (השם המקורי, גם בעברית, נשמר לתצוגה)
        string ext = System.IO.Path.GetExtension(fileName);
        string safeExt = new string(ext.Where(c => char.IsAsciiLetterOrDigit(c) || c == '.').ToArray());
        string path = $"{folder}/{Guid.NewGuid():N}{safeExt}";
        string type = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType;

        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://firebasestorage.googleapis.com/v0/b/{StorageBucket}/o?uploadType=media&name={Uri.EscapeDataString(path)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Firebase", token);
        request.Content = new StreamContent(content);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(type);

        HttpResponseMessage response;
        try
        {
            response = await Http.SendAsync(request);
        }
        catch (Exception ex)
        {
            AppLog.Error("UploadLessonFile", ex);
            throw new CloudFunctionException("unavailable", "ההעלאה נכשלה. בדוק את החיבור לאינטרנט ונסה שוב.");
        }
        if (!response.IsSuccessStatusCode)
        {
            AppLog.Info($"UploadLessonFile failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
            throw new CloudFunctionException("upload", "ההעלאה נכשלה. נסה שוב.");
        }

        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync());
        long.TryParse(json?["size"]?.GetValue<string>(), out long size);
        return new LessonFile { Name = fileName, Path = path, Size = size, ContentType = type };
    }

    /// <summary>התלמיד/ההורה: הסיכומים ושיעורי הבית שלו, מהחדש לישן.</summary>
    public static async Task<List<LessonNote>> MyLessonNotes() =>
        (await Call<LessonNotesResult>("myLessonNotes", new { })).Notes;

    /// <summary>המפתח של הסיכום ב-/LessonNotes (כמו בשרת: lessonNoteKey).</summary>
    public static string LessonNoteKey(ScheduleEntry lesson)
    {
        var (kind, id) = KeyOf(lesson);
        return $"{lesson.DateString}_{kind}_{id}";
    }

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

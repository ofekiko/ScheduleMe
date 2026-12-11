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

    // ---- חופשות (מורה) ----
    public static async Task<List<Vacation>> AdminVacations() =>
        (await Call<VacationsResult>("adminVacations", new { })).Vacations;

    /// <summary>השיעורים שכבר קבועים בתקופה (לפני ששומרים חופשה).</summary>
    public static async Task<List<VacationLesson>> AdminVacationPreview(DateTime from, DateTime to) =>
        (await Call<VacationPreviewResult>("adminVacationPreview", new { from = from.ToString("yyyy-MM-dd"), to = to.ToString("yyyy-MM-dd") })).Lessons;

    /// <returns>כמה שיעורים בוטלו.</returns>
    public static async Task<int> AdminAddVacation(DateTime from, DateTime to, string note, bool cancelLessons) =>
        (await Call<AddVacationResult>("adminAddVacation", new { from = from.ToString("yyyy-MM-dd"), to = to.ToString("yyyy-MM-dd"), note, cancelLessons })).Cancelled;

    public static Task AdminDeleteVacation(string id) => Call<JsonNode>("adminDeleteVacation", new { id });

    /// <summary>מוחק את החשבון של התלמיד המחובר: הפרופיל, השיעורים העתידיים וההתחברות.</summary>
    public static Task DeleteMyAccount() => Call<JsonNode>("deleteMyAccount", new { });

    /// <summary>המורה: מוחק תלמיד לגמרי (גם החשבון, כדי שאפשר יהיה להירשם שוב עם אותו מייל).</summary>
    public static Task AdminDeleteStudent(string uid) => Call<JsonNode>("adminDeleteStudent", new { uid });

    /// <summary>שולח משוב למורה (נשמר ברשימת המשוב ונשלח לו במייל).</summary>
    public static Task SubmitFeedback(string text) => Call<JsonNode>("submitFeedback", new { text });

    /// <summary>שומר את פרטי ההרשמה של המשתמש שנוצר עכשיו (השרת בודק ושומר ב-/Students/{uid}).</summary>
    public static Task CompleteRegistration(Dictionary<string, object?> profile) => Call<JsonNode>("completeRegistration", new { profile });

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

    /// <summary>תלמיד: בקשה להפוך שיעור רגיל שלו לשיעור קבוע כל שבוע (cancel=true מבטל את הבקשה).</summary>
    public static Task RequestRecurring(string lessonId, bool cancel = false) =>
        Call<JsonNode>("requestRecurring", new { lessonId, cancel });

    /// <summary>המורה: הבקשות לשיעור קבוע שמחכות, עם השבועות שבהם השעה כבר תפוסה.</summary>
    public static async Task<List<RecurringRequest>> AdminRecurringRequests() =>
        (await Call<RecurringRequestsResult>("adminRecurringRequests", new { }))?.Requests ?? new();

    /// <summary>המורה מאשר או דוחה בקשה לשיעור קבוע. מחזיר את התאריכים שדולגו.</summary>
    public static Task AdminRespondRecurring(string id, bool approve) =>
        Call<JsonNode>("adminRespondRecurring", new { id, approve });

    /// <summary>המורה: סיכום החודש (עד היום) והחודש הקודם להשוואה.</summary>
    public static Task<MonthSummaryResult?> AdminMonthSummary(string? month = null) =>
        Call<MonthSummaryResult>("adminMonthSummary", new { month });

    /// <summary>המורה מאשר (approve) או דוחה בקשה של תלמיד לשיעור באותו יום.</summary>
    public static Task AdminRespondPending(string id, bool approve) =>
        Call<JsonNode>("adminRespondPending", new { id, approve });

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

    /// <summary>
    /// "שינוי פרטי השיעור": משך / מקצוע / פרונטלי-אונליין (null = בלי שינוי), באותו יום ושעה.
    /// שיעור קבוע משתנה רק לשבוע הזה. מחזיר את מזהה השיעור אחרי השינוי (חדש אם זה היה שיעור קבוע).
    /// </summary>
    public static async Task<string?> UpdateLessonDetails(ScheduleEntry lesson, int? duration, string? subject, bool? online)
    {
        var (kind, id) = KeyOf(lesson);
        var res = await Call<JsonNode>("updateLessonDetails", new { date = lesson.DateString, kind, id, duration, subject, online });
        return res?["id"]?.GetValue<string>();
    }

    /// <summary>המורה: סיכום ושיעורי בית לשיעור שהתחיל (שניהם ריקים = מחיקה). בפעם הראשונה התלמיד מקבל הודעה.</summary>
    public static Task SaveLessonNote(ScheduleEntry lesson, string summary, string homework, IEnumerable<LessonFile>? files = null, IEnumerable<string>? worksheets = null)
    {
        var (kind, id) = KeyOf(lesson);
        var fileList = (files ?? Enumerable.Empty<LessonFile>()).Select(f => new { path = f.Path, name = f.Name }).ToArray();
        return Call<JsonNode>("saveLessonNote", new { date = lesson.DateString, kind, id, summary, homework, files = fileList, worksheets = (worksheets ?? Enumerable.Empty<string>()).ToArray() });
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

    /// <summary>המורה: מעלה דף עבודה לספרייה (Worksheets/). מחזיר גם קישור הורדה שתלמידים מחוברים יכולים לפתוח.</summary>
    public static Task<LessonFile> UploadWorksheet(string fileName, Stream content, string? contentType) =>
        UploadFile("Worksheets", fileName, content, contentType, withUrl: true);

    /// <summary>המורה: מוחק קובץ מ-Storage (למשל דף עבודה שנמחק מהספרייה). קובץ שכבר לא קיים - לא שגיאה.</summary>
    public static async Task DeleteStorageFile(string path)
    {
        var user = FirebaseService.Auth.User ?? throw new CloudFunctionException("unauthenticated", "צריך להתחבר מחדש.");
        string token = await user.GetIdTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Delete,
            $"https://firebasestorage.googleapis.com/v0/b/{StorageBucket}/o/{Uri.EscapeDataString(path)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Firebase", token);
        var response = await Http.SendAsync(request);
        if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.NotFound)
            AppLog.Info($"DeleteStorageFile failed: {(int)response.StatusCode}");
    }

    private static async Task<LessonFile> UploadFile(string folder, string fileName, Stream content, string? contentType, bool withUrl = false)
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
            throw new CloudFunctionException("unavailable", "ההעלאה נכשלה. בדקו את החיבור לאינטרנט ונסו שוב.");
        }
        if (!response.IsSuccessStatusCode)
        {
            AppLog.Info($"UploadLessonFile failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
            throw new CloudFunctionException("upload", "ההעלאה נכשלה. נסו שוב.");
        }

        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync());
        long.TryParse(json?["size"]?.GetValue<string>(), out long size);
        string? url = null;
        string? downloadToken = json?["downloadTokens"]?.GetValue<string>()?.Split(',')[0];
        if (withUrl && !string.IsNullOrEmpty(downloadToken))
            url = $"https://firebasestorage.googleapis.com/v0/b/{StorageBucket}/o/{Uri.EscapeDataString(path)}?alt=media&token={downloadToken}";
        return new LessonFile { Name = fileName, Path = path, Size = size, ContentType = type, Url = url };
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
            throw new CloudFunctionException("unavailable", "אין חיבור. בדקו את החיבור לאינטרנט ונסו שוב.");
        }

        string body = await response.Content.ReadAsStringAsync();
        JsonNode? json = null;
        try { json = JsonNode.Parse(body); } catch (JsonException) { }

        // פרוטוקול Callable: הצלחה = { "result": ... }, כישלון = { "error": { "status", "message" } }
        var error = json?["error"];
        if (!response.IsSuccessStatusCode || error != null)
        {
            string status = error?["status"]?.GetValue<string>() ?? response.StatusCode.ToString();
            string message = error?["message"]?.GetValue<string>() ?? "משהו השתבש. נסו שוב בעוד רגע.";
            // שגיאה פנימית לא צריכה להגיע למשתמש כטקסט טכני
            if (status == "INTERNAL") message = "משהו השתבש. נסו שוב בעוד רגע.";
            AppLog.Info($"CloudFunctions.{name} failed: {status} {message}");
            throw new CloudFunctionException(status, message);
        }

        var result = json?["result"];
        if (typeof(T) == typeof(JsonNode)) return (T)(object)(result ?? JsonValue.Create(true)!);
        return result.Deserialize<T>(JsonOptions) ?? throw new CloudFunctionException("INTERNAL", "משהו השתבש. נסו שוב בעוד רגע.");
    }
}

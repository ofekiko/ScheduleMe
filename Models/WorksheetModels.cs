using Newtonsoft.Json;

namespace OfekTutor;

/// <summary>
/// דף עבודה בספרייה (/Worksheets/Items/{id}). מסודר לפי כיתה ונושא, ואפשר להוסיף רמה (לא חובה).
/// הקובץ עצמו ב-Storage (Worksheets/...), ו-Url הוא קישור הורדה שכל תלמיד מחובר יכול לפתוח.
/// </summary>
public class Worksheet
{
    [JsonIgnore] public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Grade { get; set; } = "";
    public string Subject { get; set; } = "";
    public string? Level { get; set; }
    /// <summary>"מתמטיקה" או "מדעי המחשב". דפים ישנים בלי תחום הם מתמטיקה.</summary>
    public string? Field { get; set; }
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Url { get; set; } = "";
    public long Size { get; set; }
    public string? ContentType { get; set; }
    public long At { get; set; }
    /// <summary>קובץ התשובות (לא חובה). מופיע ככפתור "תשובות" מתחת לדף.</summary>
    public string? AnswersUrl { get; set; }
    public long? AnswersSize { get; set; }

    [JsonIgnore] public LessonFile AsFile => new() { Name = Name, Size = Size, ContentType = ContentType, Url = Url };
}

namespace OfekTutor;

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
    /// <summary>דפי עבודה מהספרייה שצורפו לשיעורי הבית.</summary>
    public List<NoteWorksheet>? Worksheets { get; set; }

    /// <summary>הטקסט של שיעורי הבית, או שם הדף כשיש רק דף עבודה.</summary>
    [Newtonsoft.Json.JsonIgnore]
    public string HomeworkText => !string.IsNullOrWhiteSpace(Homework) ? Homework
        : Worksheets is { Count: > 0 } ? "דף עבודה: " + string.Join(", ", Worksheets.Select(w => w.Title)) : "";
}

/// <summary>דף עבודה שצורף לסיכום (עותק של הפרטים מהספרייה).</summary>
public class NoteWorksheet
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Level { get; set; }
    public string Url { get; set; } = "";
    public string? AnswersUrl { get; set; }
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

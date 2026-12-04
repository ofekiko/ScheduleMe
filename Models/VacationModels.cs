namespace OfekTutor;

/// <summary>חופשה של המורה (/Vacations): בימים From עד To (כולל) היומן סגור לקביעות.</summary>
public class Vacation
{
    public string? Id { get; set; }
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string Note { get; set; } = "";

    public DateTime FromDate => DateTime.Parse(From);
    public DateTime ToDate => DateTime.Parse(To);
    public bool Covers(DateTime date) => date.Date >= FromDate && date.Date <= ToDate;

    /// <summary>"20.12 – 27.12" (מימין לשמאל), או "14.1" ליום אחד.</summary>
    public string RangeText => From == To
        ? $"{FromDate.Day}.{FromDate.Month}"
        : $"‏{FromDate.Day}.{FromDate.Month}‏ – ‏{ToDate.Day}.{ToDate.Month}‏";
}

public class VacationsResult
{
    public List<Vacation> Vacations { get; set; } = new();
}

/// <summary>שיעור שכבר קבוע בתקופה של חופשה חדשה (כדי שהמורה יחליט מה לעשות איתו).</summary>
public class VacationLesson
{
    public string DateString { get; set; } = "";
    public string StartTimeString { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string StudentName { get; set; } = "";
    public bool IsRecurring { get; set; }
}

public class VacationPreviewResult
{
    public List<VacationLesson> Lessons { get; set; } = new();
}

public class AddVacationResult
{
    public int Cancelled { get; set; }
}

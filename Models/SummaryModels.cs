namespace OfekTutor;

/// <summary>בקשה של תלמיד להפוך שיעור לשיעור קבוע (adminRecurringRequests).</summary>
public class RecurringRequest
{
    public string Id { get; set; } = "";
    public string StudentName { get; set; } = "";
    public int DayOfWeek { get; set; }
    public string StartTime { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string Subject { get; set; } = "";
    public string FromDate { get; set; } = "";
    /// <summary>אם לא null - אי אפשר לאשר (השעה תפוסה כל שבוע), וזו הסיבה.</summary>
    public string? Blocked { get; set; }
    /// <summary>שבועות שבהם השעה כבר תפוסה: השיעור הקבוע ידלג עליהם.</summary>
    public List<string> SkipDates { get; set; } = new();
}

public class RecurringRequestsResult
{
    public List<RecurringRequest> Requests { get; set; } = new();
}

public class MonthSummaryResult
{
    public string Today { get; set; } = "";
    /// <summary>החודש עוד לא נגמר: Previous הוא אותה תקופה בחודש הקודם.</summary>
    public bool Ongoing { get; set; }
    public MonthSummary Current { get; set; } = new();
    public MonthSummary Previous { get; set; } = new();
}

public class MonthSummary
{
    public string Month { get; set; } = "";
    public string Title { get; set; } = "";
    public int Lessons { get; set; }
    public int Minutes { get; set; }
    public double Income { get; set; }
    public double Received { get; set; }
    public double Unpaid { get; set; }
    public List<string> UnpaidStudents { get; set; } = new();
    public int ActiveStudents { get; set; }
    public int NewStudents { get; set; }
    public int Cancellations { get; set; }
    public int LateCancellations { get; set; }
    public double LateFees { get; set; }
    public int TeacherCancellations { get; set; }
    public List<MonthStudentLine> ByStudent { get; set; } = new();
    public List<MonthSubjectLine> BySubject { get; set; } = new();
    public bool Partial { get; set; }
}

public class MonthStudentLine
{
    public string Name { get; set; } = "";
    public int Lessons { get; set; }
    public double Amount { get; set; }
}

public class MonthSubjectLine
{
    public string Subject { get; set; } = "";
    public int Lessons { get; set; }
}

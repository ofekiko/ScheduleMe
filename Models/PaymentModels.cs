namespace OfekTutor;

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

namespace OfekTutor;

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

    /// <summary>שיעור לאותו יום שמחכה לאישור של המורה.</summary>
    public bool Pending { get; set; }

    /// <summary>בקשה להעביר שיעור קיים להיום: מאיפה ("12/12 בשעה 18:00"). עד האישור השיעור נשאר שם.</summary>
    public string? MoveFrom { get; set; }

    /// <summary>תלמיד: ביקשתי להפוך את השיעור הזה לשיעור קבוע, והבקשה מחכה לאישור של המורה.</summary>
    public bool RecurringRequested { get; set; }

    /// <summary>תלמיד: זמן שהמורה חסם (לא יתפנה, אז אי אפשר לחכות לו ברשימת ההמתנה).</summary>
    public bool IsBlocked { get; set; }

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

    /// <summary>מורה: שעה ששמורה למי שקיבל הודעה מרשימת ההמתנה (Kind = "hold"), עד השעה הזאת.</summary>
    public string? HoldUntil { get; set; }
    public bool IsHold => Kind == "hold";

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

public class ScheduleResult
{
    /// <summary>התאריך היום בישראל, לפי השרת.</summary>
    public string Today { get; set; } = "";
    public int NowMinutes { get; set; }

    /// <summary>עד כמה שעות לפני השיעור תלמיד יכול לבטל (נקבע בשרת, ב-RULES).</summary>
    public int CancelMinHours { get; set; } = 4;

    public ScheduleRules? Rules { get; set; }

    /// <summary>תלמיד: המחיר לפי אורך השיעור בדקות (עם מחיר מיוחד אם יש). null אם אין מחירים.</summary>
    public Dictionary<int, decimal>? Prices { get; set; }

    public Dictionary<string, List<ScheduleEntry>> Days { get; set; } = new();
    public List<ScheduleEntry>? History { get; set; }

    /// <summary>תלמיד: הימים בטווח שהוא ברשימת ההמתנה שלהם.</summary>
    public List<string>? WaitlistDates { get; set; }

    /// <summary>תלמיד: השעה והאורך שביקש לכל יום (הרשמות ישנות ליום שלם - לא כאן).</summary>
    public Dictionary<string, WaitTime>? WaitlistTimes { get; set; }

    /// <summary>חופשות של המורה שנוגעות בטווח (בימים האלה היומן סגור).</summary>
    public List<Vacation>? Vacations { get; set; }

    /// <summary>מורה: מי מחכה לכל יום.</summary>
    public Dictionary<string, List<string>>? WaitlistByDate { get; set; }
}

/// <summary>שעה ואורך שתלמיד מחכה להם ברשימת ההמתנה.</summary>
public class WaitTime
{
    public string Start { get; set; } = "";
    public int Duration { get; set; } = 60;
}

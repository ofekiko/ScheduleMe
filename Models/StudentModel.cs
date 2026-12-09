namespace OfekTutor;

public class StudentModel
{
    /// <summary>המפתח ב-/Students (לא נשמר בתוך הרשומה).</summary>
    [Newtonsoft.Json.JsonIgnore] public string Uid { get; set; } = "";
    public string FullName { get; set; }
    public string Email { get; set; } 
    public string Phone { get; set; }
    public string Address { get; set; }
    public string Grade { get; set; }
    public string Units { get; set; }
    public bool WantsNotifications { get; set; } = true;
    public bool WantsEmails { get; set; } = true;

    /// <summary>איזו גרסה של התקנון אושרה (TermsPage.LastUpdated). ריק = נרשם לפני שהיה תקנון.</summary>
    public string? TermsAccepted { get; set; }

    /// <summary>חשבון משפחתי: בעל החשבון הוא הורה, והשיעורים נקבעים לילדים שב-Kids.</summary>
    public bool IsParent { get; set; }
    public Dictionary<string, KidModel>? Kids { get; set; }

    /// <summary>הילדים בחשבון משפחתי, ממוינים לפי שם (ריק בחשבון רגיל).</summary>
    public List<KeyValuePair<string, KidModel>> KidList =>
        IsParent && Kids != null
            ? Kids.Where(k => !string.IsNullOrWhiteSpace(k.Value?.FullName)).OrderBy(k => k.Value.FullName).ToList()
            : new();
}

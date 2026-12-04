namespace OfekTutor;

/// <summary>ילד/ה בחשבון משפחתי (Students/{uid}/Kids/{kidId}).</summary>
public class KidModel
{
    public string FullName { get; set; } = "";
    public string? Grade { get; set; }
    public string? Units { get; set; }
}

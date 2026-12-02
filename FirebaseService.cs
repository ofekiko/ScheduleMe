using Firebase.Auth;
using Firebase.Auth.Providers;
using Firebase.Auth.Repository;
using Firebase.Database;
using Firebase.Database.Query;

namespace OfekTutor;

/// <summary>
/// נקודה אחת לכל החיבור לפיירבייס: התחברות, מסד נתונים וקבועים.
/// כל בקשה למסד הנתונים נשלחת עם טוקן ההתחברות של המשתמש, כדי שחוקי האבטחה בשרת יוכלו לזהות אותו.
/// </summary>
public static class FirebaseService
{
    // מפתח ה-Web API של פיירבייס אינו סוד (הוא מזהה את הפרויקט). האבטחה עצמה נאכפת ע"י חוקי המסד בשרת.
    private const string WebApiKey = "AIzaSyB_c3dOn0-Vx8r66F12z7bNRYmMiUs41Dg";
    private const string AuthDomain = "ofeks-app.firebaseapp.com";
    private const string DatabaseUrl = "https://ofeks-app-default-rtdb.europe-west1.firebasedatabase.app/";

    public const string AdminEmail = "ofekiko89@gmail.com";

    private const string RememberMeKey = "remember_me";

    // שומר רק את ה-Refresh Token (לא את הסיסמה) בתיקייה הפרטית של האפליקציה.
    public static FirebaseAuthClient Auth { get; } = new FirebaseAuthClient(new FirebaseAuthConfig
    {
        ApiKey = WebApiKey,
        AuthDomain = AuthDomain,
        Providers = new FirebaseAuthProvider[] { new EmailProvider() },
        UserRepository = new FileUserRepository("OfekTutor")
    });

    public static FirebaseClient Db { get; } = new FirebaseClient(DatabaseUrl, new FirebaseOptions
    {
        AuthTokenAsyncFactory = async () =>
        {
            var user = Auth.User;
            return user == null ? null : await user.GetIdTokenAsync();
        }
    });

    public static string? CurrentUid => Auth.User?.Uid;
    public static string? CurrentEmail => Auth.User?.Info?.Email;

    public static bool IsAdmin(string? email) =>
        string.Equals(email, AdminEmail, StringComparison.OrdinalIgnoreCase);

    public static bool RememberMe
    {
        get => Preferences.Default.Get(RememberMeKey, false);
        set => Preferences.Default.Set(RememberMeKey, value);
    }

    public static void SignOut()
    {
        RememberMe = false;
        Auth.SignOut();
    }

    /// <summary>
    /// התנתקות של תלמיד/הורה: קודם מוחקים את כתובת ההתראות של המכשיר מהחשבון,
    /// כדי שמכשיר שהתנתק לא ימשיך לקבל התראות של החשבון הזה.
    /// </summary>
    public static async Task SignOutStudentAsync()
    {
        try
        {
            var uid = CurrentUid;
            if (uid != null && !IsAdmin(CurrentEmail))
                await Db.Child("Students").Child(uid).Child("FcmToken").DeleteAsync();
        }
        catch (Exception ex)
        {
            AppLog.Error("SignOut: clear FcmToken", ex);
        }
        SignOut();
    }

    /// <summary>
    /// מוחק את האימייל והסיסמה שגרסאות קודמות של האפליקציה שמרו במכשיר.
    /// </summary>
    public static void RemoveLegacySavedPassword()
    {
        SecureStorage.Default.Remove("saved_email");
        SecureStorage.Default.Remove("saved_password");
    }

    /// <summary>
    /// במקום לשלוח מייל ישירות מהאפליקציה (שדרש סיסמת ג'ימייל בתוך הקוד),
    /// האפליקציה מוסיפה בקשה לתור, ופונקציית ענן שולחת את המייל למורה.
    /// </summary>
    public static async Task QueueTeacherEmail(string subject, string body)
    {
        try
        {
            await Db.Child("EmailQueue").PostAsync(new Dictionary<string, string> { ["Subject"] = subject, ["Body"] = body });
        }
        catch (Exception ex)
        {
            AppLog.Error("QueueTeacherEmail", ex);
            // מייל התראה למורה אינו קריטי; לא מפילים את הפעולה של התלמיד בגללו.
        }
    }
}

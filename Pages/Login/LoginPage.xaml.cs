using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Plugin.Firebase.CloudMessaging;
using Firebase.Database.Query;
using Firebase.Auth;
using System;

namespace OfekTutor;

public partial class LoginPage : ContentPage
{
    // מנעול שמונע מהפונקציה לרוץ פעמיים במקביל
    private bool _isProcessingLogin = false;


    public LoginPage()
    {
        InitializeComponent();
        Theme.PasswordEye(PasswordEye, PasswordEntry);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_isProcessingLogin) return;

        try
        {
            // גרסאות קודמות שמרו את הסיסמה עצמה במכשיר - מוחקים אותה.
            FirebaseService.RemoveLegacySavedPassword();
        }
        catch (Exception ex)
        {
            AppLog.Error("RemoveLegacySavedPassword", ex);
        }

        bool hasSavedUser;
        try
        {
            hasSavedUser = FirebaseService.Auth.User != null && FirebaseService.RememberMe;
            AppLog.Info($"LoginPage.OnAppearing: savedUser={FirebaseService.Auth.User != null}, rememberMe={FirebaseService.RememberMe}");
        }
        catch (Exception ex)
        {
            AppLog.Error("LoginPage.OnAppearing/read saved user", ex);
            hasSavedUser = false;
        }

        if (hasSavedUser)
        {
            LoginFormLayout.IsVisible = false;
            LoadingLayout.IsVisible = true;
            RememberMeCheckBox.IsChecked = true;

            // כניסה מהירה: אם כבר נכנסו מהמכשיר הזה, פותחים מיד את האפליקציה עם השם השמור,
            // והבדיקות (טוקן, פרטי התלמיד, התראות) רצות ברקע. אם החשבון נחסם או הסיסמה שונתה - חוזרים להתחברות.
            if (TryFastStart()) return;

            _isProcessingLogin = true;
            try
            {
                // מרענן את הטוקן; אם החשבון נמחק או הסיסמה שונתה, זה ייכשל ונחזור למסך ההתחברות.
                await FirebaseService.Auth.User.GetIdTokenAsync(true);
                await ContinueAfterLogin(showWelcome: false);
            }
            catch (Exception ex)
            {
                AppLog.Error("Auto-login", ex);
                try { FirebaseService.SignOut(); } catch (Exception signOutEx) { AppLog.Error("SignOut", signOutEx); }
                LoginFormLayout.IsVisible = true;
                LoadingLayout.IsVisible = false;
            }
            finally
            {
                _isProcessingLogin = false;
            }
        }
        else
        {
            // המשתמש לא ביקש "זכור אותי" - לא נכנסים אוטומטית.
            try { if (FirebaseService.Auth.User != null) FirebaseService.Auth.SignOut(); }
            catch (Exception ex) { AppLog.Error("SignOut (no remember me)", ex); }
            LoginFormLayout.IsVisible = true;
            LoadingLayout.IsVisible = false;
        }
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        if (_isProcessingLogin) return;
        _isProcessingLogin = true;
        FormError.IsVisible = false;

        string email = EmailEntry.Text?.Trim();
        string password = PasswordEntry.Text;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            FormError.Text = "צריך למלא אימייל וסיסמה.";
            FormError.IsVisible = true;
            _isProcessingLogin = false;
            return;
        }

        // מסך "נכנסים..." מהלחיצה ועד שהמסך הבא נפתח (בשגיאה חוזרים לטופס)
        LoginFormLayout.IsVisible = false;
        LoadingLayout.IsVisible = true;

        try
        {
            await FirebaseService.Auth.SignInWithEmailAndPasswordAsync(email, password);
        }
        catch (Exception)
        {
            LoginFormLayout.IsVisible = true;
            LoadingLayout.IsVisible = false;
            await Popups.ShowAlert("הכניסה נכשלה", "האימייל או הסיסמה לא נכונים.", "סגירה");
            _isProcessingLogin = false;
            return;
        }

        FirebaseService.RememberMe = RememberMeCheckBox.IsChecked;
        PasswordEntry.Text = "";

        try
        {
            await ContinueAfterLogin(showWelcome: true);
        }
        catch (Exception ex)
        {
            AppLog.Error("ContinueAfterLogin", ex);
            LoginFormLayout.IsVisible = true;
            LoadingLayout.IsVisible = false;
            await Popups.ShowAlert("הכניסה לא הושלמה", "האימייל והסיסמה נכונים, אבל הפרטים שלך לא נטענו. נסו שוב.", "סגירה");
        }
        finally
        {
            _isProcessingLogin = false;
        }
    }

    private async Task ContinueAfterLogin(bool showWelcome)
    {
        string loggedInEmail = FirebaseService.CurrentEmail;
        string uid = FirebaseService.CurrentUid;

        if (FirebaseService.IsAdmin(loggedInEmail))
        {
            // המורה מקבל התראה כשתלמיד מבקש שיעור לאותו יום
            await RequestNotificationPermission();
            _ = RegisterTeacherPushToken();
            App.SetRoot(new TeacherTabs());
            return;
        }

        // קוראים רק את הרשומה של התלמיד עצמו (לפי ה-UID), לא את כל התלמידים.
        var currentStudent = await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
        string studentName = currentStudent?.FullName ?? loggedInEmail;
        if (currentStudent != null) RememberStudent(uid, studentName, currentStudent.TermsAccepted);

        // ההרשאה להתראות נשאלת כאן (לפני שעוברים מסך), אבל רישום הכתובת לשרת רץ ברקע ולא מעכב את הכניסה
        await RequestNotificationPermission();
        if (currentStudent != null) _ = RegisterPushToken(uid);

        // חשבון שנרשם לפני התקנון (או לפני העדכון האחרון שלו): מאשרים פעם אחת
        if (currentStudent != null && currentStudent.TermsAccepted != TermsPage.LastUpdated)
        {
            async Task Accept()
            {
                try { await FirebaseService.Db.Child("Students").Child(uid).PatchAsync(new { TermsAccepted = TermsPage.LastUpdated }); }
                catch (Exception ex) { AppLog.Error("accept terms", ex); }
                App.SetRoot(new StudentTabs(studentName, loggedInEmail));
            }

            bool agreed = await Popups.ShowConfirm("התקנון עודכן",
                "כדי להמשיך צריך לאשר את תקנון השימוש. בין השאר: ביטול פחות מ-6 שעות לפני השיעור - 50 ₪, ביטול פחות משעתיים לפני השיעור - 100 ₪, ואם התלמיד לא נמצא כשהמורה מגיע - מחיר מלא.",
                "אני מסכים/ה", "לקריאת התקנון");
            if (agreed) await Accept();
            else await Navigation.PushAsync(new TermsPage(Accept));
            return;
        }

        App.SetRoot(new StudentTabs(studentName, loggedInEmail));
    }

    // ---- כניסה מהירה ----
    private static string NameKey(string uid) => $"fast_name_{uid}";
    private static string TermsKey(string uid) => $"fast_terms_{uid}";

    private static void RememberStudent(string uid, string name, string? termsAccepted)
    {
        Preferences.Default.Set(NameKey(uid), name);
        Preferences.Default.Set(TermsKey(uid), termsAccepted ?? "");
    }

    /// <summary>פותח את האפליקציה מיד, בלי לחכות לרשת. רק אם כבר נכנסו מהמכשיר הזה והתקנון מאושר.</summary>
    private bool TryFastStart()
    {
        string? uid = FirebaseService.CurrentUid;
        string email = FirebaseService.CurrentEmail ?? "";
        if (string.IsNullOrEmpty(uid)) return false;

        bool admin = FirebaseService.IsAdmin(email);
        string name = Preferences.Default.Get(NameKey(uid), "");
        if (!admin && (name.Length == 0 || Preferences.Default.Get(TermsKey(uid), "") != TermsPage.LastUpdated)) return false;

        AppLog.Info("LoginPage: fast start");
        // לא מחליפים את המסך באמצע OnAppearing: ה-Shell עוד נבנה (fragments של אנדרואיד), והחלפה כאן
        // מפילה את האפליקציה (NullReferenceException ב-ShellToolbarTracker). Dispatch רץ אחרי שהבנייה מסתיימת.
        Dispatcher.Dispatch(() =>
        {
            try { App.SetRoot(admin ? new TeacherTabs() : new StudentTabs(name, email)); }
            catch (Exception ex) { AppLog.Error("Fast start/SetRoot", ex); }
        });
        _ = VerifyInBackground(uid, admin);
        return true;
    }

    /// <summary>הבדיקות שהיו מעכבות את הפתיחה: האם ההתחברות עדיין בתוקף, השם העדכני והתראות.</summary>
    private static async Task VerifyInBackground(string uid, bool admin)
    {
        try
        {
            await FirebaseService.Auth.User.GetIdTokenAsync(true);
        }
        catch (FirebaseAuthException ex) when (ex.Reason is AuthErrorReason.UserDisabled or AuthErrorReason.UserNotFound
            or AuthErrorReason.InvalidIDToken or AuthErrorReason.InvalidAccessToken or AuthErrorReason.LoginCredentialsTooOld)
        {
            // החשבון נחסם / נמחק / הסיסמה שונתה: חוזרים למסך ההתחברות
            AppLog.Error("Fast start: session rejected", ex);
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try { FirebaseService.SignOut(); } catch (Exception signOutEx) { AppLog.Error("SignOut", signOutEx); }
                MessagesState.Reset();
                if (Application.Current?.Windows.Count > 0)
                    Application.Current.Windows[0].Page = new AppNavigationPage(new LoginPage());
            });
            return;
        }
        catch (Exception ex)
        {
            // אין רשת וכדומה: ממשיכים עם מה שיש, הבקשות הבאות ינסו שוב
            AppLog.Error("Fast start: token refresh", ex);
        }

        if (admin)
        {
            await MainThread.InvokeOnMainThreadAsync(RequestNotificationPermission);
            await RegisterTeacherPushToken();
            return;
        }
        try
        {
            var student = await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
            if (student == null) return;
            // אם התקנון עודכן, בפתיחה הבאה הכניסה תהיה הרגילה ותבקש לאשר אותו
            RememberStudent(uid, student.FullName ?? Preferences.Default.Get(NameKey(uid), ""), student.TermsAccepted);
        }
        catch (Exception ex) { AppLog.Error("Fast start: student", ex); }

        await MainThread.InvokeOnMainThreadAsync(RequestNotificationPermission);
        await RegisterPushToken(uid);
    }

    /// <summary>מאנדרואיד 13 צריך לבקש הרשאה להצגת התראות, אחרת התזכורות נחסמות בשקט.</summary>
    internal static async Task RequestNotificationPermission()
    {
#if ANDROID
        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
                await Permissions.RequestAsync<Permissions.PostNotifications>();
        }
        catch (Exception ex) { AppLog.Error("notification permission", ex); }
#else
        await Task.CompletedTask;
#endif
    }

    private static async Task RegisterPushToken(string uid)
    {
#if ANDROID
        try
        {
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            string fcmToken = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
            if (!string.IsNullOrEmpty(fcmToken))
                await FirebaseService.Db.Child("Students").Child(uid).Child("Devices").Child(PushDeviceId())
                    .PatchAsync(new { Token = fcmToken, At = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
        }
        catch (Exception ex) { AppLog.Error("push token registration", ex); }
#else
        await Task.CompletedTask;
#endif
    }

    /// <summary>
    /// מזהה קבוע של הטלפון הזה (נשמר במכשיר). לכל טלפון יש טוקן משלו ב-Devices,
    /// כך שאותו חשבון מקבל התראות בכמה טלפונים בבת אחת.
    /// </summary>
    private static string PushDeviceId()
    {
        string id = Preferences.Default.Get("push_device_id", "");
        if (id.Length == 0) { id = Guid.NewGuid().ToString("N"); Preferences.Default.Set("push_device_id", id); }
        return id;
    }

    /// <summary>הטלפונים של המורה: לשם נשלחות התראות על בקשות לשיעור היום (/TeacherDevice/Devices).</summary>
    private static async Task RegisterTeacherPushToken()
    {
#if ANDROID
        try
        {
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            string fcmToken = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
            if (!string.IsNullOrEmpty(fcmToken))
                await FirebaseService.Db.Child("TeacherDevice").Child("Devices").Child(PushDeviceId())
                    .PatchAsync(new { Token = fcmToken, At = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
        }
        catch (Exception ex) { AppLog.Error("teacher push token registration", ex); }
#else
        await Task.CompletedTask;
#endif
    }

    private async void OnGoToRegisterClicked(object sender, EventArgs e)
    {
        await Navigation.PushAsync(new RegisterPage());
    }

    private async void OnForgotPasswordClicked(object sender, EventArgs e)
    {
        string email = EmailEntry.Text;

        if (string.IsNullOrWhiteSpace(email))
        {
            email = await Popups.ShowPrompt("איפוס סיסמה", "באיזה אימייל נרשמת?", "שליחה", "ביטול", keyboard: Keyboard.Email);
            if (string.IsNullOrWhiteSpace(email)) return;
        }
        else
        {
            bool confirm = await Popups.ShowConfirm("איפוס סיסמה", $"לשלוח קישור לאיפוס הסיסמה אל:\n{email}?", "שליחה", "ביטול");
            if (!confirm) return;
        }

        try
        {
            await FirebaseService.Auth.ResetEmailPasswordAsync(email.Trim());
            // פיירבייס לא אומר אם יש חשבון עם האימייל (הגנה על החשבונות) - לכן הנוסח "אם קיים"
            await Popups.ShowAlert("איפוס סיסמה", "אם קיים חשבון עם האימייל הזה, שלחנו אליו קישור לאיפוס. לא הגיע? בדקו בספאם, או שאולי נרשמתם עם אימייל אחר.", "סגירה");
        }
        catch (Exception)
        {
            await Popups.ShowAlert("הקישור לא נשלח", "בדקו שהאימייל נכתב נכון ושיש חיבור לאינטרנט, ונסו שוב.", "סגירה");
        }
    }
}

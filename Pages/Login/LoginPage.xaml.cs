using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Plugin.Firebase.CloudMessaging;
using Firebase.Database.Query;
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

        string email = EmailEntry.Text?.Trim();
        string password = PasswordEntry.Text;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            await Popups.ShowAlert("שגיאה", "אנא הזן אימייל וסיסמה.", "הבנתי");
            _isProcessingLogin = false;
            return;
        }

        try
        {
            await FirebaseService.Auth.SignInWithEmailAndPasswordAsync(email, password);
        }
        catch (Exception)
        {
            LoginFormLayout.IsVisible = true;
            LoadingLayout.IsVisible = false;
            await Popups.ShowAlert("שגיאת התחברות", "כתובת אימייל או סיסמה שגויים.", "סגור");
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
            await Popups.ShowAlert("שגיאה", "ההתחברות הצליחה אבל לא הצלחנו לטעון את הנתונים. נסה שוב.", "סגור");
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
            if (showWelcome)
            {
                await Popups.ShowAlert("שלום המורה!", "התחברת בהצלחה כמנהל המערכת.", "המשך");
            }
            App.SetRoot(new TeacherTabs());
            return;
        }

        // קוראים רק את הרשומה של התלמיד עצמו (לפי ה-UID), לא את כל התלמידים.
        var currentStudent = await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
        string studentName = currentStudent?.FullName ?? loggedInEmail;

        if (showWelcome)
        {
            await Popups.ShowAlert("מעולה!", "התחברת בהצלחה.", "המשך");
        }

#if ANDROID
        try
        {
            // מאנדרואיד 13 צריך לבקש הרשאה להצגת התראות, אחרת התזכורות נחסמות בשקט.
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                await Permissions.RequestAsync<Permissions.PostNotifications>();
            }

            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            string fcmToken = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();

            if (currentStudent != null && !string.IsNullOrEmpty(fcmToken))
            {
                await FirebaseService.Db.Child("Students").Child(uid).PatchAsync(new { FcmToken = fcmToken });
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("push token registration", ex);
        }
#endif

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
                "כדי להמשיך צריך לאשר את תקנון השימוש. בין השאר: ביטול מאוחר - 50 ₪, ביטול פחות משעתיים לפני השיעור - 100 ₪, ואם התלמיד לא נמצא כשהמורה מגיע - מחיר מלא.",
                "אני מסכים/ה", "לקריאת התקנון");
            if (agreed) await Accept();
            else await Navigation.PushAsync(new TermsPage(Accept));
            return;
        }

        App.SetRoot(new StudentTabs(studentName, loggedInEmail));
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
            email = await Popups.ShowPrompt("איפוס סיסמה", "אנא הזן את כתובת האימייל שאיתה נרשמת:", "שלח", "ביטול", keyboard: Keyboard.Email);
            if (string.IsNullOrWhiteSpace(email)) return;
        }
        else
        {
            bool confirm = await Popups.ShowConfirm("איפוס סיסמה", $"האם לשלוח קישור לאיפוס סיסמה לכתובת:\n{email}?", "כן, שלח", "ביטול");
            if (!confirm) return;
        }

        try
        {
            await FirebaseService.Auth.ResetEmailPasswordAsync(email.Trim());
            await Popups.ShowAlert("נשלח בהצלחה", "שלחנו לך קישור לאיפוס הסיסמה למייל (בדוק גם בתיקיית הספאם/קידומי מכירות).", "הבנתי");
        }
        catch (Exception)
        {
            await Popups.ShowAlert("שגיאה", "לא מצאנו חשבון עם האימייל הזה או שהייתה שגיאת תקשורת.", "סגור");
        }
    }
}

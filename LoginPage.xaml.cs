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

    // ==========================================
    // מנוע החלונות המעוצבים (Popups Engine)
    // ==========================================
    private TaskCompletionSource<bool> _alertTcs;
    private TaskCompletionSource<bool> _confirmTcs;
    private TaskCompletionSource<string> _promptTcs;

    private void CloseAllPopups_Tapped(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false;
        CustomAlertPopup.IsVisible = false;
        CustomConfirmPopup.IsVisible = false;
        CustomPromptPopup.IsVisible = false;

        _alertTcs?.TrySetResult(true);
        _confirmTcs?.TrySetResult(false);
        _promptTcs?.TrySetResult(null);
    }

    private Task ShowCustomAlert(string title, string message, string cancel = "אישור")
    {
        AlertTitleLabel.Text = title;
        AlertMessageLabel.Text = message;
        AlertOkButton.Text = cancel;

        OverlayBackground.IsVisible = true;
        CustomAlertPopup.IsVisible = true;

        _alertTcs = new TaskCompletionSource<bool>();
        return _alertTcs.Task;
    }

    private void AlertOk_Clicked(object sender, EventArgs e) { CloseAllPopups_Tapped(null, null); }

    private Task<bool> ShowCustomConfirm(string title, string message, string accept = "כן", string cancel = "לא")
    {
        ConfirmTitleLabel.Text = title;
        ConfirmMessageLabel.Text = message;
        ConfirmOkButton.Text = accept;
        ConfirmCancelButton.Text = cancel;

        OverlayBackground.IsVisible = true;
        CustomConfirmPopup.IsVisible = true;

        _confirmTcs = new TaskCompletionSource<bool>();
        return _confirmTcs.Task;
    }

    private void ConfirmCancel_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomConfirmPopup.IsVisible = false;
        _confirmTcs?.TrySetResult(false);
    }

    private void ConfirmOk_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomConfirmPopup.IsVisible = false;
        _confirmTcs?.TrySetResult(true);
    }

    private Task<string> ShowCustomPrompt(string title, string message, string accept = "אישור", string cancel = "ביטול")
    {
        PromptTitleLabel.Text = title;
        PromptMessageLabel.Text = message;
        PromptOkButton.Text = accept;
        PromptCancelButton.Text = cancel;
        PromptEntry.Text = "";

        OverlayBackground.IsVisible = true;
        CustomPromptPopup.IsVisible = true;

        _promptTcs = new TaskCompletionSource<string>();
        return _promptTcs.Task;
    }

    private void PromptCancel_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomPromptPopup.IsVisible = false;
        _promptTcs?.TrySetResult(null);
    }

    private void PromptOk_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomPromptPopup.IsVisible = false;
        _promptTcs?.TrySetResult(PromptEntry.Text);
    }
    // ==========================================

    public LoginPage()
    {
        InitializeComponent();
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
            await ShowCustomAlert("שגיאה", "אנא הזן אימייל וסיסמה.", "הבנתי");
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
            await ShowCustomAlert("שגיאת התחברות", "כתובת אימייל או סיסמה שגויים.", "סגור");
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
            await ShowCustomAlert("שגיאה", "ההתחברות הצליחה אבל לא הצלחנו לטעון את הנתונים. נסה שוב.", "סגור");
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
                await ShowCustomAlert("שלום המורה!", "התחברת בהצלחה כמנהל המערכת.", "המשך");
            }
            Application.Current.MainPage = new NavigationPage(new AdminDashboardPage());
            return;
        }

        // קוראים רק את הרשומה של התלמיד עצמו (לפי ה-UID), לא את כל התלמידים.
        var currentStudent = await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
        string studentName = currentStudent?.FullName ?? loggedInEmail;

        if (showWelcome)
        {
            await ShowCustomAlert("מעולה!", "התחברת בהצלחה.", "המשך");
        }

        try
        {
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            string fcmToken = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();

            if (currentStudent != null && !string.IsNullOrEmpty(fcmToken))
            {
                await FirebaseService.Db.Child("Students").Child(uid).PatchAsync(new { FcmToken = fcmToken });
            }
        }
        catch (Exception)
        {
            // התראות פוש לא זמינות (למשל בווינדוס) - ממשיכים בלי.
        }

        Application.Current.MainPage = new NavigationPage(new StudentCalendarPage(studentName, loggedInEmail));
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
            email = await ShowCustomPrompt("איפוס סיסמה", "אנא הזן את כתובת האימייל שאיתה נרשמת:", "שלח", "ביטול");
            if (string.IsNullOrWhiteSpace(email)) return;
        }
        else
        {
            bool confirm = await ShowCustomConfirm("איפוס סיסמה", $"האם לשלוח קישור לאיפוס סיסמה לכתובת:\n{email}?", "כן, שלח", "ביטול");
            if (!confirm) return;
        }

        try
        {
            await FirebaseService.Auth.ResetEmailPasswordAsync(email.Trim());
            await ShowCustomAlert("נשלח בהצלחה", "שלחנו לך קישור לאיפוס הסיסמה למייל (בדוק גם בתיקיית הספאם/קידומי מכירות).", "הבנתי");
        }
        catch (Exception)
        {
            await ShowCustomAlert("שגיאה", "לא מצאנו חשבון עם האימייל הזה או שהייתה שגיאת תקשורת.", "סגור");
        }
    }
}

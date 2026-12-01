using Firebase.Auth;
using Firebase.Auth.Providers;
using Firebase.Database;
using Firebase.Database.Query;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Plugin.Firebase.CloudMessaging;
using System;

namespace OfekTutor;

public partial class LoginPage : ContentPage
{
    private string webApiKey = "AIzaSyB_c3dOn0-Vx8r66F12z7bNRYmMiUs41Dg"; 
    private FirebaseClient firebaseClient = new FirebaseClient("https://ofeks-app-default-rtdb.europe-west1.firebasedatabase.app/");
    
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

        string savedEmail = await SecureStorage.Default.GetAsync("saved_email");
        string savedPassword = await SecureStorage.Default.GetAsync("saved_password");

        if (!string.IsNullOrWhiteSpace(savedEmail) && !string.IsNullOrWhiteSpace(savedPassword))
        {
            LoginFormLayout.IsVisible = false;
            LoadingLayout.IsVisible = true;

            EmailEntry.Text = savedEmail;
            PasswordEntry.Text = savedPassword;
            RememberMeCheckBox.IsChecked = true;

            await Task.Delay(200); 
            OnLoginClicked(this, EventArgs.Empty);
        }
        else
        {
            LoginFormLayout.IsVisible = true;
            LoadingLayout.IsVisible = false;
        }
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        if (_isProcessingLogin) return;
        _isProcessingLogin = true;

        string email = EmailEntry.Text;
        string password = PasswordEntry.Text;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            await ShowCustomAlert("שגיאה", "אנא הזן אימייל וסיסמה.", "הבנתי");
            _isProcessingLogin = false;
            return;
        }

        try
        {
            var config = new FirebaseAuthConfig
            {
                ApiKey = webApiKey,
                AuthDomain = "ofeks-app.firebaseapp.com",
                Providers = new FirebaseAuthProvider[] { new EmailProvider() }
            };
            
            var client = new FirebaseAuthClient(config);
            var userCredential = await client.SignInWithEmailAndPasswordAsync(email, password);
            string loggedInEmail = userCredential.User.Info.Email;

            if (RememberMeCheckBox.IsChecked)
            {
                await SecureStorage.Default.SetAsync("saved_email", email);
                await SecureStorage.Default.SetAsync("saved_password", password);
            }
            else
            {
                SecureStorage.Default.Remove("saved_email");
                SecureStorage.Default.Remove("saved_password");
            }

            if (loggedInEmail.ToLower() == "ofekiko89@gmail.com")
            {
                if (sender is Button)
                {
                    await ShowCustomAlert("שלום המורה!", "התחברת בהצלחה כמנהל המערכת.", "המשך");
                }
                Application.Current.MainPage = new NavigationPage(new AdminDashboardPage());
            }
            else
            {
                var studentsData = await firebaseClient.Child("Students").OnceAsync<StudentModel>();
                
                var studentNode = studentsData.FirstOrDefault(s => s.Object.Email.ToLower() == loggedInEmail.ToLower());
                var currentStudent = studentNode?.Object;
                string studentName = currentStudent != null ? currentStudent.FullName : loggedInEmail;

                if (sender is Button)
                {
                    await ShowCustomAlert("מעולה!", "התחברת בהצלחה.", "המשך");
                }

                await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
                string fcmToken = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();

                if (studentNode != null && !string.IsNullOrEmpty(fcmToken))
                {
                    await firebaseClient
                        .Child("Students")
                        .Child(studentNode.Key) 
                        .PatchAsync(new { FcmToken = fcmToken });
                }

                Application.Current.MainPage = new NavigationPage(new StudentCalendarPage(studentName, loggedInEmail));
            }
        }
        catch (Exception ex)
        {
            // חשוב להחזיר את המסך הרגיל לפני שמקפיצים את הודעת השגיאה כדי שלא יהיה רקע מוזר
            LoginFormLayout.IsVisible = true;
            LoadingLayout.IsVisible = false;
            
            await ShowCustomAlert("שגיאת התחברות", "כתובת אימייל או סיסמה שגויים.", "סגור");
        }
        finally
        {
            _isProcessingLogin = false;
        }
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
            var config = new FirebaseAuthConfig 
            { 
                ApiKey = webApiKey, 
                AuthDomain = "ofeks-app.firebaseapp.com", 
                Providers = new FirebaseAuthProvider[] { new EmailProvider() } 
            };
            var client = new FirebaseAuthClient(config);
            
            await client.ResetEmailPasswordAsync(email.Trim());
            await ShowCustomAlert("נשלח בהצלחה", "שלחנו לך קישור לאיפוס הסיסמה למייל (בדוק גם בתיקיית הספאם/קידומי מכירות).", "הבנתי");
        }
        catch (Exception)
        {
            await ShowCustomAlert("שגיאה", "לא מצאנו חשבון עם האימייל הזה או שהייתה שגיאת תקשורת.", "סגור");
        }
    }
}
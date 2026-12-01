using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Firebase.Auth;
using Firebase.Auth.Providers;
using Firebase.Database;
using Firebase.Database.Query;

namespace OfekTutor;

public partial class RegisterPage : ContentPage
{
    private string webApiKey = "AIzaSyB_c3dOn0-Vx8r66F12z7bNRYmMiUs41Dg"; 

    // ==========================================
    // מנוע החלונות המעוצבים (Popups Engine)
    // ==========================================
    private TaskCompletionSource<bool> _alertTcs;

    private void CloseAllPopups_Tapped(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false;
        CustomAlertPopup.IsVisible = false;
        
        _alertTcs?.TrySetResult(true);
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
    // ==========================================

    public RegisterPage()
    {
        InitializeComponent();
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        string name = NameEntry.Text;
        string phone = PhoneEntry.Text;
        string email = EmailEntry.Text;
        string address = AddressEntry.Text; 
        string password = PasswordEntry.Text;
        string confirmPassword = ConfirmPasswordEntry.Text;
        
        string? grade = GradePicker.SelectedItem as string;
        string? units = UnitsPicker.SelectedItem as string;

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone) || 
            string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(address) || 
            string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(confirmPassword) || 
            grade == null || units == null)
        {
            await ShowCustomAlert("שגיאה", "אנא מלא/י את כל השדות כדי להמשיך.", "הבנתי");
            return; 
        }

        if (!email.Contains("@") || !email.Contains("."))
        {
            await ShowCustomAlert("שגיאה", "כתובת האימייל אינה תקינה.", "הבנתי");
            return;
        }

        if (password.Length < 6)
        {
            await ShowCustomAlert("שגיאה", "הסיסמה חייבת להכיל לפחות 6 תווים.", "הבנתי");
            return;
        }

        if (password != confirmPassword)
        {
            await ShowCustomAlert("שגיאה", "הסיסמאות אינן תואמות. אנא נסה/י שוב.", "הבנתי");
            return;
        }

        string cleanPhone = phone.Replace("-", "").Replace(" ", "");
        if (cleanPhone.Length != 10 || !cleanPhone.StartsWith("05") || !cleanPhone.All(char.IsDigit))
        {
            await ShowCustomAlert("שגיאה", "מספר הטלפון אינו תקין.", "הבנתי");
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
            var userCredential = await client.CreateUserWithEmailAndPasswordAsync(email, password);
            string userId = userCredential.User.Info.Uid; 
            
            var studentData = new
            {
                FullName = name,
                Phone = cleanPhone,
                Email = email,
                Address = address, 
                Grade = grade,
                Units = units,
                RegistrationDate = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
            };

            var firebaseClient = new FirebaseClient("https://ofeks-app-default-rtdb.europe-west1.firebasedatabase.app/");
            
            await firebaseClient
                .Child("Students")
                .Child(userId)
                .PutAsync(studentData);

            await ShowCustomAlert("מעולה!", $"ברוך הבא {name}!\nההרשמה בוצעה בהצלחה.", "המשך");

            Application.Current.Windows[0].Page = new NavigationPage(new LoginPage());        
        }
        catch (Exception ex) 
        {
            await ShowCustomAlert("שגיאת הרשמה", $"התרחשה שגיאה מול השרת:\n{ex.Message}", "סגור");
        }
    }
}
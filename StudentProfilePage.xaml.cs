using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Firebase.Database;
using Firebase.Database.Query;
using Firebase.Auth;
using Firebase.Auth.Providers;

namespace OfekTutor;

public partial class StudentProfilePage : ContentPage
{
    private string _studentEmail;
    private string _studentDbKey; 
    private StudentModel _currentStudent;
    
    private FirebaseClient firebaseClient = new FirebaseClient("https://ofeks-app-default-rtdb.europe-west1.firebasedatabase.app/");
    private string webApiKey = "AIzaSyB_c3dOn0-Vx8r66F12z7bNRYmMiUs41Dg"; 

    // ==========================================
    // מנוע החלונות המעוצבים (Popups Engine)
    // ==========================================
    private TaskCompletionSource<bool> _alertTcs;
    private TaskCompletionSource<bool> _confirmTcs;

    private void CloseAllPopups_Tapped(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false;
        CustomAlertPopup.IsVisible = false;
        CustomConfirmPopup.IsVisible = false;
        
        _alertTcs?.TrySetResult(true);
        _confirmTcs?.TrySetResult(false);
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
    // ==========================================

    public StudentProfilePage(string studentEmail)
    {
        InitializeComponent();
        _studentEmail = studentEmail;
        LoadStudentData();
    }

    private async void LoadStudentData()
    {
        try
        {
            var students = await firebaseClient.Child("Students").OnceAsync<StudentModel>();
            var studentNode = students.FirstOrDefault(s => s.Object.Email == _studentEmail);
            
            if (studentNode != null)
            {
                _studentDbKey = studentNode.Key;
                _currentStudent = studentNode.Object;

                NameEntry.Text = _currentStudent.FullName;
                PhoneEntry.Text = _currentStudent.Phone;
                AddressEntry.Text = _currentStudent.Address;
                GradePicker.SelectedItem = _currentStudent.Grade;
                UnitsPicker.SelectedItem = _currentStudent.Units;
                
                NotificationsSwitch.IsToggled = _currentStudent.WantsNotifications;
            }
        }
        catch (Exception)
        {
            await ShowCustomAlert("שגיאה", "לא הצלחנו לטעון את הנתונים שלך.", "סגור");
        }
    }

    private async void OnSaveClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_studentDbKey)) return;

        string name = NameEntry.Text;
        string phone = PhoneEntry.Text;
        string address = AddressEntry.Text;

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(address))
        {
            await ShowCustomAlert("שגיאה", "אנא מלא את כל השדות (שם, טלפון, כתובת).", "הבנתי");
            return;
        }

        string cleanPhone = phone.Replace("-", "").Replace(" ", "");
        if (cleanPhone.Length != 10 || !cleanPhone.StartsWith("05") || !cleanPhone.All(char.IsDigit))
        {
            await ShowCustomAlert("שגיאה", "מספר הטלפון אינו תקין. יש להזין מספר בעל 10 ספרות שמתחיל ב-05.", "הבנתי");
            return;
        }

        _currentStudent.FullName = NameEntry.Text;
        _currentStudent.Phone = PhoneEntry.Text;
        _currentStudent.Address = AddressEntry.Text;
        _currentStudent.Grade = GradePicker.SelectedItem?.ToString() ?? _currentStudent.Grade;
        _currentStudent.Units = UnitsPicker.SelectedItem?.ToString() ?? _currentStudent.Units;
        
        _currentStudent.WantsNotifications = NotificationsSwitch.IsToggled;

        try
        {
            await firebaseClient.Child("Students").Child(_studentDbKey).PutAsync(_currentStudent);
            await ShowCustomAlert("הצלחה", "הפרטים עודכנו בהצלחה!", "סגור");
            await Navigation.PopAsync(); 
        }
        catch (Exception)
        {
            await ShowCustomAlert("שגיאה", "לא הצלחנו לשמור את השינויים.", "סגור");
        }
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool confirm = await ShowCustomConfirm("התנתקות", "האם אתה בטוח שברצונך להתנתק?", "כן, התנתק", "ביטול");
        if (confirm)
        {
            SecureStorage.Default.Remove("saved_email");
            SecureStorage.Default.Remove("saved_password");
            
            Application.Current.MainPage = new NavigationPage(new LoginPage());
        }
    }
    
    private async void OnResetPasswordClicked(object sender, EventArgs e)
    {
        bool confirm = await ShowCustomConfirm("שינוי סיסמה", "האם לשלוח לך קישור לאיפוס הסיסמה למייל?", "כן, שלח", "ביטול");
        if (confirm)
        {
            try
            {
                var config = new FirebaseAuthConfig 
                { 
                    ApiKey = webApiKey, 
                    AuthDomain = "ofeks-app.firebaseapp.com", 
                    Providers = new FirebaseAuthProvider[] { new EmailProvider() } 
                };
                var client = new FirebaseAuthClient(config);
                
                await client.ResetEmailPasswordAsync(_studentEmail);
                await ShowCustomAlert("נשלח בהצלחה", "בדוק את תיבת הדואר הנכנס שלך (או הספאם) כדי להגדיר סיסמה חדשה.", "הבנתי");
            }
            catch (Exception)
            {
                await ShowCustomAlert("שגיאה", "לא הצלחנו לשלוח את מייל האיפוס.", "סגור");
            }
        }
    }
}
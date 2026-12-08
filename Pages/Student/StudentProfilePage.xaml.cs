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
            // קוראים רק את הרשומה של התלמיד המחובר (לפי ה-UID).
            string uid = FirebaseService.CurrentUid;
            var student = uid == null ? null : await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();

            if (student != null)
            {
                _studentDbKey = uid;
                _currentStudent = student;

                NameEntry.Text = _currentStudent.FullName;
                PhoneEntry.Text = _currentStudent.Phone;
                AddressEntry.Text = _currentStudent.Address;
                GradePicker.SelectedItem = _currentStudent.Grade;
                UnitsPicker.SelectedItem = _currentStudent.Units;
                
                NotificationsSwitch.IsToggled = _currentStudent.WantsNotifications;
                EmailsSwitch.IsToggled = _currentStudent.WantsEmails;

                KidsEditor.SetKids(_currentStudent.Kids);
                ParentSwitch.IsToggled = _currentStudent.IsParent; // מפעיל את OnParentToggled
            }
        }
        catch (Exception)
        {
            await Popups.ShowAlert("הפרטים לא נטענו", "נסו שוב בעוד רגע.", "סגירה");
        }
    }

    /// <summary>הורה: השם הוא של ההורה, והכיתה/יחידות של כל ילד נמצאות ברשימת הילדים.</summary>
    private void OnParentToggled(object? sender, ToggledEventArgs e)
    {
        bool parent = e.Value;
        KidsSection.IsVisible = parent;
        StudySection.IsVisible = !parent;
        NameLabel.Text = parent ? "שם מלא (של ההורה)" : "שם מלא";
    }

    private async void OnSaveClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_studentDbKey)) return;
        FormError.IsVisible = false;

        bool isParent = ParentSwitch.IsToggled;
        if (isParent && KidsEditor.Validate() is string kidsError)
        {
            ShowError(kidsError);
            return;
        }

        string name = NameEntry.Text;
        string phone = PhoneEntry.Text;
        string address = AddressEntry.Text;

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(address))
        {
            ShowError("צריך למלא שם, טלפון וכתובת.");
            return;
        }

        string cleanPhone = phone.Replace("-", "").Replace(" ", "");
        if (cleanPhone.Length != 10 || !cleanPhone.StartsWith("05") || !cleanPhone.All(char.IsDigit))
        {
            ShowError("מספר הטלפון לא תקין: צריך 10 ספרות שמתחילות ב-05.");
            return;
        }

        _currentStudent.FullName = NameEntry.Text;
        _currentStudent.Phone = PhoneEntry.Text;
        _currentStudent.Address = AddressEntry.Text;
        _currentStudent.Grade = GradePicker.SelectedItem?.ToString() ?? _currentStudent.Grade;
        _currentStudent.Units = UnitsPicker.SelectedItem?.ToString() ?? _currentStudent.Units;
        
        _currentStudent.WantsNotifications = NotificationsSwitch.IsToggled;
        _currentStudent.WantsEmails = EmailsSwitch.IsToggled;

        try
        {
            // Patch ולא Put: Put היה מוחק שדות שלא קיימים במודל (FcmToken, RegistrationDate).
            var update = new Dictionary<string, object?>
            {
                ["FullName"] = _currentStudent.FullName?.Trim(),
                ["Phone"] = cleanPhone,
                ["Address"] = _currentStudent.Address?.Trim(),
                ["Grade"] = _currentStudent.Grade,
                ["Units"] = _currentStudent.Units,
                ["WantsNotifications"] = _currentStudent.WantsNotifications,
                ["WantsEmails"] = _currentStudent.WantsEmails,
                ["IsParent"] = isParent
            };
            // רשימת הילדים נשמרת רק כשהחשבון משפחתי (אם מכבים - היא נשארת שמורה למקרה שידליקו שוב)
            if (isParent) update["Kids"] = KidsEditor.GetKids();

            using (Popups.Busy("שומר את הפרטים..."))
                await FirebaseService.Db.Child("Students").Child(_studentDbKey).PatchAsync(update);
            OfekTutor.Controls.PopupHost.Toast("הפרטים נשמרו");
            await Navigation.PopAsync(); 
        }
        catch (Exception)
        {
            await Popups.ShowAlert("השינויים לא נשמרו", "נסו שוב בעוד רגע.", "סגירה");
        }
    }

    /// <summary>מחיקת החשבון (דרישה של Google Play). שני אישורים, כי אי אפשר לבטל את זה.</summary>
    private async void OnDeleteAccountClicked(object sender, EventArgs e)
    {
        if (!await Popups.ShowConfirm("מחיקת החשבון",
                "החשבון, הפרטים שלך וכל השיעורים העתידיים יימחקו, ושיעורים קבועים יופסקו.\nאופק יקבל הודעה על כך.\n\nאי אפשר לבטל את המחיקה.",
                "המשך", "ביטול"))
            return;
        if (!await Popups.ShowConfirm("בטוח/ה?", "למחוק את החשבון לצמיתות?", "כן, למחוק", "לא"))
            return;

        try
        {
            using (Popups.Busy("מוחק את החשבון..."))
                await CloudFunctions.DeleteMyAccount();
        }
        catch (Exception ex)
        {
            AppLog.Error("DeleteMyAccount", ex);
            await Popups.ShowAlert("החשבון לא נמחק", ex is CloudFunctionException ? ex.Message : "משהו השתבש. נסו שוב בעוד רגע.", "סגירה");
            return;
        }

        await Popups.ShowAlert("החשבון נמחק", "תודה שלמדת עם אופק.", "סגירה");
        FirebaseService.SignOut();
        Application.Current!.Windows[0].Page = new AppNavigationPage(new LoginPage());
    }

    private async void OnResetPasswordClicked(object sender, EventArgs e)
    {
        bool confirm = await Popups.ShowConfirm("שינוי סיסמה", "לשלוח לך קישור לאיפוס הסיסמה במייל?", "שליחה", "ביטול");
        if (confirm)
        {
            try
            {
                await FirebaseService.Auth.ResetEmailPasswordAsync(_studentEmail);
                await Popups.ShowAlert("נשלח", "הקישור לסיסמה חדשה נמצא במייל. אם הוא לא מגיע, כדאי לבדוק גם בספאם.", "הבנתי");
            }
            catch (Exception)
            {
                await Popups.ShowAlert("מייל האיפוס לא נשלח", "נסו שוב בעוד רגע.", "סגירה");
            }
        }
    }

    /// <summary>בדיקות הטופס: טקסט אדום מעל כפתור השמירה, בלי חלון קופץ.</summary>
    private void ShowError(string text)
    {
        FormError.Text = text;
        FormError.IsVisible = true;
    }
}
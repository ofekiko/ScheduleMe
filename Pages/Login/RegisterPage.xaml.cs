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

    public RegisterPage()
    {
        InitializeComponent();
        Theme.PasswordEye(PasswordEntryEye, PasswordEntry);
        Theme.PasswordEye(ConfirmPasswordEntryEye, ConfirmPasswordEntry);
        AppNavigationPage.CenterTitle(this);
    }

    /// <summary>הורה: השם הוא של ההורה, והכיתה/יחידות נבחרות לכל ילד ברשימת הילדים.</summary>
    private void OnParentToggled(object? sender, ToggledEventArgs e)
    {
        bool parent = e.Value;
        KidsSection.IsVisible = parent;
        StudySection.IsVisible = !parent;
        NameLabel.Text = parent ? "שם מלא (של ההורה)" : "שם מלא";
        DetailsTitle.Text = parent ? "הפרטים שלך (ההורה)" : "הפרטים שלך";
        if (parent && KidsEditor.GetKids().Count == 0) KidsEditor.SetKids(null);
    }

    private async void OnPrivacyClicked(object? sender, EventArgs e) =>
        await Navigation.PushAsync(new PrivacyPolicyPage());

    private async void OnTermsClicked(object? sender, EventArgs e) =>
        await Navigation.PushAsync(new TermsPage());

    private void OnTermsChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (e.Value) TermsError.IsVisible = false;
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        bool isParent = ParentSwitch.IsToggled;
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
            (!isParent && (grade == null || units == null)))
        {
            await Popups.ShowAlert("שגיאה", "אנא מלא/י את כל השדות כדי להמשיך.", "הבנתי");
            return;
        }

        if (isParent && KidsEditor.Validate() is string kidsError)
        {
            await Popups.ShowAlert("שגיאה", kidsError, "הבנתי");
            return;
        }

        if (!email.Contains("@") || !email.Contains("."))
        {
            await Popups.ShowAlert("שגיאה", "כתובת האימייל אינה תקינה.", "הבנתי");
            return;
        }

        if (password.Length < 6)
        {
            await Popups.ShowAlert("שגיאה", "הסיסמה חייבת להכיל לפחות 6 תווים.", "הבנתי");
            return;
        }

        if (password != confirmPassword)
        {
            await Popups.ShowAlert("שגיאה", "הסיסמאות אינן תואמות. אנא נסה/י שוב.", "הבנתי");
            return;
        }

        if (!TermsCheck.IsChecked)
        {
            TermsError.IsVisible = true;
            await Popups.ShowAlert("שגיאה", "צריך לאשר את התקנון ואת מדיניות הפרטיות כדי להירשם.", "הבנתי");
            return;
        }

        string cleanPhone = phone.Replace("-", "").Replace(" ", "");
        if (cleanPhone.Length != 10 || !cleanPhone.StartsWith("05") || !cleanPhone.All(char.IsDigit))
        {
            await Popups.ShowAlert("שגיאה", "מספר הטלפון אינו תקין.", "הבנתי");
            return;
        }

        try
        {
            email = email.Trim();
            var userCredential = await FirebaseService.Auth.CreateUserWithEmailAndPasswordAsync(email, password);
            string userId = userCredential.User.Uid;

            var studentData = new Dictionary<string, object?>
            {
                ["FullName"] = name.Trim(),
                ["Phone"] = cleanPhone,
                // פיירבייס שומר אימיילים באותיות קטנות; שומרים גם כאן כך כדי שההשוואות יתאימו.
                ["Email"] = email.ToLowerInvariant(),
                ["Address"] = address.Trim(),
                ["WantsNotifications"] = NotificationsSwitch.IsToggled,
                ["WantsEmails"] = EmailsSwitch.IsToggled,
                ["RegistrationDate"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                // איזו גרסה של התקנון אושרה בהרשמה
                ["TermsAccepted"] = TermsPage.LastUpdated
            };
            if (isParent)
            {
                studentData["IsParent"] = true;
                studentData["Kids"] = KidsEditor.GetKids();
            }
            else
            {
                studentData["Grade"] = grade;
                studentData["Units"] = units;
            }

            await FirebaseService.Db
                .Child("Students")
                .Child(userId)
                .PutAsync(studentData);

            await Popups.ShowAlert("מעולה!", $"ברוך הבא {name}!\nההרשמה בוצעה בהצלחה.", "המשך");

            Application.Current.Windows[0].Page = new AppNavigationPage(new LoginPage());        
        }
        catch (Exception ex) 
        {
            await Popups.ShowAlert("שגיאת הרשמה", $"התרחשה שגיאה מול השרת:\n{ex.Message}", "סגור");
        }
    }
}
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
        FormError.IsVisible = false;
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
            ShowError("צריך למלא את כל השדות.");
            return;
        }

        if (isParent && KidsEditor.Validate() is string kidsError)
        {
            ShowError(kidsError);
            return;
        }

        if (!email.Contains("@") || !email.Contains("."))
        {
            ShowError("כתובת האימייל לא תקינה.");
            return;
        }

        if (password.Length < 6)
        {
            ShowError("הסיסמה צריכה להיות באורך 6 תווים לפחות.");
            return;
        }

        if (password != confirmPassword)
        {
            ShowError("הסיסמאות לא זהות.");
            return;
        }

        if (!TermsCheck.IsChecked)
        {
            TermsError.IsVisible = true;
            ShowError("צריך לאשר את התקנון ואת מדיניות הפרטיות כדי להירשם.");
            return;
        }

        string cleanPhone = phone.Replace("-", "").Replace(" ", "");
        if (cleanPhone.Length != 10 || !cleanPhone.StartsWith("05") || !cleanPhone.All(char.IsDigit))
        {
            ShowError("מספר הטלפון לא תקין.");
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

            // השרת בודק ושומר (האימייל ותאריך ההרשמה נקבעים שם). ניסיון חוזר רק על תקלת חיבור.
            // אם לא נשמר - מוחקים את החשבון שנוצר, אחרת בניסיון הבא "כבר יש חשבון עם האימייל הזה"
            CloudFunctionException? saveError = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try { await CloudFunctions.CompleteRegistration(studentData); saveError = null; break; }
                catch (CloudFunctionException cfe)
                {
                    saveError = cfe;
                    if (cfe.Status is "INVALID_ARGUMENT" or "FAILED_PRECONDITION" or "UNAUTHENTICATED") break;
                    await Task.Delay(1000 * (attempt + 1));
                }
            }
            if (saveError != null)
            {
                AppLog.Error("Register.Save", saveError);
                try { await userCredential.User.DeleteAsync(); } catch (Exception delEx) { AppLog.Error("Register.DeleteUser", delEx); }
                try { FirebaseService.SignOut(); } catch { }
                ShowError(saveError.Status == "INVALID_ARGUMENT" ? saveError.Message : "ההרשמה נכשלה. בדקו את החיבור ונסו שוב.");
                return;
            }

            await Popups.ShowAlert("נרשמת", $"ההרשמה הושלמה, {name.Trim()}.", "המשך");

            Application.Current.Windows[0].Page = new AppNavigationPage(new LoginPage());        
        }
        catch (Exception ex) 
        {
            AppLog.Error("Register", ex);
            // אותן הודעות כמו באתר (main.js)
            ShowError(ex is FirebaseAuthException { Reason: AuthErrorReason.EmailExists } ? "כבר יש חשבון עם האימייל הזה. אפשר להתחבר." :
                ex is FirebaseAuthException { Reason: AuthErrorReason.WeakPassword } ? "הסיסמה חלשה מדי." : "ההרשמה נכשלה. בדקו את החיבור ונסו שוב.");
        }
    }

    /// <summary>בדיקות הטופס: טקסט אדום מעל כפתור ההרשמה, בלי חלון קופץ (כמו באתר).</summary>
    private void ShowError(string text)
    {
        FormError.Text = text;
        FormError.IsVisible = true;
    }
}
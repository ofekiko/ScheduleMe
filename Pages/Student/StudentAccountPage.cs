using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "פרופיל": הפרטים שלי, צור קשר עם המורה, מדיניות פרטיות והתנתקות.
/// </summary>
public class StudentAccountPage : ContentPage
{
    private const string TeacherPhone = "0558824368";

    private readonly string _email;
    private readonly PopupHost _popups = new();
    private readonly Label _name = new() { FontSize = Theme.FontTitle, FontAttributes = FontAttributes.Bold, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center };

    public StudentAccountPage(string email)
    {
        _email = email;
        Title = "פרופיל";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;

        var avatar = new Border
        {
            WidthRequest = 72, HeightRequest = 72,
            BackgroundColor = Theme.PrimarySoft, StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
            HorizontalOptions = LayoutOptions.Center,
            Content = Theme.Icon("person", Theme.Primary, 38)
        };

        var rows = new VerticalStackLayout
        {
            Spacing = 0,
            Children =
            {
                Row("badge", "הפרטים שלי", async () => await Navigation.PushAsync(new StudentProfilePage(_email))),
                Divider(),
                Row("support_agent", "צור קשר עם אופק", async () => await ShowContact()),
                Divider(),
                Row("privacy_tip", "מדיניות פרטיות", async () => await Navigation.PushAsync(new PrivacyPolicyPage())),
                Divider(),
                Row("logout", "התנתקות", async () => await Logout(), Theme.Danger)
            }
        };

        Content = new Grid
        {
            Children =
            {
                new ScrollView
                {
                    Content = new VerticalStackLayout
                    {
                        Padding = new Thickness(16, 28, 16, 24),
                        Spacing = 10,
                        Children =
                        {
                            avatar,
                            _name,
                            new Label { Text = email, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 14) },
                            Theme.Card(rows, new Thickness(4, 2))
                        }
                    }
                },
                _popups
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            string? uid = FirebaseService.CurrentUid;
            if (uid == null) return;
            var student = await Firebase.Database.Query.QueryExtensions.Child(FirebaseService.Db.Child("Students"), uid).OnceSingleAsync<StudentModel>();
            _name.Text = student?.FullName ?? "";
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentAccountPage.Load", ex);
        }
    }

    private static View Divider() => new BoxView { HeightRequest = 1, Color = Theme.Line, Margin = new Thickness(12, 0) };

    private static View Row(string icon, string text, Func<Task> onTap, Color? color = null)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(40)), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            Padding = new Thickness(10, 14)
        };
        grid.Add(Theme.Icon(icon, color ?? Theme.Slate, 22), 0, 0);
        grid.Add(new Label { Text = text, FontSize = Theme.FontBody, TextColor = color ?? Theme.Text, VerticalOptions = LayoutOptions.Center }, 1, 0);
        if (color == null) grid.Add(Theme.Icon("chevron_left", Theme.TextFaint, 22), 2, 0);
        grid.OnTap(() => _ = onTap());
        return grid;
    }

    private async Task Logout()
    {
        if (!await _popups.ShowConfirm("התנתקות", "להתנתק מהאפליקציה?", "כן, התנתק", "ביטול")) return;
        // ההתראות ממשיכות להגיע גם אחרי התנתקות (תזכורות לשיעורים), לכן לא מוחקים את כתובת ההתראות
        FirebaseService.SignOut();
        Application.Current!.Windows[0].Page = new AppNavigationPage(new LoginPage());
    }

    private async Task ShowContact()
    {
        const string whatsapp = "💬 שלח הודעת WhatsApp";
        const string call = "📞 חיוג";
        const string copy = "📋 העתק מספר טלפון";

        string? choice = await _popups.ShowActionSheet("צור קשר עם אופק", "סגור",
            new PopupAction(whatsapp, Color.FromArgb("#1F9D55")),
            new PopupAction(call),
            new PopupAction(copy));

        try
        {
            switch (choice)
            {
                case whatsapp:
                    await Launcher.OpenAsync($"https://wa.me/972{TeacherPhone[1..]}");
                    break;
                case call:
                    PhoneDialer.Open(TeacherPhone);
                    break;
                case copy:
                    await Clipboard.SetTextAsync(TeacherPhone);
                    await _popups.ShowAlert("הועתק", "מספר הטלפון הועתק.", "אישור");
                    break;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error($"Contact/{choice}", ex);
            await _popups.ShowAlert("לא זמין", $"לא הצלחנו לפתוח. מספר הטלפון: {TeacherPhone}", "סגור");
        }
    }
}

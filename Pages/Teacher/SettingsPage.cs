using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// הגדרות של המורה: חוקי היומן (/Settings/Rules) ומחירים (/Settings/Payments).
/// השרת קורא את החוקים מכאן ובודק כל ערך; שינוי נכנס לתוקף תוך דקה לכל היותר.
/// </summary>
public partial class SettingsPage : ContentPage
{
    private static readonly string[] BreakOptions = { "0", "5", "10", "15", "20", "30" };
    private static readonly string[] NoteMonthsOptions = { "1", "2", "3", "6", "12", "24" };
    private static readonly string[] AttachmentMonthsOptions = { "1", "2", "3", "6", "12" };

    private readonly PopupHost _popups = new();

    private readonly Picker _breakPicker = new() { Title = "הפסקה בין שיעורים", ItemsSource = BreakOptions };
    private readonly Entry _cancelHours = Number("כמה שעות לפני");
    private readonly TimePicker _dayStart = Time();
    private readonly TimePicker _lastStart = Time();
    private readonly TimePicker _fridayEnd = Time();
    private readonly Entry _maxDaysAhead = Number("ימים");
    private readonly Entry _minMinutesAhead = Number("דקות");
    private readonly Entry _price60 = Number("מחיר לשעה");
    private readonly Entry _price90 = Number("ריק = פי 1.5");
    private readonly Entry _price120 = Number("ריק = פי 2");
    private readonly Picker _noteMonths = new() { Title = "חודשים", ItemsSource = NoteMonthsOptions };
    private readonly Picker _attachmentMonths = new() { Title = "חודשים", ItemsSource = AttachmentMonthsOptions };
    private readonly Entry _onlineLink = new()
    {
        Placeholder = "meet.google.com/abc-defg-hij",
        Keyboard = Keyboard.Url,
        TextColor = Theme.Text,
        PlaceholderColor = Theme.TextFaint
    };
    private readonly DatePicker _startDate = new() { Format = "dd/MM/yyyy", TextColor = Theme.Text };

    public SettingsPage()
    {
        Title = "הגדרות";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;

        var form = new VerticalStackLayout
        {
            Padding = new Thickness(16, 20, 16, 30),
            Spacing = 14,
            MaximumWidthRequest = 560,
            Children =
            {
                // חופשות (SettingsPage.Vacations.cs) - נשמרות מיד, בלי "שמור הגדרות"
                VacationsSection(),

                // מראה - נשמר מיד במכשיר הזה
                Section("contrast", "מראה", Appearance.Picker(),
                    new Label { Text = "כל עוד לא בוחרים - בהיר או כהה לפי הגדרת הטלפון. נשמר רק בטלפון הזה.", FontSize = 12, TextColor = Theme.TextFaint }),

                Section("calendar_month", "היומן",
                    Field("הפסקה אחרי כל שיעור (דקות)", "timer", _breakPicker,
                          "0 = שיעורים צמודים: אחרי שיעור ב-16:00 אפשר לקבוע ב-17:00."),
                    Row(Field("השיעור הראשון", "wb_sunny", _dayStart),
                        Field("שעה אחרונה להתחלה", "nights_stay", _lastStart)),
                    Field("בשישי - שעת סיום (כולל ההפסקה)", "event", _fridayEnd),
                    Field("ביטול: עד כמה שעות לפני השיעור", "event_busy", _cancelHours),
                    // "לפחות כמה דקות מראש" ירד: שיעור לאותו יום הוא בקשה שהמורה מאשר
                    Field("כמה ימים מראש", "date_range", _maxDaysAhead,
                          "שיעור לאותו יום אפשר לבקש בכל שעה שעוד לא עברה, והוא מחכה לאישור ביומן.")),

                Section("payments", "מחירים",
                    Row(Field("שיעור של שעה (₪)", "payments", _price60),
                        Field("שעה וחצי (₪)", "payments", _price90)),
                    Field("שיעור של שעתיים (₪)", "payments", _price120),
                    Field("לעקוב אחרי תשלומים מתאריך", "event_available", _startDate,
                          "שיעורים לפני התאריך הזה לא ייחשבו כחוב.")),

                Section("videocam", "שיעורים אונליין",
                    Field("הקישור הקבוע לגוגל מיט", "link", _onlineLink,
                          "כשיש קישור, תלמידים יכולים לבחור שיעור אונליין. ריק = רק שיעורים פרונטליים.")),

                // התקנון ומדיניות הפרטיות - כמו שהתלמידים רואים אותם
                Section("gavel", "תקנון ופרטיות",
                    Row(DocButton("תקנון", () => new TermsPage()), DocButton("מדיניות פרטיות", () => new PrivacyPolicyPage()))),

                Section("folder", "שמירת סיכומים וקבצים",
                    Field("למחוק סיכומי שיעור (וקבצים שלהם) אחרי", "menu_book", _noteMonths,
                          "בחודשים, לפי תאריך השיעור. תשלומים לא נמחקים."),
                    Field("למחוק קבצים שתלמידים צירפו אחרי", "attach_file", _attachmentMonths, "בחודשים.")),

                new Button
                {
                    Text = "שמירת ההגדרות",
                    BackgroundColor = Theme.Primary,
                    TextColor = Theme.OnPrimary,
                    CornerRadius = 12,
                    FontSize = Theme.FontBody,
                    FontAttributes = FontAttributes.None,
                    HeightRequest = 52,
                    Margin = new Thickness(0, 6, 0, 0),
                    Command = new Command(async () => await Save())
                },

                // התנתקות (במקום התפריט שהיה ביומן)
                new Button
                {
                    Text = "התנתקות",
                    BackgroundColor = Theme.Glass,
                    BorderColor = Theme.GlassStroke,
                    BorderWidth = 1,
                    TextColor = Theme.Danger,
                    CornerRadius = 12,
                    FontSize = Theme.FontBody,
                    HeightRequest = 52,
                    Command = new Command(async () =>
                    {
                        if (!await _popups.ShowConfirm("התנתקות", "להתנתק?", "כן, התנתק", "ביטול")) return;
                        FirebaseService.SignOut();
                        Application.Current!.Windows[0].Page = new AppNavigationPage(new LoginPage());
                    })
                }
            }
        };

        Content = new Grid { Children = { new ScrollView { Content = form }, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Task.WhenAll(Load(), LoadVacations());
    }

    private static Entry Number(string placeholder) => new()
    {
        Placeholder = placeholder,
        Keyboard = Keyboard.Numeric,
        FontSize = Theme.FontBody,
        TextColor = Theme.Text,
        PlaceholderColor = Theme.TextFaint,
        BackgroundColor = Colors.Transparent
    };

    private static TimePicker Time() => new() { Format = "HH:mm", FontSize = Theme.FontBody, TextColor = Theme.Text, BackgroundColor = Colors.Transparent };

    /// <summary>כרטיס של נושא: אייקון + כותרת, ומתחתיהם השדות.</summary>
    private static View Section(string icon, string title, params View[] fields)
    {
        var header = new HorizontalStackLayout
        {
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 2),
            Children =
            {
                new Border
                {
                    WidthRequest = 34, HeightRequest = 34, StrokeThickness = 0,
                    BackgroundColor = Theme.PrimarySoft,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                    Content = Theme.Icon(icon, Theme.Primary, 20)
                },
                new Label { Text = title, FontSize = 17, FontAttributes = FontAttributes.None, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center }
            }
        };
        var stack = new VerticalStackLayout { Spacing = 10, Children = { header } };
        foreach (var f in fields) stack.Children.Add(f);
        return Theme.Card(stack, new Thickness(16, 14));
    }

    /// <summary>כפתור שפותח מסמך (תקנון / מדיניות פרטיות).</summary>
    private Button DocButton(string text, Func<Page> page) => new()
    {
        Text = text, FontSize = Theme.FontBody, FontAttributes = FontAttributes.None, CornerRadius = 12, HeightRequest = 46,
        BackgroundColor = Theme.PrimarySoft, TextColor = Theme.ButtonText,
        Command = new Command(async () => await Navigation.PushAsync(page()))
    };

    /// <summary>שני שדות זה לצד זה.</summary>
    private static View Row(View a, View b)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10 };
        grid.Add(a, 0, 0);
        grid.Add(b, 1, 0);
        return grid;
    }

    /// <summary>שדה: תווית מעל, מסגרת עם אייקון ושדה הקלט, והסבר קטן מתחת (אם יש).</summary>
    private static View Field(string label, string icon, View input, string? hint = null)
    {
        if (input is Picker picker)
        {
            picker.FontSize = Theme.FontBody;
            picker.TextColor = Theme.Text;
            picker.TitleColor = Theme.TextFaint;
            picker.BackgroundColor = Colors.Transparent;
        }
        if (input is DatePicker date) { date.FontSize = Theme.FontBody; date.TextColor = Theme.Text; date.BackgroundColor = Colors.Transparent; }
        if (input is Entry entry) { entry.FontSize = Theme.FontBody; entry.BackgroundColor = Colors.Transparent; }

        var frameGrid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 8
        };
        frameGrid.Add(Theme.Icon(icon, Theme.TextFaint, 20), 0, 0);
        frameGrid.Add(input, 1, 0);

        var stack = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label { Text = label, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted },
                new Border
                {
                    BackgroundColor = Theme.Surface,
                    Stroke = Theme.Line,
                    StrokeThickness = 1,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                    Padding = new Thickness(12, 0),
                    MinimumHeightRequest = 48,
                    Content = frameGrid
                }
            }
        };
        if (hint != null) stack.Children.Add(new Label { Text = hint, FontSize = 12, TextColor = Theme.TextFaint });
        return stack;
    }

    private async Task Load()
    {
        // החוקים: הערכים שבתוקף, כפי שהגיעו מהשרת עם היומן
        var rules = ScheduleRules.Current;
        _breakPicker.SelectedItem = BreakOptions.Contains(rules.BreakMinutes.ToString()) ? rules.BreakMinutes.ToString() : null;
        _cancelHours.Text = rules.CancelMinHours.ToString();
        _dayStart.Time = TimeSpan.FromMinutes(rules.DayStart);
        _lastStart.Time = TimeSpan.FromMinutes(rules.LastStart);
        _fridayEnd.Time = TimeSpan.FromMinutes(rules.FridayEnd);
        _maxDaysAhead.Text = rules.MaxDaysAhead.ToString();
        _minMinutesAhead.Text = rules.MinMinutesAhead.ToString();
        _noteMonths.SelectedItem = Pick(NoteMonthsOptions, rules.NoteRetentionMonths);
        _attachmentMonths.SelectedItem = Pick(AttachmentMonthsOptions, rules.AttachmentRetentionMonths);

        try
        {
            var online = await FirebaseService.Db.Child("Settings").Child("Online").OnceSingleAsync<Dictionary<string, string>>();
            _onlineLink.Text = online != null && online.TryGetValue("Link", out var savedLink) ? savedLink : "";
            var prices = await FirebaseService.Db.Child("Settings").Child("Payments").OnceSingleAsync<PaymentSettings>();
            if (prices != null)
            {
                _price60.Text = prices.Price60 > 0 ? prices.Price60.ToString("0.##") : "";
                _price90.Text = prices.Price90 > 0 ? prices.Price90.ToString("0.##") : "";
                _price120.Text = prices.Price120 > 0 ? prices.Price120.ToString("0.##") : "";
                if (DateTime.TryParse(prices.StartDate, out var start)) _startDate.Date = start;
            }
            else
            {
                _startDate.Date = new DateTime(IsraelTime.Today.Year, IsraelTime.Today.Month, 1);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("SettingsPage.Load", ex);
            await _popups.ShowAlert("המחירים לא נטענו", "נסה שוב.", "סגירה");
        }
    }

    /// <summary>הערך ברשימה, או הקרוב אליו (אם נשמר ערך שלא ברשימה).</summary>
    private static string Pick(string[] options, int value) =>
        options.OrderBy(o => Math.Abs(int.Parse(o) - value)).First();

    /// <summary>
    /// גוגל מיט נותן קישור בלי https:// (למשל meet.google.com/abc-defg-hij) - מוסיפים אותו.
    /// http:// הופך ל-https://.
    /// </summary>
    public static string NormalizeLink(string? text)
    {
        string link = (text ?? "").Trim();
        if (link.Length == 0) return "";
        if (link.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) link = "https://" + link[7..];
        else if (!link.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) link = "https://" + link;
        return link;
    }

    private static bool TryInt(Entry entry, int min, int max, out int value) =>
        int.TryParse(entry.Text?.Trim(), out value) && value >= min && value <= max;

    private static int Minutes(TimePicker picker) => (int)(picker.Time ?? TimeSpan.Zero).TotalMinutes;

    private async Task Save()
    {
        int dayStart = Minutes(_dayStart), lastStart = Minutes(_lastStart), fridayEnd = Minutes(_fridayEnd);
        string? error = null;

        if (_breakPicker.SelectedItem is not string breakText) error = "בחר אורך הפסקה.";
        else if (!TryInt(_cancelHours, 0, 72, out _)) error = "שעות לביטול: מספר בין 0 ל-72.";
        else if (!TryInt(_maxDaysAhead, 1, 60, out _)) error = "ימים מראש: מספר בין 1 ל-60.";
        else if (!TryInt(_minMinutesAhead, 0, 1440, out _)) error = "דקות מראש: מספר בין 0 ל-1440.";
        else if (dayStart % 15 != 0 || lastStart % 15 != 0) error = "שעות השיעורים צריכות להיות ברבע שעה (למשל 10:00, 10:15).";
        else if (lastStart < dayStart) error = "השעה האחרונה להתחלת שיעור לא יכולה להיות לפני השעה הראשונה.";
        else if (dayStart < 6 * 60 || lastStart > 23 * 60 || fridayEnd > 23 * 60) error = "שעות השיעורים צריכות להיות בין 06:00 ל-23:00.";

        decimal price60 = 0, price90 = 0, price120 = 0;
        if (error == null && !string.IsNullOrWhiteSpace(_price90.Text) && (!decimal.TryParse(_price90.Text, out price90) || price90 < 0))
            error = "המחיר לשעה וחצי לא תקין.";
        if (error == null && !string.IsNullOrWhiteSpace(_price60.Text) && (!decimal.TryParse(_price60.Text, out price60) || price60 < 0))
            error = "המחיר לשעה לא תקין.";
        if (error == null && !string.IsNullOrWhiteSpace(_price120.Text) && (!decimal.TryParse(_price120.Text, out price120) || price120 < 0))
            error = "המחיר לשעתיים לא תקין.";

        string onlineLink = NormalizeLink(_onlineLink.Text);
        if (error == null && onlineLink.Length > 0 &&
            (!onlineLink.StartsWith("https://") || onlineLink.Contains(' ') || !onlineLink.Contains('.') || onlineLink.Length > 500))
            error = "הקישור לשיעורים אונליין לא תקין. העתק אותו מגוגל מיט (למשל meet.google.com/abc-defg-hij).";
        _onlineLink.Text = onlineLink;

        if (error != null)
        {
            await _popups.ShowAlert("ההגדרות לא נשמרו", error, "הבנתי");
            return;
        }

        var rules = new ScheduleRules
        {
            BreakMinutes = int.Parse((string)_breakPicker.SelectedItem!),
            CancelMinHours = int.Parse(_cancelHours.Text!.Trim()),
            DayStart = dayStart,
            LastStart = lastStart,
            FridayEnd = fridayEnd,
            MaxDaysAhead = int.Parse(_maxDaysAhead.Text!.Trim()),
            MinMinutesAhead = int.Parse(_minMinutesAhead.Text!.Trim()),
            SlotMinutes = ScheduleRules.Current.SlotMinutes,
            NoteRetentionMonths = int.Parse((string?)_noteMonths.SelectedItem ?? "3"),
            AttachmentRetentionMonths = int.Parse((string?)_attachmentMonths.SelectedItem ?? "1")
        };

        var busy = _popups.Busy("שומר את ההגדרות...");
        try
        {
            // השמות כאן חייבים להתאים ל-EDITABLE_RULES בשרת (functions/scheduling.js)
            await FirebaseService.Db.Child("Settings").Child("Rules").PutAsync(new Dictionary<string, int>
            {
                ["breakMinutes"] = rules.BreakMinutes,
                ["cancelMinHours"] = rules.CancelMinHours,
                ["dayStart"] = rules.DayStart,
                ["lastStart"] = rules.LastStart,
                ["fridayEnd"] = rules.FridayEnd,
                ["maxDaysAhead"] = rules.MaxDaysAhead,
                ["minMinutesAhead"] = rules.MinMinutesAhead,
                ["noteRetentionMonths"] = rules.NoteRetentionMonths,
                ["attachmentRetentionMonths"] = rules.AttachmentRetentionMonths
            });
            // Patch: מחירים מיוחדים לתלמידים (StudentPrices) נשארים
            await FirebaseService.Db.Child("Settings").Child("Payments").PatchAsync(new Dictionary<string, object>
            {
                ["price60"] = price60,
                ["price90"] = price90,
                ["price120"] = price120,
                ["startDate"] = (_startDate.Date ?? IsraelTime.Today).ToString("yyyy-MM-dd")
            });

            // אובייקט ולא מחרוזת בודדת (השרת קורא Settings/Online/Link)
            var linkNode = FirebaseService.Db.Child("Settings").Child("Online");
            if (onlineLink.Length > 0) await linkNode.PutAsync(new Dictionary<string, string> { ["Link"] = onlineLink });
            else await linkNode.DeleteAsync();
            rules.OnlineEnabled = onlineLink.Length > 0;

            ScheduleRules.Current = rules;
            busy.Dispose();
            await _popups.ShowAlert("נשמר", "ההגדרות נשמרו. אצל התלמידים השינוי ייכנס לתוקף תוך דקה.", "סגירה");
            // בטאב "הגדרות" זה המסך הראשון - אין לאן לחזור
            if (Navigation.NavigationStack.Count > 1) await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            AppLog.Error("SettingsPage.Save", ex);
            busy.Dispose();
            await _popups.ShowAlert("ההגדרות לא נשמרו", "נסה שוב.", "סגירה");
        }
        finally
        {
            busy.Dispose(); // (בטוח לקרוא שוב)
        }
    }
}
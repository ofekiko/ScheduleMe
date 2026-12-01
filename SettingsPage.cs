using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// הגדרות של המורה: חוקי היומן (/Settings/Rules) ומחירים (/Settings/Payments).
/// השרת קורא את החוקים מכאן ובודק כל ערך; שינוי נכנס לתוקף תוך דקה לכל היותר.
/// </summary>
public class SettingsPage : ContentPage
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
    private readonly Entry _price120 = Number("מחיר לשעתיים (ריק = פי 2)");
    private readonly Picker _noteMonths = new() { Title = "חודשים", ItemsSource = NoteMonthsOptions };
    private readonly Picker _attachmentMonths = new() { Title = "חודשים", ItemsSource = AttachmentMonthsOptions };
    private readonly Entry _onlineLink = new()
    {
        Placeholder = "https://meet.google.com/... או https://zoom.us/j/...",
        Keyboard = Keyboard.Url,
        TextColor = Color.FromArgb("#111827"),
        PlaceholderColor = Color.FromArgb("#9CA3AF")
    };
    private readonly DatePicker _startDate = new() { Format = "dd/MM/yyyy", TextColor = Color.FromArgb("#111827") };

    public SettingsPage()
    {
        Title = "הגדרות";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Surface;

        var form = new VerticalStackLayout
        {
            Padding = 25,
            Spacing = 10,
            Children =
            {
                Header("📅 היומן"),
                Field("הפסקה אחרי כל שיעור (דקות)", _breakPicker,
                      "0 = שיעורים צמודים: אחרי שיעור ב-16:00 אפשר לקבוע ב-17:00."),
                Field("שעת השיעור הראשון", _dayStart),
                Field("שעה אחרונה להתחלת שיעור", _lastStart),
                Field("בשישי - שעת סיום (כולל ההפסקה)", _fridayEnd),
                Field("תלמידים יכולים לבטל עד כמה שעות לפני השיעור", _cancelHours),
                Field("כמה ימים מראש אפשר לקבוע", _maxDaysAhead),
                Field("לפחות כמה דקות מראש אפשר לקבוע", _minMinutesAhead),

                Header("💰 מחירים"),
                Field("מחיר לשיעור של שעה (₪)", _price60),
                Field("מחיר לשיעור של שעתיים (₪)", _price120),
                Field("לעקוב אחרי תשלומים מתאריך", _startDate,
                      "שיעורים לפני התאריך הזה לא ייחשבו כחוב."),

                Header("💻 שיעורים אונליין"),
                Field("הקישור הקבוע לשיעורים אונליין (זום / מיט)", _onlineLink,
                      "כשיש קישור, תלמידים יכולים לבחור שיעור אונליין. ריק = רק שיעורים פרונטליים."),

                Header("🗂️ שמירת סיכומים וקבצים"),
                Field("למחוק סיכומי שיעור (וקבצים שלהם) אחרי כמה חודשים", _noteMonths,
                      "נמחקים אוטומטית, לפי תאריך השיעור. תשלומים לא נמחקים."),
                Field("למחוק קבצים שתלמידים צירפו לשיעור אחרי כמה חודשים", _attachmentMonths),

                new Button
                {
                    Text = "שמור הגדרות",
                    BackgroundColor = Theme.Primary,
                    TextColor = Theme.OnPrimary,
                    CornerRadius = 12,
                    FontAttributes = FontAttributes.Bold,
                    HeightRequest = 50,
                    Margin = new Thickness(0, 20, 0, 0),
                    Command = new Command(async () => await Save())
                },

                // התנתקות (במקום התפריט שהיה ביומן)
                new Button
                {
                    Text = "התנתקות",
                    BackgroundColor = Theme.ButtonBg,
                    TextColor = Theme.Danger,
                    CornerRadius = 12,
                    HeightRequest = 50,
                    Margin = new Thickness(0, 4, 0, 10),
                    Command = new Command(async () =>
                    {
                        if (!await _popups.ShowConfirm("התנתקות", "להתנתק ממערכת הניהול?", "כן, התנתק", "ביטול")) return;
                        FirebaseService.SignOut();
                        Application.Current!.Windows[0].Page = new NavigationPage(new LoginPage());
                    })
                }
            }
        };

        Content = new Grid { Children = { new ScrollView { Content = form }, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private static Entry Number(string placeholder) => new()
    {
        Placeholder = placeholder,
        Keyboard = Keyboard.Numeric,
        TextColor = Color.FromArgb("#111827"),
        PlaceholderColor = Color.FromArgb("#9CA3AF")
    };

    private static TimePicker Time() => new() { Format = "HH:mm", TextColor = Color.FromArgb("#111827") };

    private static Label Header(string text) => new()
    {
        Text = text,
        FontSize = 20,
        FontAttributes = FontAttributes.Bold,
        TextColor = Color.FromArgb("#111827"),
        Margin = new Thickness(0, 15, 0, 0)
    };

    private static View Field(string label, View input, string? hint = null)
    {
        var stack = new VerticalStackLayout
        {
            Spacing = 2,
            Children = { new Label { Text = label, FontSize = 15, TextColor = Color.FromArgb("#111827") }, input }
        };
        if (hint != null) stack.Children.Add(new Label { Text = hint, FontSize = 12, TextColor = Color.FromArgb("#6B7280") });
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
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לטעון את המחירים.", "סגור");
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

        decimal price60 = 0, price120 = 0;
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
            await _popups.ShowAlert("שגיאה", error, "הבנתי");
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
                ["price120"] = price120,
                ["startDate"] = (_startDate.Date ?? IsraelTime.Today).ToString("yyyy-MM-dd")
            });

            // אובייקט ולא מחרוזת בודדת (השרת קורא Settings/Online/Link)
            var linkNode = FirebaseService.Db.Child("Settings").Child("Online");
            if (onlineLink.Length > 0) await linkNode.PutAsync(new Dictionary<string, string> { ["Link"] = onlineLink });
            else await linkNode.DeleteAsync();
            rules.OnlineEnabled = onlineLink.Length > 0;

            ScheduleRules.Current = rules;
            await _popups.ShowAlert("נשמר", "ההגדרות נשמרו. אצל התלמידים השינוי ייכנס לתוקף תוך דקה.", "סגור");
            // בטאב "הגדרות" זה המסך הראשון - אין לאן לחזור
            if (Navigation.NavigationStack.Count > 1) await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            AppLog.Error("SettingsPage.Save", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לשמור את ההגדרות.", "סגור");
        }
    }
}

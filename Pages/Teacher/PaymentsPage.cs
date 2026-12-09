using System.Globalization;
using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// תשלומים (מורה בלבד): כל שיעור שהתקיים, כמה עולה, האם שולם והאם הוצאה עליו קבלה.
/// שתי תצוגות: "חודש" (כל השיעורים בחודש + סיכום) ו"חובות" (מי חייב כמה, מתחילת המעקב).
/// הרשימה מגיעה מהשרת (adminPayments); הסימונים נשמרים ישירות ב-/Payments/{key}.
/// </summary>
public partial class PaymentsPage : ContentPage
{
    private static readonly CultureInfo Hebrew = new("he-IL");
    private static Color Purple => Theme.Primary;

    private readonly PopupHost _popups = new();
    private readonly Label _title = new() { FontSize = 18, FontAttributes = FontAttributes.None, TextColor = Theme.Text, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    private readonly Button _prev = NavButton("›");
    private readonly Button _next = NavButton("‹");
    private readonly Button _monthTab = TabButton("חודש");
    private readonly Button _yearTab = TabButton("שנה");
    private readonly Button _debtsTab = TabButton("חובות");
    private readonly VerticalStackLayout _summary = new() { Spacing = 8 };
    private readonly VerticalStackLayout _list = new() { Spacing = 8 };

    private enum Mode { Month, Year, Debts }

    private DateTime _month = new(IsraelTime.Today.Year, IsraelTime.Today.Month, 1);
    private int _year = IsraelTime.Today.Year;
    private Mode _mode = Mode.Month;
    private bool _debtsMode => _mode == Mode.Debts;
    private List<PaymentRow> _rows = new();
    private List<ArchiveMonth> _archive = new();
    private YearEarnings? _yearData;
    private PaymentSettings _settings = new();

    public PaymentsPage()
    {
        Title = "תשלומים";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        NavigationPage.SetHasNavigationBar(this, false);

        _prev.Clicked += async (s, e) => { if (_mode == Mode.Year) _year--; else _month = _month.AddMonths(-1); await Reload(); };
        _next.Clicked += async (s, e) => { if (_mode == Mode.Year) _year++; else _month = _month.AddMonths(1); await Reload(); };
        _monthTab.Clicked += async (s, e) => { _mode = Mode.Month; await Reload(); };
        _yearTab.Clicked += async (s, e) => { _mode = Mode.Year; await Reload(); };
        _debtsTab.Clicked += async (s, e) => { _mode = Mode.Debts; await Reload(); };

        // מתג חודש / שנה / חובות (שלושה חלקים בתוך מסגרת אחת)
        var tabsGrid = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 4 };
        tabsGrid.Add(_monthTab, 0);
        tabsGrid.Add(_yearTab, 1);
        tabsGrid.Add(_debtsTab, 2);
        var tabs = new Border
        {
            BackgroundColor = Theme.TakenBg,
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Padding = 4,
            Content = tabsGrid
        };

        var nav = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, Margin = new Thickness(0, 10, 0, 0) };
        nav.Add(_prev, 0);
        nav.Add(_title, 1);
        nav.Add(_next, 2);

        var header = new VerticalStackLayout
        {
            BackgroundColor = Colors.Transparent,
            Padding = new Thickness(16, 14, 16, 12),
            Children = { tabs, nav }
        };

        // הסרגל העליון: ☰ (תפריט הצד של המורה) והכותרת
        var page = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star) } };
        // סיכום חודשי (של החודש שמוצג)
        var summary = Theme.BarTile("insights").OnTap(() => _ = Navigation.PushAsync(new MonthlySummaryPage(_month)));
        page.Add(Theme.FloatingBar(TeacherMenu.Burger(this), "תשלומים", summary), 0, 0);
        page.Add(header, 0, 1);
        page.Add(new BoxView { HeightRequest = 1, Color = Theme.Line }, 0, 2);
        page.Add(new ScrollView { Content = new VerticalStackLayout { Padding = new Thickness(16, 14, 16, 24), Spacing = 10, Children = { _summary, _list } } }, 0, 3);

        Content = new Grid { Children = { page, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Reload();
    }

    // חודש קודם / הבא: בעברית "קודם" בצד ימין
    private static Button NavButton(string text) => new()
    {
        Text = text, FontSize = 22, BackgroundColor = Theme.ButtonBg, TextColor = Theme.ButtonText,
        CornerRadius = 18, WidthRequest = 40, HeightRequest = 40, Padding = 0
    };
    private static Button TabButton(string text) => new() { Text = text, CornerRadius = 10, FontSize = Theme.FontSmall, FontAttributes = FontAttributes.None, HeightRequest = 38, BorderWidth = 0 };

    private static string Money(decimal amount) => $"₪{amount:#,0.##}";
    private static string ShortDate(string date) => DateTime.Parse(date).ToString("dd/MM");

    private void UpdateHeader()
    {
        // החלק הנבחר: לבן עם טקסט כהה; השני: שקוף עם טקסט אפור
        foreach (var (tab, mode) in new[] { (_monthTab, Mode.Month), (_yearTab, Mode.Year), (_debtsTab, Mode.Debts) })
        {
            tab.BackgroundColor = _mode == mode ? Theme.Surface : Colors.Transparent;
            tab.TextColor = _mode == mode ? Theme.Text : Theme.TextMuted;
        }

        _prev.IsVisible = _next.IsVisible = !_debtsMode;
        _next.IsEnabled = _mode == Mode.Year
            ? _year < IsraelTime.Today.Year
            : _month < new DateTime(IsraelTime.Today.Year, IsraelTime.Today.Month, 1);
        _next.Opacity = _next.IsEnabled ? 1 : 0.4;
        _prev.IsEnabled = _mode != Mode.Year || _year > 2020;
        _prev.Opacity = _prev.IsEnabled ? 1 : 0.4;
        _title.Text = _mode switch
        {
            Mode.Debts => "מי חייב כמה",
            Mode.Year => _year.ToString(),
            _ => _month.ToString("MMMM yyyy", Hebrew)
        };
    }

    private async Task Reload()
    {
        UpdateHeader();
        _summary.Children.Clear();
        _list.Children.Clear();
        _list.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 40, 0, 0) });

        try
        {
            if (_mode == Mode.Year)
            {
                _yearData = await CloudFunctions.AdminEarnings(_year);
                Render();
                return;
            }

            DateTime from, to;
            if (_debtsMode)
            {
                // החובות: מתחילת המעקב (בהגדרות), ואם לא הוגדר - שלושה חודשים אחורה
                var settings = await FirebaseService.Db.Child("Settings").Child("Payments").OnceSingleAsync<PaymentSettings>();
                from = DateTime.TryParse(settings?.StartDate, out var start) ? start : IsraelTime.Today.AddMonths(-3);
                to = IsraelTime.Today;
            }
            else
            {
                from = _month;
                to = _month.AddMonths(1).AddDays(-1);
            }

            var paymentsTask = CloudFunctions.AdminPayments(from, to);
            if (_debtsMode) await LoadPhones(); // לתזכורות בווטסאפ
            var result = await paymentsTask;
            _rows = result.Rows;
            _archive = result.Archive ?? new();
            _settings = result.Settings;
        }
        catch (Exception ex)
        {
            AppLog.Error("PaymentsPage.Reload", ex);
            _list.Children.Clear();
            await _popups.ShowAlert("התשלומים לא נטענו", ex is CloudFunctionException ? ex.Message : "נסה שוב.", "סגירה");
            return;
        }

        Render();
    }

    private void Render()
    {
        _summary.Children.Clear();
        _list.Children.Clear();

        if (_mode == Mode.Year)
        {
            RenderYear();
            return;
        }

        if (_settings.Price60 <= 0)
        {
            _summary.Children.Add(SummaryLine("עדיין לא הוגדר מחיר לשיעור. אפשר להגדיר במסך ההגדרות.", bold: true));
        }

        if (_debtsMode) RenderDebts();
        else RenderMonth();
    }

    // ---------------- תצוגת שנה ----------------

    private void RenderYear()
    {
        var y = _yearData;
        if (y == null) return;

        _summary.Children.Add(Metrics(
            ("התקבל השנה", Money(y.Received), Theme.Success),
            ("שיעורים", $"{y.Lessons} · {y.Minutes / 60.0:0.#} שעות", Theme.Text),
            ("ממוצע לחודש", Money(y.MonthlyAverage), Theme.Text),
            ("עוד לא שולם", Money(y.Unpaid), y.Unpaid > 0 ? Theme.Warning : Theme.TextMuted)));

        var months = y.Months.Where(m => m.Lessons > 0).OrderByDescending(m => m.Month).ToList();
        if (months.Count == 0)
        {
            _list.Children.Add(EmptyState("event_note", "אין שיעורים בשנה הזאת."));
            return;
        }

        // לפי חודש: פס לכל חודש (חודש שנשאר ממנו רק סיכום - בכחול בהיר). לחיצה פותחת את החודש.
        decimal max = Math.Max(1, months.Max(m => m.Received));
        var monthRows = new VerticalStackLayout { Spacing = 10, Children = { CardTitle("לפי חודש") } };
        foreach (var m in months)
        {
            var row = new Grid { ColumnDefinitions = { new(new GridLength(72)), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 10 };
            row.Add(new Label { Text = new DateTime(y.Year, m.Month, 1).ToString("MMMM", Hebrew), FontSize = Theme.FontSmall, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center }, 0, 0);
            row.Add(Bar((double)(m.Received / max), m.Archived ? Theme.SoftBorder : Theme.Primary), 1, 0);
            row.Add(new Label { Text = Money(m.Received), FontSize = Theme.FontSmall, TextColor = m.Archived ? Theme.TextMuted : Theme.Text, VerticalOptions = LayoutOptions.Center, MinimumWidthRequest = 64 }, 2, 0);
            int month = m.Month;
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (s, e) => { _month = new DateTime(y.Year, month, 1); _mode = Mode.Month; await Reload(); };
            row.GestureRecognizers.Add(tap);
            monthRows.Children.Add(row);
        }
        if (months.Any(m => m.Archived))
            monthRows.Children.Add(new Label { Text = "בכחול בהיר: חודשים שהשיעורים שלהם נמחקו ונשאר רק הסיכום.", FontSize = Theme.FontCaption, TextColor = Theme.TextFaint });
        _list.Children.Add(Theme.Card(monthRows, new Thickness(14, 12)));

        if (y.Students.Count > 0)
            _list.Children.Add(StudentsCard(y.Students, showLessons: false));
    }

    private static Label CardTitle(string text) =>
        new() { Text = text, FontSize = Theme.FontBody, FontAttributes = FontAttributes.None, TextColor = Theme.Text };

    /// <summary>פס אופקי ברוחב יחסי (0 עד 1), מתחיל מימין.</summary>
    private static View Bar(double fraction, Color color)
    {
        fraction = Math.Clamp(fraction, 0.02, 1);
        var grid = new Grid { ColumnDefinitions = { new(new GridLength(fraction, GridUnitType.Star)), new(new GridLength(1 - fraction + 0.0001, GridUnitType.Star)) }, VerticalOptions = LayoutOptions.Center };
        grid.Add(new Border
        {
            BackgroundColor = color,
            StrokeThickness = 0,
            HeightRequest = 10,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 5 }
        }, 0, 0);
        return grid;
    }

    /// <summary>כרטיס "לפי תלמיד": שם, (מספר שיעורים), כמה התקבל.</summary>
    private static View StudentsCard(IEnumerable<EarningsStudent> students, bool showLessons)
    {
        var lines = new VerticalStackLayout { Spacing = 8, Children = { CardTitle("לפי תלמיד") } };
        foreach (var st in students)
        {
            var row = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) }, ColumnSpacing = 12 };
            row.Add(new Label { Text = st.Name, FontSize = Theme.FontSmall, TextColor = Theme.Text, LineBreakMode = LineBreakMode.TailTruncation }, 0, 0);
            if (showLessons)
                row.Add(new Label { Text = st.Lessons == 1 ? "שיעור 1" : $"{st.Lessons} שיעורים", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted }, 1, 0);
            row.Add(new Label { Text = Money(st.Received), FontSize = Theme.FontSmall, TextColor = Theme.Text, FontAttributes = FontAttributes.None }, 2, 0);
            lines.Children.Add(row);
        }
        return Theme.Card(lines, new Thickness(14, 12));
    }

    private static Label SummaryLine(string text, bool bold = false) =>
        new() { Text = text, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, FontAttributes = bold ? FontAttributes.None : FontAttributes.None, Margin = new Thickness(2, 2) };

    /// <summary>אריחי מספרים (2 בשורה): תווית קטנה ומספר גדול.</summary>
    private static View Metrics(params (string Label, string Value, Color Color)[] items)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10, RowSpacing = 10 };
        for (int i = 0; i < items.Length; i++)
        {
            if (i % 2 == 0) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var (label, value, color) = items[i];
            var tile = Theme.Card(new VerticalStackLayout
            {
                Spacing = 2,
                Children =
                {
                    new Label { Text = label, FontSize = Theme.FontCaption, TextColor = Theme.TextMuted },
                    new Label { Text = value, FontSize = 22, FontAttributes = FontAttributes.None, TextColor = color }
                }
            }, new Thickness(14, 10));
            grid.Add(tile, i % 2, i / 2);
        }
        return grid;
    }

    private static View EmptyState(string icon, string text) => new VerticalStackLayout
    {
        Spacing = 8,
        Margin = new Thickness(0, 30, 0, 0),
        Children =
        {
            Theme.Icon(icon, Theme.TextFaint, 40),
            new Label { Text = text, FontSize = Theme.FontBody, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center }
        }
    };

    // ---------------- תצוגת חודש ----------------

    private void RenderMonth()
    {
        // חודש שחלק מהשיעורים שלו נמחקו (אחרי 3 חודשים): הסיכום שלהם נשמר בארכיון
        var archived = _archive.FirstOrDefault(a => a.Month == _month.ToString("yyyy-MM"));
        decimal archivedPaid = archived?.Received ?? 0;
        int archivedLessons = archived?.Lessons ?? 0;

        decimal total = _rows.Sum(r => r.Price) + archivedPaid;
        decimal paid = _rows.Where(r => r.Paid).Sum(r => r.Price) + archivedPaid;
        int noReceipt = _rows.Count(r => r.Paid && !r.Receipt);
        double hours = (_rows.Sum(r => r.DurationMinutes) + (archived?.Minutes ?? 0)) / 60.0;

        if (archived != null && _rows.Count == 0)
        {
            // כל החודש בארכיון: רק מה שהתקבל וכמה שיעורים
            _summary.Children.Add(Metrics(
                ("התקבל", Money(paid), Theme.Success),
                ("שיעורים", $"{archivedLessons} · {hours:0.#} שעות", Theme.Text)));
        }
        else
        {
            _summary.Children.Add(Metrics(
                ("הכנסה", Money(total), Theme.Text),
                ("שיעורים", $"{_rows.Count + archivedLessons} · {hours:0.#} שעות", Theme.Text),
                ("שולם", Money(paid), Theme.Success),
                ("לא שולם", Money(total - paid), total - paid > 0 ? Theme.Warning : Theme.TextMuted)));
            _summary.Children.Add(SummaryLine(noReceipt == 0 ? "על כל מה ששולם הוצאה קבלה." : $"שולם בלי קבלה: {noReceipt} שיעורים."));
        }

        if (archived != null)
        {
            var note = Theme.Banner("inventory_2", _rows.Count == 0 ? "השיעורים של החודש הזה נמחקו אחרי 3 חודשים. נשאר רק הסיכום של מה שהתקבל." : "חלק מהשיעורים של החודש הזה נמחקו אחרי 3 חודשים. הסיכום שלהם נשמר ונכלל במספרים למעלה.", Theme.PrimarySoft, Theme.PrimaryText);
            note.Margin = 0;
            _summary.Children.Add(note);
            if (archived.Students.Count > 0) _summary.Children.Add(StudentsCard(archived.Students, showLessons: true));
            if (_rows.Any(r => !r.Paid))
            {
                var left = Theme.Banner("schedule", "שיעור שעוד לא שולם נשאר ברשימה עד שישולם.", Theme.WarningSoft, Theme.Warning);
                left.Margin = 0;
                _summary.Children.Add(left);
            }
        }

        if (_rows.Count == 0)
        {
            if (archived != null) return;
            _list.Children.Add(EmptyState("event_note", "אין שיעורים בחודש הזה."));
            return;
        }

        foreach (var row in _rows.OrderByDescending(r => r.Date + r.Start))
        {
            _list.Children.Add(RowCard(row));
        }
    }

    private View RowCard(PaymentRow row)
    {
        string who = row.ParentName != null ? $"{row.StudentName} ({row.ParentName})" : row.StudentName;

        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        header.Add(new Label { Text = who, FontAttributes = FontAttributes.None, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.TailTruncation }, 0, 0);
        header.Add(new Label { Text = Money(row.Price), FontAttributes = FontAttributes.None, FontSize = Theme.FontBody, TextColor = Theme.Text }, 1, 0);

        var chips = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        chips.Children.Add(row.Paid
            ? Chip("check_circle", "שולם", Theme.SuccessSoft, Theme.Success)
            : Chip("schedule", "לא שולם", Theme.WarningSoft, Theme.Warning));
        chips.Children.Add(row.Receipt
            ? Chip("receipt_long", "קבלה", Theme.PrimarySoft, Theme.PrimaryText)
            : Chip("receipt_long", "בלי קבלה", Theme.TakenBg, Theme.TextMuted));
        if (row.CustomPrice) chips.Children.Add(Chip("sell", "מחיר מיוחד", Theme.TakenBg, Theme.TextMuted));

        var card = Theme.Card(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                header,
                new Label { Text = $"{DateTime.Parse(row.Date).ToString("ddd d/M", Hebrew)} · {row.Start} · {row.Subject} · {row.DurationMinutes} דק'", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted },
                chips
            }
        }, new Thickness(14, 12));
        card.OnTap(async () => await RowActions(row));
        return card;
    }

    /// <summary>תגית סטטוס קטנה: אייקון + טקסט על רקע צבעוני.</summary>
    private static View Chip(string icon, string text, Color background, Color foreground) => new Border
    {
        BackgroundColor = background,
        StrokeThickness = 0,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
        Padding = new Thickness(8, 3),
        Margin = new Thickness(0, 0, 6, 4),
        Content = new HorizontalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Icon(icon, foreground, 14),
                new Label { Text = text, FontSize = 12, TextColor = foreground, VerticalOptions = LayoutOptions.Center }
            }
        }
    };

    private async Task RowActions(PaymentRow row)
    {
        string paidAction = row.Paid ? "↩️ סמן כלא שולם" : "✅ סמן כשולם";
        string receiptAction = row.Receipt ? "❌ סמן שלא הוצאה קבלה" : "🧾 סמן שהוצאתי קבלה";
        const string priceAction = "✏️ שינוי מחיר לשיעור הזה";
        string specialAction = $"💲 מחיר קבוע ל{row.PayerName}";

        var actions = new List<string> { paidAction, receiptAction, priceAction };
        if (row.StudentUid != null) actions.Add(specialAction);

        string? choice = await _popups.ShowActionSheet($"{ShortDate(row.Date)} {row.Start} · {row.StudentName} · {Money(row.Price)}", "סגירה", null, actions.ToArray());
        if (choice == null) return;

        // מסך טעינה עד שהשמירה והרשימה המעודכנת מסתיימות (חלון הקלדת מחיר מופיע מעליו)
        using var busy = _popups.Busy("שומר...");
        try
        {
            if (choice == paidAction)
            {
                if (row.Paid)
                {
                    await SavePayment(row.Key, new Dictionary<string, object?> { ["Paid"] = false });
                    await FirebaseService.Db.Child("Payments").Child(row.Key).Child("PaidDate").DeleteAsync();
                }
                else
                {
                    await SavePayment(row.Key, new Dictionary<string, object?> { ["Paid"] = true, ["PaidDate"] = IsraelTime.Today.ToString("yyyy-MM-dd") });
                }
            }
            else if (choice == receiptAction)
            {
                await SavePayment(row.Key, new Dictionary<string, object?> { ["Receipt"] = !row.Receipt });
            }
            else if (choice == priceAction)
            {
                string? input = await _popups.ShowPrompt("מחיר לשיעור הזה", "כמה עלה השיעור? (השאר ריק כדי לחזור למחיר הרגיל)", "שמירה", "ביטול", row.CustomPrice ? row.Price.ToString("0.##") : "");
                if (input == null) return;
                if (string.IsNullOrWhiteSpace(input))
                {
                    await FirebaseService.Db.Child("Payments").Child(row.Key).Child("Price").DeleteAsync();
                }
                else if (decimal.TryParse(input.Trim(), out var price) && price >= 0)
                {
                    await SavePayment(row.Key, new Dictionary<string, object?> { ["Price"] = price });
                }
                else
                {
                    await _popups.ShowAlert("המחיר לא תקין", "צריך לכתוב מספר.", "הבנתי");
                    return;
                }
            }
            else if (choice == specialAction)
            {
                string? input = await _popups.ShowPrompt($"מחיר קבוע ל{row.PayerName}",
                    "מחיר לשעה לכל השיעורים של החשבון הזה (גם לשיעורים שכבר היו, אם לא שיניתם להם מחיר). השאר ריק כדי לחזור למחיר הרגיל.",
                    "שמירה", "ביטול");
                if (input == null) return;
                var node = FirebaseService.Db.Child("Settings").Child("Payments").Child("StudentPrices").Child(row.StudentUid!);
                if (string.IsNullOrWhiteSpace(input)) await node.DeleteAsync();
                else if (decimal.TryParse(input.Trim(), out var perHour) && perHour > 0) await node.PutAsync(perHour);
                else
                {
                    await _popups.ShowAlert("המחיר לא תקין", "צריך לכתוב מספר.", "הבנתי");
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("PaymentsPage.RowActions", ex);
            await _popups.ShowAlert("לא נשמר", "נסה שוב.", "סגירה");
            return;
        }

        await Reload();
    }

    private static Task SavePayment(string key, Dictionary<string, object?> fields) =>
        FirebaseService.Db.Child("Payments").Child(key).PatchAsync(fields);

    // ---------------- תצוגת חובות ----------------

    private void RenderDebts()
    {
        var byPayer = _rows
            .GroupBy(r => r.StudentEmail.ToLowerInvariant())
            .Select(g => new
            {
                Rows = g.ToList(),
                Name = g.First().PayerName,
                Email = g.Key,
                Uid = g.First().StudentUid,
                Unpaid = g.Where(r => !r.Paid).ToList(),
                NoReceipt = g.Where(r => r.Paid && !r.Receipt).ToList()
            })
            .Where(p => p.Unpaid.Count > 0 || p.NoReceipt.Count > 0)
            .OrderByDescending(p => p.Unpaid.Sum(r => r.Price))
            .ToList();

        decimal totalDebt = byPayer.Sum(p => p.Unpaid.Sum(r => r.Price));
        _summary.Children.Add(Metrics(
            ("סה\"כ חובות", Money(totalDebt), totalDebt > 0 ? Theme.Warning : Theme.Success),
            ("שולם בלי קבלה", $"{byPayer.Sum(p => p.NoReceipt.Count)} שיעורים", Theme.PrimaryText)));
        if (!string.IsNullOrEmpty(_settings.StartDate))
            _summary.Children.Add(SummaryLine($"מתאריך {DateTime.Parse(_settings.StartDate):dd/MM/yyyy} (אפשר לשנות בהגדרות)"));

        if (byPayer.Count == 0)
        {
            _list.Children.Add(EmptyState("check_circle", "אין חובות ואין קבלות שחסרות"));
            return;
        }

        foreach (var payer in byPayer)
        {
            decimal owes = payer.Unpaid.Sum(r => r.Price);
            var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
            header.Add(new Label { Text = payer.Name, FontAttributes = FontAttributes.None, FontSize = Theme.FontBody, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center }, 0, 0);
            header.Add(new Label { Text = owes > 0 ? Money(owes) : "שולם", FontAttributes = FontAttributes.None, FontSize = 18, TextColor = owes > 0 ? Theme.Warning : Theme.Success }, 1, 0);
            // החלק העליון (שם, סכום, תגיות) פותח את הפעולות; כפתור הווטסאפ מתחתיו - נפרד, כדי שלחיצה לא תפעיל את שניהם
            var top = new VerticalStackLayout { Spacing = 6, BackgroundColor = Colors.Transparent, Children = { header } };
            var chips = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
            if (payer.Unpaid.Count > 0) chips.Children.Add(Chip("schedule", $"{payer.Unpaid.Count} שיעורים לא שולמו", Theme.WarningSoft, Theme.Warning));
            if (payer.NoReceipt.Count > 0) chips.Children.Add(Chip("receipt_long", $"{payer.NoReceipt.Count} בלי קבלה ({Money(payer.NoReceipt.Sum(r => r.Price))})", Theme.PrimarySoft, Theme.PrimaryText));
            top.Children.Add(chips);
            var lines = new VerticalStackLayout { Spacing = 6, Children = { top } };
            if (payer.Unpaid.Count > 0) lines.Children.Add(WhatsAppButton(payer.Name, payer.Email, payer.Uid, payer.Unpaid));

            var card = Theme.Card(lines, new Thickness(14, 12));
            var tap = new TapGestureRecognizer();
            var unpaid = payer.Unpaid;
            var noReceipt = payer.NoReceipt;
            string name = payer.Name;
            string email = payer.Email;
            string? uid = payer.Uid;
            tap.Tapped += async (s, e) => await PayerActions(name, email, uid, unpaid, noReceipt);
            top.GestureRecognizers.Add(tap);
            _list.Children.Add(card);
        }
    }

    private async Task PayerActions(string name, string email, string? uid, List<PaymentRow> unpaid, List<PaymentRow> noReceipt)
    {
        const string remind = "💬 תזכורת בווטסאפ";
        string payAll = $"✅ {name} שילם/ה את כל החוב ({Money(unpaid.Sum(r => r.Price))})";
        string receiptAll = $"🧾 הוצאתי קבלה על כל מה ששולם ({noReceipt.Count})";
        const string show = "📋 הצג את השיעורים";

        var actions = new List<string>();
        if (unpaid.Count > 0) actions.Add(payAll);
        if (unpaid.Count > 0) actions.Add(remind);
        if (noReceipt.Count > 0) actions.Add(receiptAll);
        actions.Add(show);

        string? choice = await _popups.ShowActionSheet(name, "סגירה", null, actions.ToArray());
        if (choice == null) return;

        if (choice == remind)
        {
            await SendDebtReminder(name, email, uid, unpaid);
            return;
        }

        if (choice == show)
        {
            var lines = unpaid.OrderBy(r => r.Date + r.Start)
                .Select(r => $"{ShortDate(r.Date)} {r.Start} · {r.StudentName} · {Money(r.Price)} (לא שולם)")
                .Concat(noReceipt.OrderBy(r => r.Date + r.Start).Select(r => $"{ShortDate(r.Date)} {r.Start} · {r.StudentName} · {Money(r.Price)} (שולם, בלי קבלה)"));
            await _popups.ShowAlert(name, string.Join("\n", lines), "סגירה");
            return;
        }

        bool payment = choice == payAll;
        string confirmText = payment
            ? $"לסמן {unpaid.Count} שיעורים של {name} כשולמו?"
            : $"לסמן שהוצאה קבלה על {noReceipt.Count} שיעורים של {name}?";
        if (!await _popups.ShowConfirm("אישור", confirmText, "כן", "ביטול")) return;

        // עדכון אחד לכל השורות (נתיבים מרובים תחת /Payments)
        var update = new Dictionary<string, object>();
        string today = IsraelTime.Today.ToString("yyyy-MM-dd");
        foreach (var row in payment ? unpaid : noReceipt)
        {
            if (payment)
            {
                update[$"{row.Key}/Paid"] = true;
                update[$"{row.Key}/PaidDate"] = today;
            }
            else
            {
                update[$"{row.Key}/Receipt"] = true;
            }
        }

        using var busy = _popups.Busy("שומר...");
        try
        {
            await FirebaseService.Db.Child("Payments").PatchAsync(update);
        }
        catch (Exception ex)
        {
            AppLog.Error("PaymentsPage.PayerActions", ex);
            await _popups.ShowAlert("לא נשמר", "נסה שוב.", "סגירה");
            return;
        }
        await Reload();
    }
}
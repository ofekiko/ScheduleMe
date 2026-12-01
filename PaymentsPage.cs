using System.Globalization;
using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// תשלומים (מורה בלבד): כל שיעור שהתקיים, כמה עולה, האם שולם והאם הוצאה עליו קבלה.
/// שתי תצוגות: "חודש" (כל השיעורים בחודש + סיכום) ו"חובות" (מי חייב כמה, מתחילת המעקב).
/// הרשימה מגיעה מהשרת (adminPayments); הסימונים נשמרים ישירות ב-/Payments/{key}.
/// </summary>
public class PaymentsPage : ContentPage
{
    private static readonly CultureInfo Hebrew = new("he-IL");
    private static readonly Color Purple = Color.FromArgb("#2563EB");

    private readonly PopupHost _popups = new();
    private readonly Label _title = new() { FontSize = 16, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#111827"), HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    private readonly Button _prev = NavButton("< קודם");
    private readonly Button _next = NavButton("הבא >");
    private readonly Button _monthTab = TabButton("חודש");
    private readonly Button _debtsTab = TabButton("חובות");
    private readonly VerticalStackLayout _summary = new() { Spacing = 4 };
    private readonly VerticalStackLayout _list = new() { Spacing = 8 };

    private DateTime _month = new(IsraelTime.Today.Year, IsraelTime.Today.Month, 1);
    private bool _debtsMode;
    private List<PaymentRow> _rows = new();
    private PaymentSettings _settings = new();

    public PaymentsPage()
    {
        Title = "תשלומים";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Surface;

        _prev.Clicked += async (s, e) => { _month = _month.AddMonths(-1); await Reload(); };
        _next.Clicked += async (s, e) => { _month = _month.AddMonths(1); await Reload(); };
        _monthTab.Clicked += async (s, e) => { _debtsMode = false; await Reload(); };
        _debtsTab.Clicked += async (s, e) => { _debtsMode = true; await Reload(); };

        var tabs = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 8, Padding = new Thickness(15, 10, 15, 0) };
        tabs.Add(_monthTab, 0);
        tabs.Add(_debtsTab, 1);

        var nav = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, Padding = new Thickness(15, 5), BackgroundColor = Color.FromArgb("#EFF6FF") };
        nav.Add(_prev, 0);
        nav.Add(_title, 1);
        nav.Add(_next, 2);

        var summaryCard = new Border
        {
            Stroke = Color.FromArgb("#C7D2FE"),
            BackgroundColor = Color.FromArgb("#EFF6FF"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
            Padding = 12,
            Content = _summary
        };

        var page = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star) } };
        page.Add(tabs, 0, 0);
        page.Add(nav, 0, 1);
        page.Add(new ScrollView { Content = new VerticalStackLayout { Padding = 15, Spacing = 12, Children = { summaryCard, _list } } }, 0, 2);

        Content = new Grid { Children = { page, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Reload();
    }

    private static Button NavButton(string text) => new() { Text = text, FontSize = 14, FontAttributes = FontAttributes.Bold, BackgroundColor = Colors.Transparent, TextColor = Purple, Padding = new Thickness(10, 5) };
    private static Button TabButton(string text) => new() { Text = text, CornerRadius = 18, FontAttributes = FontAttributes.Bold, HeightRequest = 40 };

    private static string Money(decimal amount) => $"₪{amount:#,0.##}";
    private static string ShortDate(string date) => DateTime.Parse(date).ToString("dd/MM");

    private void UpdateHeader()
    {
        _monthTab.BackgroundColor = _debtsMode ? Color.FromArgb("#E5E7EB") : Purple;
        _monthTab.TextColor = _debtsMode ? Colors.Black : Colors.White;
        _debtsTab.BackgroundColor = _debtsMode ? Purple : Color.FromArgb("#E5E7EB");
        _debtsTab.TextColor = _debtsMode ? Colors.White : Colors.Black;

        _prev.IsVisible = _next.IsVisible = !_debtsMode;
        _next.IsEnabled = _month < new DateTime(IsraelTime.Today.Year, IsraelTime.Today.Month, 1);
        _title.Text = _debtsMode ? "מי חייב כמה" : _month.ToString("MMMM yyyy", Hebrew);
    }

    private async Task Reload()
    {
        UpdateHeader();
        _summary.Children.Clear();
        _list.Children.Clear();
        _list.Children.Add(new ActivityIndicator { IsRunning = true, Color = Purple, Margin = new Thickness(0, 40, 0, 0) });

        try
        {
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

            var result = await CloudFunctions.AdminPayments(from, to);
            _rows = result.Rows;
            _settings = result.Settings;
        }
        catch (Exception ex)
        {
            AppLog.Error("PaymentsPage.Reload", ex);
            _list.Children.Clear();
            await _popups.ShowAlert("שגיאה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו לטעון את התשלומים.", "סגור");
            return;
        }

        Render();
    }

    private void Render()
    {
        _summary.Children.Clear();
        _list.Children.Clear();

        if (_settings.Price60 <= 0)
        {
            _summary.Children.Add(SummaryLine("⚠️ עדיין לא הוגדר מחיר לשיעור. אפשר להגדיר בתפריט ← הגדרות.", bold: true));
        }

        if (_debtsMode) RenderDebts();
        else RenderMonth();
    }

    private static Label SummaryLine(string text, bool bold = false) =>
        new() { Text = text, FontSize = 15, TextColor = Color.FromArgb("#1E1B4B"), FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None };

    // ---------------- תצוגת חודש ----------------

    private void RenderMonth()
    {
        decimal total = _rows.Sum(r => r.Price);
        decimal paid = _rows.Where(r => r.Paid).Sum(r => r.Price);
        int noReceipt = _rows.Count(r => r.Paid && !r.Receipt);
        double hours = _rows.Sum(r => r.DurationMinutes) / 60.0;

        _summary.Children.Add(SummaryLine($"{_rows.Count} שיעורים · {hours:0.#} שעות", bold: true));
        _summary.Children.Add(SummaryLine($"הכנסה: {Money(total)}"));
        _summary.Children.Add(SummaryLine($"שולם: {Money(paid)} · לא שולם: {Money(total - paid)}"));
        _summary.Children.Add(SummaryLine(noReceipt == 0 ? "🧾 על כל מה ששולם הוצאה קבלה" : $"🧾 שולם בלי קבלה: {noReceipt} שיעורים"));

        if (_rows.Count == 0)
        {
            _list.Children.Add(new Label { Text = "אין שיעורים בחודש הזה.", HorizontalOptions = LayoutOptions.Center, TextColor = Color.FromArgb("#6B7280"), Margin = new Thickness(0, 30, 0, 0) });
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
        var status = new HorizontalStackLayout
        {
            Spacing = 6,
            Children =
            {
                Chip(row.Paid ? "✅ שולם" : "⏳ לא שולם", row.Paid ? "#DCFCE7" : "#FEF3C7", row.Paid ? "#166534" : "#92400E"),
                Chip(row.Receipt ? "🧾 קבלה" : "בלי קבלה", row.Receipt ? "#EFF6FF" : "#EFF6FF", row.Receipt ? "#1E40AF" : "#6B7280")
            }
        };

        var card = new Border
        {
            Stroke = Color.FromArgb("#E5E7EB"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(12, 10),
            Content = new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    new Label { Text = $"{ShortDate(row.Date)} {row.Start} · {who}", FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#111827") },
                    new Label { Text = $"{row.Subject} · {row.DurationMinutes} דק' · {Money(row.Price)}{(row.CustomPrice ? " (מחיר מיוחד)" : "")}", FontSize = 13, TextColor = Color.FromArgb("#4B5563") },
                    status
                }
            }
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (s, e) => await RowActions(row);
        card.GestureRecognizers.Add(tap);
        return card;
    }

    private static View Chip(string text, string background, string foreground) => new Border
    {
        BackgroundColor = Color.FromArgb(background),
        StrokeThickness = 0,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
        Padding = new Thickness(8, 2),
        Content = new Label { Text = text, FontSize = 12, TextColor = Color.FromArgb(foreground) }
    };

    private async Task RowActions(PaymentRow row)
    {
        string paidAction = row.Paid ? "↩️ סמן כלא שולם" : "✅ סמן כשולם";
        string receiptAction = row.Receipt ? "❌ סמן שלא הוצאה קבלה" : "🧾 סמן שהוצאתי קבלה";
        const string priceAction = "✏️ שינוי מחיר לשיעור הזה";
        string specialAction = $"💲 מחיר קבוע ל{row.PayerName}";

        var actions = new List<string> { paidAction, receiptAction, priceAction };
        if (row.StudentUid != null) actions.Add(specialAction);

        string? choice = await _popups.ShowActionSheet($"{ShortDate(row.Date)} {row.Start} · {row.StudentName} · {Money(row.Price)}", "סגור", null, actions.ToArray());
        if (choice == null) return;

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
                string? input = await _popups.ShowPrompt("מחיר לשיעור הזה", "כמה עלה השיעור? (השאר ריק כדי לחזור למחיר הרגיל)", "שמור", "ביטול", row.CustomPrice ? row.Price.ToString("0.##") : "");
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
                    await _popups.ShowAlert("שגיאה", "המחיר לא תקין.", "הבנתי");
                    return;
                }
            }
            else if (choice == specialAction)
            {
                string? input = await _popups.ShowPrompt($"מחיר קבוע ל{row.PayerName}",
                    "מחיר לשעה לכל השיעורים של החשבון הזה (גם לשיעורים שכבר היו, אם לא שיניתם להם מחיר). השאר ריק כדי לחזור למחיר הרגיל.",
                    "שמור", "ביטול");
                if (input == null) return;
                var node = FirebaseService.Db.Child("Settings").Child("Payments").Child("StudentPrices").Child(row.StudentUid!);
                if (string.IsNullOrWhiteSpace(input)) await node.DeleteAsync();
                else if (decimal.TryParse(input.Trim(), out var perHour) && perHour > 0) await node.PutAsync(perHour);
                else
                {
                    await _popups.ShowAlert("שגיאה", "המחיר לא תקין.", "הבנתי");
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("PaymentsPage.RowActions", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לשמור.", "סגור");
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
                Unpaid = g.Where(r => !r.Paid).ToList(),
                NoReceipt = g.Where(r => r.Paid && !r.Receipt).ToList()
            })
            .Where(p => p.Unpaid.Count > 0 || p.NoReceipt.Count > 0)
            .OrderByDescending(p => p.Unpaid.Sum(r => r.Price))
            .ToList();

        decimal totalDebt = byPayer.Sum(p => p.Unpaid.Sum(r => r.Price));
        _summary.Children.Add(SummaryLine($"סה\"כ חובות: {Money(totalDebt)}", bold: true));
        _summary.Children.Add(SummaryLine($"🧾 שולם בלי קבלה: {byPayer.Sum(p => p.NoReceipt.Count)} שיעורים"));
        if (!string.IsNullOrEmpty(_settings.StartDate))
            _summary.Children.Add(SummaryLine($"מתאריך {DateTime.Parse(_settings.StartDate):dd/MM/yyyy} (אפשר לשנות בהגדרות)"));

        if (byPayer.Count == 0)
        {
            _list.Children.Add(new Label { Text = "אין חובות ואין קבלות שחסרות 🎉", HorizontalOptions = LayoutOptions.Center, TextColor = Color.FromArgb("#6B7280"), Margin = new Thickness(0, 30, 0, 0) });
            return;
        }

        foreach (var payer in byPayer)
        {
            var lines = new VerticalStackLayout
            {
                Spacing = 2,
                Children = { new Label { Text = payer.Name, FontAttributes = FontAttributes.Bold, FontSize = 16, TextColor = Color.FromArgb("#111827") } }
            };
            if (payer.Unpaid.Count > 0)
                lines.Children.Add(new Label { Text = $"חייב/ת {Money(payer.Unpaid.Sum(r => r.Price))} ({payer.Unpaid.Count} שיעורים)", TextColor = Color.FromArgb("#92400E") });
            if (payer.NoReceipt.Count > 0)
                lines.Children.Add(new Label { Text = $"🧾 צריך להוציא קבלה על {payer.NoReceipt.Count} שיעורים ({Money(payer.NoReceipt.Sum(r => r.Price))})", FontSize = 13, TextColor = Color.FromArgb("#1E40AF") });

            var card = new Border
            {
                Stroke = Color.FromArgb("#E5E7EB"),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                Padding = new Thickness(12, 10),
                Content = lines
            };
            var tap = new TapGestureRecognizer();
            var unpaid = payer.Unpaid;
            var noReceipt = payer.NoReceipt;
            string name = payer.Name;
            tap.Tapped += async (s, e) => await PayerActions(name, unpaid, noReceipt);
            card.GestureRecognizers.Add(tap);
            _list.Children.Add(card);
        }
    }

    private async Task PayerActions(string name, List<PaymentRow> unpaid, List<PaymentRow> noReceipt)
    {
        string payAll = $"✅ {name} שילם/ה את כל החוב ({Money(unpaid.Sum(r => r.Price))})";
        string receiptAll = $"🧾 הוצאתי קבלה על כל מה ששולם ({noReceipt.Count})";
        const string show = "📋 הצג את השיעורים";

        var actions = new List<string>();
        if (unpaid.Count > 0) actions.Add(payAll);
        if (noReceipt.Count > 0) actions.Add(receiptAll);
        actions.Add(show);

        string? choice = await _popups.ShowActionSheet(name, "סגור", null, actions.ToArray());
        if (choice == null) return;

        if (choice == show)
        {
            var lines = unpaid.OrderBy(r => r.Date + r.Start)
                .Select(r => $"⏳ {ShortDate(r.Date)} {r.Start} · {r.StudentName} · {Money(r.Price)}")
                .Concat(noReceipt.OrderBy(r => r.Date + r.Start).Select(r => $"🧾 {ShortDate(r.Date)} {r.Start} · {r.StudentName} · {Money(r.Price)} (שולם, בלי קבלה)"));
            await _popups.ShowAlert(name, string.Join("\n", lines), "סגור");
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

        try
        {
            await FirebaseService.Db.Child("Payments").PatchAsync(update);
        }
        catch (Exception ex)
        {
            AppLog.Error("PaymentsPage.PayerActions", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לשמור.", "סגור");
            return;
        }
        await Reload();
    }
}

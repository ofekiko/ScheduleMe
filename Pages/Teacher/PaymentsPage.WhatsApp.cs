using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// תשלומים - תזכורת חוב בווטסאפ: הודעה מוכנה עם השיעורים שלא שולמו והסכום,
/// שהמורה רואה (ויכול לשנות) לפני שהיא נפתחת בווטסאפ. השליחה עצמה - בווטסאפ, בלחיצה של המורה.
/// מתי נשלחה התזכורת האחרונה נשמר רק בטלפון (Preferences), כדי לא לשלוח פעמיים בטעות.
/// </summary>
public partial class PaymentsPage
{
    private static readonly Color WhatsAppGreen = Color.FromArgb("#25D366");
    private static Color WhatsAppSoft => Theme.Dark ? Color.FromRgba(37, 211, 102, 0.14) : Color.FromArgb("#E7F8EE");
    private static Color WhatsAppText => Theme.Dark ? Color.FromArgb("#4ADE80") : Color.FromArgb("#128C4B");
    private const int MaxListedLessons = 8;

    // הטלפון של כל תלמיד (uid -> טלפון), לתזכורות. נטען יחד עם החובות.
    private Dictionary<string, string> _phones = new();

    private async Task LoadPhones()
    {
        try
        {
            var students = await FirebaseService.Db.Child("Students").OnceAsync<StudentModel>();
            _phones = students.Where(s => !string.IsNullOrWhiteSpace(s.Object?.Phone))
                              .ToDictionary(s => s.Key, s => s.Object.Phone);
        }
        catch (Exception ex)
        {
            // בלי הטלפונים התזכורת עדיין עובדת - ווטסאפ פשוט ישאל למי לשלוח
            AppLog.Error("PaymentsPage.LoadPhones", ex);
        }
    }

    private static string ReminderKey(string email) => $"debtReminder:{email.ToLowerInvariant()}";

    /// <summary>"נשלחה תזכורת היום / אתמול / לפני 3 ימים", או null אם לא נשלחה.</summary>
    private static string? LastReminderText(string email)
    {
        long ms = Preferences.Default.Get(ReminderKey(email), 0L);
        if (ms == 0) return null;
        // זמן השליחה בשעון ישראל = עכשיו בישראל פחות כמה זמן עבר מאז
        DateTime sent = IsraelTime.Now - (DateTime.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime);
        int days = (IsraelTime.Today - sent.Date).Days;
        return days <= 0 ? "נשלחה תזכורת היום" : days == 1 ? "נשלחה תזכורת אתמול" : $"נשלחה תזכורת לפני {days} ימים";
    }

    /// <summary>הכפתור הירוק בכרטיס של מי שחייב (+ מתי נשלחה התזכורת האחרונה).</summary>
    private View WhatsAppButton(string name, string email, string? uid, List<PaymentRow> unpaid)
    {
        var button = new Border
        {
            BackgroundColor = WhatsAppSoft, StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(0, 9), Margin = new Thickness(0, 4, 0, 0),
            Content = new HorizontalStackLayout
            {
                Spacing = 6, HorizontalOptions = LayoutOptions.Center,
                Children =
                {
                    Theme.Icon("chat", WhatsAppText, 18),
                    new Label { Text = "תזכורת בווטסאפ", FontSize = Theme.FontSmall, FontAttributes = FontAttributes.None, TextColor = WhatsAppText, VerticalOptions = LayoutOptions.Center }
                }
            }
        };
        button.OnTap(async () => await SendDebtReminder(name, email, uid, unpaid));

        var stack = new VerticalStackLayout { Spacing = 4, Children = { button } };
        if (LastReminderText(email) is string last)
            stack.Children.Add(new Label { Text = last, FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center });
        return stack;
    }

    /// <summary>הטקסט המוכן: שם פרטי, השיעורים (עד 8), הסכום ואיך משלמים.</summary>
    private static string DebtMessage(string name, List<PaymentRow> unpaid)
    {
        string first = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        decimal total = unpaid.Sum(r => r.Price);
        bool family = unpaid.Any(r => r.ParentName != null);
        var lessons = unpaid.OrderBy(r => r.Date + r.Start).ToList();

        var lines = new List<string> { $"היי {first}," };
        lines.Add(lessons.Count == 1
            ? $"רק תזכורת קטנה - יש שיעור אחד שעוד לא שולם, {Money(total)}:"
            : $"רק תזכורת קטנה - יש {lessons.Count} שיעורים שעוד לא שולמו, סה\"כ {Money(total)}:");
        foreach (var r in lessons.Take(MaxListedLessons))
            lines.Add($"• {DateTime.Parse(r.Date).ToString("ddd d/M", Hebrew)} · {r.Start}" + (family ? $" · {r.StudentName}" : ""));
        if (lessons.Count > MaxListedLessons)
            lines.Add($"ועוד {lessons.Count - MaxListedLessons} שיעורים");
        lines.Add("אפשר לשלם בביט, בפייבוקס או במזומן. תודה!");
        lines.Add("אופק");
        return string.Join("\n", lines);
    }

    /// <summary>05X-XXXXXXX -> 9725XXXXXXXX (הפורמט ש-wa.me צריך), או null אם אין מספר תקין.</summary>
    internal static string? WhatsAppNumber(string? phone)
    {
        string digits = new((phone ?? "").Where(char.IsDigit).ToArray());
        if (digits.StartsWith("972") && digits.Length == 12) return digits;
        if (digits.StartsWith("05") && digits.Length == 10) return "972" + digits[1..];
        return null;
    }

    private async Task SendDebtReminder(string name, string email, string? uid, List<PaymentRow> unpaid)
    {
        if (unpaid.Count == 0) return;
        string? phone = uid != null && _phones.TryGetValue(uid, out var p) ? p : null;
        string? number = WhatsAppNumber(phone);

        var editor = new Editor
        {
            Text = DebtMessage(name, unpaid), AutoSize = EditorAutoSizeOption.TextChanges,
            FontSize = Theme.FontSmall, TextColor = Theme.Text, BackgroundColor = Theme.Surface, MaximumHeightRequest = 320
        };
        var content = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                new Label
                {
                    Text = number != null ? $"נפתח בווטסאפ למספר {phone}" : "אין מספר טלפון בפרופיל - ווטסאפ ישאל למי לשלוח",
                    FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center
                },
                new Border
                {
                    Stroke = Theme.Line, StrokeThickness = 1, BackgroundColor = Theme.Surface,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                    Padding = new Thickness(8, 4), Content = editor
                },
                new Label { Text = "אפשר לשנות את הטקסט כאן או בווטסאפ לפני השליחה", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted }
            }
        };

        const string open = "פתיחה בווטסאפ";
        string? action = await _popups.ShowDetailsSheet($"תזכורת ל{name}", content, "ביטול",
            new PopupAction(open, WhatsAppGreen, Colors.White, "chat"));
        if (action != open) return;

        string text = Uri.EscapeDataString(editor.Text ?? "");
        string url = number != null ? $"https://wa.me/{number}?text={text}" : $"https://wa.me/?text={text}";
        try
        {
            await Launcher.Default.OpenAsync(new Uri(url));
            Preferences.Default.Set(ReminderKey(email), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            Render(); // "נשלחה תזכורת היום" מתחת לכפתור
        }
        catch (Exception ex)
        {
            AppLog.Error("PaymentsPage.SendDebtReminder", ex);
            await _popups.ShowAlert("לא הצלחנו לפתוח את ווטסאפ", "בדוק שווטסאפ מותקן בטלפון.", "סגור");
        }
    }
}

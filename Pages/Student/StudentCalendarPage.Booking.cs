using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// קביעת שיעור בשני מסכים:
/// 1. "קביעת שיעור" - בחלון אחד: לאיזה ילד (בחשבון משפחתי), משך, מקצוע, פרונטלי/אונליין. מסומן מראש מה שנבחר בפעם הקודמת.
/// 2. הערות וקבצים ו"קבע את השיעור" ("חזרה" מחזיר למסך 1).
/// אחרי הקביעה - "הוספה ליומן שלי".
/// </summary>
public partial class StudentCalendarPage
{
    internal record BookingChoice(string? KidId, string? KidName, int Duration, string Subject, bool Online, bool Weekly = false);

    internal static readonly string[] Subjects = { "מתמטיקה", "מדעי המחשב" };
    /// <summary>אייקון לכל מקצוע (בכפתורי הבחירה בקביעת שיעור).</summary>
    internal static string SubjectIcon(string subject) => subject == "מדעי המחשב" ? "code" : "functions";

    /// <summary>מה שהתלמיד בחר בקביעה האחרונה (/Students/{uid}/LastBooking).</summary>
    private class LastBookingModel
    {
        public int Duration { get; set; }
        public string? Subject { get; set; }
        public bool Online { get; set; }
    }

    private async Task<LastBookingModel?> LoadLastBooking()
    {
        try
        {
            string? uid = FirebaseService.CurrentUid;
            return uid == null ? null : await FirebaseService.Db.Child("Students").Child(uid).Child("LastBooking").OnceSingleAsync<LastBookingModel>();
        }
        catch (Exception ex)
        {
            AppLog.Error("Booking.LoadLast", ex);
            return null;
        }
    }

    private static async Task SaveLastBooking(BookingChoice c)
    {
        try
        {
            string? uid = FirebaseService.CurrentUid;
            if (uid == null) return;
            await FirebaseService.Db.Child("Students").Child(uid).Child("LastBooking")
                .PutAsync(new Dictionary<string, object> { ["Duration"] = c.Duration, ["Subject"] = c.Subject, ["Online"] = c.Online });
        }
        catch (Exception ex) { AppLog.Error("Booking.SaveLast", ex); }
    }

    /// <summary>האורכים שנכנסים לפני השיעור הבא (ובשישי - עד הסוף). תמיד לפחות שעה (השרת יסביר אם לא).</summary>
    private List<int> AvailableLengths(DateTime date, string slotTimeStr)
    {
        var rules = ScheduleRules.Current;
        var slotStart = TimeSpan.Parse(slotTimeStr);
        var lengths = new[] { 60, 90, 120 }
            .Where(m => Fits(_busyToday, slotStart, m, rules.BreakMinutes))
            .Where(m => date.DayOfWeek != DayOfWeek.Friday || slotStart.TotalMinutes + m + rules.BreakMinutes <= rules.FridayEnd)
            .ToList();
        return lengths.Count == 0 ? new List<int> { 60 } : lengths;
    }

    /// <summary>שורת "כפתורי בחירה": אחד מסומן בכחול, לחיצה מחליפה. iconFor - אייקון ליד הטקסט (לא חובה).</summary>
    internal static View ChoiceRow<T>(IEnumerable<(string Text, T Value)> options, Func<T> get, Action<T> set, Func<T, string>? iconFor = null,
                                      Func<T, string?>? subFor = null)
    {
        var icons = new List<Label?>();
        var subs = new List<Label?>();
        var row = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Center };
        var chips = new List<(Border Chip, Label Label, T Value)>();
        void Paint()
        {
            foreach (var (chip, label, value) in chips)
            {
                bool on = EqualityComparer<T>.Default.Equals(value, get());
                chip.BackgroundColor = on ? Theme.Primary : Theme.Surface;
                chip.Stroke = on ? Theme.Primary : Theme.Line;
                // כמו השעות הפנויות: צל רך, ובבהיר בלי מסגרת (מסגרת מעל צל נראית באנדרואיד כמלבן אפור)
                Theme.Edge(chip, on ? 1 : 0, 1);
                chip.Shadow = on ? Theme.ButtonShadow : Theme.CardShadow;
                label.TextColor = on ? Theme.OnPrimary : Theme.Text;
                label.FontAttributes = on ? FontAttributes.None : FontAttributes.None;
            }
            for (int i = 0; i < icons.Count; i++)
                if (icons[i] is { } ic) ic.TextColor = EqualityComparer<T>.Default.Equals(chips[i].Value, get()) ? Theme.OnPrimary : Theme.Slate;
            for (int i = 0; i < subs.Count; i++)
                if (subs[i] is { } sub) sub.TextColor = EqualityComparer<T>.Default.Equals(chips[i].Value, get()) ? Theme.OnPrimary.WithAlpha(0.8f) : Theme.TextMuted;
        }
        foreach (var (text, value) in options)
        {
            var label = new Label { Text = text, FontSize = 15, HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center };
            Label? iconLabel = iconFor != null ? Theme.Icon(iconFor(value), Theme.Slate, 18) : null;
            icons.Add(iconLabel);
            // שורה קטנה מתחת לטקסט (למשל המחיר של האורך)
            string? subText = subFor?.Invoke(value);
            Label? subLabel = string.IsNullOrEmpty(subText) ? null
                : new Label { Text = subText, FontSize = Theme.FontSmall, HorizontalTextAlignment = TextAlignment.Center };
            subs.Add(subLabel);
            View main = iconLabel == null ? label : new HorizontalStackLayout { Spacing = 6, Children = { iconLabel, label } };
            var chip = new Border
            {
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                Padding = new Thickness(14, 9),
                Margin = new Thickness(4, 0, 4, 8),
                Content = subLabel == null ? main : new VerticalStackLayout { Spacing = 1, Children = { main, subLabel } }
            };
            var v = value;
            chip.OnTap(() => { set(v); Paint(); });
            chips.Add((chip, label, value));
            row.Children.Add(chip);
        }
        Paint();
        return row;
    }

    internal static View Centered(View v)
    {
        if (v is Label l) { l.HorizontalTextAlignment = TextAlignment.Center; l.HorizontalOptions = LayoutOptions.Fill; }
        else v.HorizontalOptions = LayoutOptions.Center;
        return v;
    }

    /// <summary>מסך 1: הכל בחלון אחד. null אם ביטלו.</summary>
    private async Task<BookingChoice?> AskBookingOptions(DateTime date, string slotTimeStr, List<KeyValuePair<string, KidModel>> kids, List<int> lengths, BookingChoice current,
                                                         string title = "קביעת שיעור", bool? showOnline = null, bool showWeekly = false)
    {
        bool weekly = current.Weekly;
        bool withOnline = showOnline ?? ScheduleRules.Current.OnlineEnabled;
        string? kidId = current.KidId;
        int duration = current.Duration;
        string subject = current.Subject;
        bool online = current.Online;

        var content = new VerticalStackLayout { Spacing = 2 };
        content.Children.Add(new Label
        {
            Text = $"{date.ToString("dddd d/M", Hebrew)} · {slotTimeStr}",
            FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 6)
        });
        // בחשבון משפחתי תמיד רואים לאיזה ילד השיעור - גם כשרק ילד אחד עוד יכול לקבוע ביום הזה
        // (לשני כבר יש שיעור), ואז הוא מסומן לבד
        if (kids.Count >= 1)
        {
            content.Children.Add(Centered(Theme.SectionLabel("עבור מי השיעור")));
            content.Children.Add(ChoiceRow(kids.Select(k => (k.Value.FullName, (string?)k.Key)), () => kidId, v => kidId = v));
        }
        content.Children.Add(Centered(Theme.SectionLabel("משך")));
        content.Children.Add(ChoiceRow(lengths.Select(m => (DurationText(m), m)), () => duration, v => duration = v,
            subFor: m => _prices != null && _prices.TryGetValue(m, out var p) ? $"{p:0.##} ₪" : null));
        content.Children.Add(Centered(Theme.SectionLabel("מקצוע")));
        content.Children.Add(ChoiceRow(Subjects.Select(s => (s, s)), () => subject, v => subject = v, SubjectIcon));
        if (withOnline)
        {
            content.Children.Add(Centered(Theme.SectionLabel("איפה")));
            content.Children.Add(ChoiceRow(new[] { ("פרונטלי", false), ("אונליין", true) }, () => online, v => online = v, isOnline => isOnline ? "videocam" : "home"));
        }

        if (showWeekly)
        {
            content.Children.Add(Centered(Theme.SectionLabel("תדירות")));
            content.Children.Add(ChoiceRow(new[] { ("פעם אחת", false), ("כל שבוע באותה שעה", true) }, () => weekly, v => weekly = v, w => w ? "event_repeat" : "event"));
        }

        const string next = "המשך";
        string? action = await Popups.ShowDetailsSheet(title, content, "ביטול", new PopupAction(next, Theme.Primary, Colors.White));
        if (action != next) return null;
        string? kidName = kids.FirstOrDefault(k => k.Key == kidId).Value?.FullName ?? current.KidName;
        return new BookingChoice(kidId, kidName, duration, subject, withOnline && online, showWeekly && weekly);
    }

    /// <summary>מה לסמן מראש: מה שנבחר בפעם הקודמת (אם עדיין אפשרי), אחרת שעה · מתמטיקה · פרונטלי.</summary>
    private async Task<BookingChoice> DefaultChoice(List<KeyValuePair<string, KidModel>> kids, List<int> lengths)
    {
        var last = await LoadLastBooking();
        int duration = last != null && lengths.Contains(last.Duration) ? last.Duration : lengths[0];
        string subject = last?.Subject != null && Subjects.Contains(last.Subject) ? last.Subject : Subjects[0];
        bool online = last?.Online == true && ScheduleRules.Current.OnlineEnabled;
        var kid = kids.FirstOrDefault();
        return new BookingChoice(kid.Key, kid.Value?.FullName, duration, subject, online);
    }

    /// <summary>"השיעור נקבע" עם כפתור "הוספה ליומן שלי".</summary>
    private async Task ShowBooked(ScheduleEntry booked, string message)
    {
        const string addToCalendar = "הוספה ליומן שלי";
        string? action = await Popups.ShowDetailsSheet("השיעור נקבע", message, "סגירה", new PopupAction(addToCalendar, Icon: "event"));
        if (action != addToCalendar) return;
        try { await CalendarExport.Add(booked); }
        catch (Exception ex)
        {
            AppLog.Error("Booking.AddToCalendar", ex);
            await Popups.ShowAlert("לא הצלחנו לפתוח את היומן", "אפשר להוסיף את השיעור ליומן ידנית.", "הבנתי");
        }
    }
}

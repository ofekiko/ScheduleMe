namespace OfekTutor.Controls;

/// <summary>
/// "פרטי השיעור" - אותה תצוגה בכל מקום (מסך הבית, היומן, השיעורים שלי):
/// כרטיס עם שורות נקיות - אייקון · כותרת באפור · ערך. בלי אימוג'ים ובלי הדגשה.
/// </summary>
public static class LessonDetailsView
{
    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");

    /// <summary>כותרת החלון: המקצוע (ובחשבון משפחתי גם שם הילד).</summary>
    public static string Title(ScheduleEntry l)
    {
        string subject = string.IsNullOrWhiteSpace(l.Subject) ? "שיעור" : l.Subject!;
        return l.KidId != null && !string.IsNullOrEmpty(l.StudentName) ? $"{subject} · {l.StudentName}" : subject;
    }

    public static string TimeRange(ScheduleEntry l)
    {
        var start = TimeSpan.Parse(l.StartTimeString);
        return $"{start:hh\\:mm}–{start.Add(TimeSpan.FromMinutes(l.DurationMinutes)):hh\\:mm}";
    }

    /// <param name="withNote">false כשההערה מוצגת בנפרד (בשיעור שהתקיים).</param>
    /// <param name="withSubject">שורת מקצוע (בסיכום קביעת שיעור, שם אין כותרת עם המקצוע).</param>
    /// <param name="fileNames">שמות קבצים שעוד לא עלו (בסיכום קביעת שיעור).</param>
    public static View Card(ScheduleEntry l, bool withNote = true, bool withSubject = false, IList<string>? fileNames = null)
    {
        DateTime date = DateTime.Parse(l.DateString);
        var rows = new List<View>();
        if (l.KidId != null && !string.IsNullOrEmpty(l.StudentName)) rows.Add(Row("person", "תלמיד/ה", l.StudentName!));
        if (withSubject && !string.IsNullOrWhiteSpace(l.Subject)) rows.Add(Row(StudentCalendarPage.SubjectIcon(l.Subject!), "מקצוע", l.Subject!));
        rows.Add(Row("event", "תאריך", date.ToString("dddd, d/M/yyyy", Hebrew)));
        // "19:30–21:00 (שעה וחצי)" - המשך בסוגריים בצבע בהיר יותר, כפרט משני. השעות תמיד משמאל לימין.
        var time = new FormattedString();
        time.Spans.Add(new Span { Text = $"⁦{TimeRange(l)}⁩", TextColor = Theme.Text });
        time.Spans.Add(new Span { Text = $"  ({StudentCalendarPage.DurationText(l.DurationMinutes)})", TextColor = Theme.TextFaint, FontSize = Theme.FontSmall });
        rows.Add(Row("schedule", "שעה", time));
        rows.Add(Row(l.IsOnline ? "videocam" : "home", "מיקום", l.IsOnline ? "אונליין · Google Meet" : "פרונטלי"));
        if (l.IsRecurring) rows.Add(Row("repeat", "תדירות", "שיעור קבוע, כל שבוע"));
        else if (l.RecurringRequested) rows.Add(Row("hourglass_top", "תדירות", "כל שבוע באותה שעה (בקשה לאופק)"));
        if (withNote && !string.IsNullOrWhiteSpace(l.StudentNotes)) rows.Add(Row("notes", "הערה", l.StudentNotes!));
        int files = fileNames?.Count ?? l.Files?.Count ?? l.FileCount;
        if (withNote && files > 0)
            rows.Add(Row("attach_file", "קבצים", fileNames?.Count == 1 ? fileNames[0] : files == 1 ? "קובץ אחד מצורף" : $"{files} קבצים מצורפים"));

        var body = new VerticalStackLayout { Spacing = 0 };
        for (int i = 0; i < rows.Count; i++)
        {
            if (i > 0) body.Children.Add(new BoxView { HeightRequest = 1, Color = Theme.Line });
            body.Children.Add(rows[i]);
        }
        return Theme.Card(body, new Thickness(14, 2));
    }

    private static View Row(string icon, string label, string value) => Row(icon, label, new FormattedString { Spans = { new Span { Text = value } } });

    private static View Row(string icon, string label, FormattedString value)
    {
        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(24)), new ColumnDefinition(new GridLength(70)), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 12, // רווח בין האייקון למילה
            Padding = new Thickness(0, 11)
        };
        row.Add(Theme.Icon(icon, Theme.Slate, 20), 0, 0);
        row.Add(new Label { Text = label, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, VerticalOptions = LayoutOptions.Center }, 1, 0);
        row.Add(new Label { FormattedText = value, FontSize = Theme.FontBody, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.WordWrap }, 2, 0);
        return row;
    }
}

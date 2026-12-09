namespace OfekTutor.Controls;

/// <summary>
/// "איך זה עובד": מה יש באפליקציה ועוד שלושה מסכים קצרים בחלון מלמטה - קביעת שיעור, עריכת שיעור, רשימת המתנה והתראות.
/// מופיע פעם אחת בכניסה הראשונה (לכל חשבון, בכל מכשיר), ואפשר לפתוח שוב מהתפריט.
/// הטקסט המקורי לעריכה: tools/worksheets/out/guide-text.md (לעדכן גם את public/app/guide.js).
/// </summary>
public static class StudentGuide
{
    private static string SeenKey(string uid) => $"guide_seen_{uid}";

    /// <summary>בכניסה הראשונה של החשבון במכשיר הזה - מציג את המדריך.</summary>
    public static async Task ShowIfFirstTime(PopupHost popups)
    {
        if (FirebaseService.CurrentUid is not { } uid || Preferences.Default.Get(SeenKey(uid), false)) return;
        Preferences.Default.Set(SeenKey(uid), true);
        await Show(popups);
    }

    public static async Task Show(PopupHost popups)
    {
        int hours = ScheduleRules.Current.CancelMinHours;
        var steps = new (string Icon, string Title, string Text)[]
        {
            ("", "מה יש באפליקציה", ""), // רשימת העמודים (Overview)
            ("event_available", "קביעת שיעור",
             "ב\"קביעת שיעור\" בוחרים יום ושעה פנויה, ואז אורך, מקצוע ומקום. המחיר מופיע ליד כל אורך. שיעור לאותו יום נשלח לאישור של אופק."),
            ("edit_calendar", "עריכת שיעור",
             $"לוחצים על השיעור כדי להעביר או לבטל אותו - בלי עלות עד {hours} שעות לפני. ביטול מאוחר יותר עולה 50 ₪, ופחות משעתיים לפני 100 ₪."),
            ("notifications_active", "רשימת המתנה והתראות",
             "השעה שרציתם תפוסה? הצטרפו לרשימת ההמתנה. כשהיא מתפנה, מי שנרשם ראשון מקבל הודעה והשעה שמורה לו לשעה. כדאי להפעיל התראות כדי לא לפספס.")
        };

        const string back = "חזרה";
        int i = 0;
        while (i < steps.Length)
        {
            var (icon, title, text) = steps[i];
            bool last = i == steps.Length - 1;
            string next = last ? "הפעלת התראות" : "הבא";
            var actions = new List<PopupAction> { new(next, Theme.Primary, Theme.OnPrimary) };
            if (i > 0) actions.Add(new PopupAction(back));

            View content = i == 0 ? Overview(i, steps.Length) : Content(icon, text, i, steps.Length);
            string? picked = await popups.ShowDetailsSheet(title, content, "דילוג", actions.ToArray());
            if (picked == null) return; // "דילוג" או לחיצה מחוץ לחלון
            if (picked == back) { i--; continue; }
            if (last) { await LoginPage.RequestNotificationPermission(); return; }
            i++;
        }
    }

    /// <summary>המסך הראשון: כל עמוד באפליקציה בשורה אחת, עם האייקון שלו בסרגל.</summary>
    private static View Overview(int index, int count)
    {
        var pages = new (string Icon, string Name, string Text)[]
        {
            ("home", "בית", "השיעור הבא, שיעורי הבית והסיכום האחרון."),
            ("calendar_month", "קביעת שיעור", "השעות הפנויות - קובעים, מעבירים ומצטרפים לרשימת המתנה."),
            ("list_alt", "לוח שיעורים", "השיעורים הקרובים והקודמים, עם הסיכומים והקבצים."),
            ("folder_open", WorksheetsPage.CachedTitle, "דפי עבודה ותרגול שאופק העלה."),
            ("menu", "התפריט", "הודעות, פרופיל, צור קשר, תקנון והתנתקות.")
        };
        var list = new VerticalStackLayout { Spacing = 10 };
        foreach (var (icon, name, text) in pages)
        {
            var badge = new Border
            {
                WidthRequest = 38, HeightRequest = 38, StrokeThickness = 0, BackgroundColor = Theme.ButtonBg, VerticalOptions = LayoutOptions.Start,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                Content = Theme.Icon(icon, Theme.Primary, 22)
            };
            if (badge.Content is View iv) { iv.HorizontalOptions = LayoutOptions.Center; iv.VerticalOptions = LayoutOptions.Center; }
            var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
            row.Add(badge, 0, 0);
            row.Add(new VerticalStackLayout
            {
                Spacing = 1,
                Children =
                {
                    new Label { Text = name, FontSize = Theme.FontBody, TextColor = Theme.Text },
                    new Label { Text = text, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, LineBreakMode = LineBreakMode.WordWrap }
                }
            }, 1, 0);
            list.Children.Add(row);
        }
        list.Children.Add(Dots(index, count));
        return list;
    }

    /// <summary>נקודות שמראות באיזה מסך אנחנו.</summary>
    private static View Dots(int index, int count)
    {
        var dots = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 4, 0, 0) };
        for (int d = 0; d < count; d++)
            dots.Children.Add(new Border
            {
                WidthRequest = d == index ? 20 : 7, HeightRequest = 7, StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 4 },
                BackgroundColor = d == index ? Theme.Primary : Theme.Line
            });
        return dots;
    }

    /// <summary>אייקון גדול במלבן בהיר, הטקסט, ונקודות שמראות באיזה מסך אנחנו.</summary>
    private static View Content(string icon, string text, int index, int count)
    {
        var dots = Dots(index, count);

        var art = new Border
        {
            HeightRequest = 120, StrokeThickness = 0, BackgroundColor = Theme.ButtonBg,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 16 },
            Content = Theme.Icon(icon, Theme.Primary, 52)
        };
        if (art.Content is View iconView) { iconView.HorizontalOptions = LayoutOptions.Center; iconView.VerticalOptions = LayoutOptions.Center; }

        return new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                art,
                new Label { Text = text, FontSize = Theme.FontBody, TextColor = Theme.TextBody, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.WordWrap },
                dots
            }
        };
    }
}

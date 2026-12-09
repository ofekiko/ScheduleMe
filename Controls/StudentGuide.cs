namespace OfekTutor.Controls;

/// <summary>
/// "איך זה עובד": חלון אחד מלמטה עם ארבעה שלבים - מה יש באפליקציה, קביעת שיעור, עריכת שיעור,
/// רשימת המתנה והתראות. החלון נשאר פתוח והתוכן מחליק בין השלבים (בלי שהחלון קופץ מחדש).
/// מופיע פעם אחת בכניסה הראשונה (לכל חשבון, בכל מכשיר), ואפשר לפתוח שוב מהתפריט.
/// אותו טקסט כמו באתר (public/app/guide.js).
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

    private record Step(string Title, string? Art = null, string? Text = null, (string Icon, string Name, string Text)[]? Rows = null);

    private static Step[] Steps()
    {
        int hours = ScheduleRules.Current.CancelMinHours;
        return new[]
        {
            new Step("מה יש באפליקציה", Rows: new[]
            {
                ("home", "בית", "השיעור הבא, שיעורי הבית והסיכום האחרון."),
                ("calendar_month", "קביעת שיעור", "השעות הפנויות - קובעים, מעבירים ומצטרפים לרשימת המתנה."),
                ("list_alt", "לוח שיעורים", "השיעורים הקרובים והקודמים, עם הסיכומים והקבצים."),
                ("folder_open", WorksheetsPage.CachedTitle, "דפי עבודה ותרגול שאופק העלה."),
                ("menu", "התפריט", "הודעות, פרופיל, צור קשר, תקנון והתנתקות.")
            }),
            new Step("קביעת שיעור", "event_available", Rows: new[]
            {
                ("event", "בחירת זמן", "בוחרים יום ושעה פנויה ביומן."),
                ("tune", "פרטי השיעור", "בוחרים משך שיעור, מקצוע ומקום."),
                ("hourglass_top", "שיעור לאותו יום", "נשלח לאישורו של המורה לפני שהשיעור נקבע.")
            }),
            new Step("עריכת שיעור", "edit_calendar", Rows: new[]
            {
                ("touch_app", "העברה או ביטול", "לוחצים על השיעור ובוחרים את הפעולה המתאימה."),
                ("event_available", "ללא עלות", $"עד {hours} שעות לפני תחילת השיעור."),
                ("payments", "ביטול מאוחר", "דרך אופק. פחות מ-6 שעות לפני: 50 ₪. פחות משעתיים לפני: 100 ₪.")
            }),
            new Step("רשימת המתנה והתראות", "notifications_active", Rows: new[]
            {
                ("group_add", "שעה תפוסה", "אפשר להצטרף לרשימת ההמתנה של אותה שעה."),
                ("schedule", "כשהשעה מתפנה", "הראשון ברשימה מקבל הודעה, והשעה שמורה לו למשך שעה."),
                ("notifications", "התראות", "מומלץ להפעיל התראות כדי לקבל את ההודעה בזמן.")
            })
        };
    }

    public static async Task Show(PopupHost popups)
    {
        var steps = Steps();
        int last = steps.Length - 1, i = 0;
        bool notificationsOn = await NotificationsAllowed();

        // כל השלבים יושבים זה על זה באותו תא: הגובה = של השלב הגבוה, כך שהחלון לא משנה גודל במעבר.
        // שלב שלא מוצג שקוף (ולא מוסתר), כדי שימשיך להיכנס לחישוב הגובה.
        var stage = new Grid();
        var slides = steps.Select(Slide).ToList();
        foreach (var s in slides) { s.Opacity = 0; s.InputTransparent = true; stage.Children.Add(s); }

        var dots = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 18, 0, 14) };
        var dotViews = steps.Select(_ => new Border
        {
            WidthRequest = 7, HeightRequest = 7, StrokeThickness = 0, BackgroundColor = Theme.Line,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 4 }
        }).ToList();
        foreach (var d in dotViews) dots.Children.Add(d);

        var (backButton, backLabel) = Button(primary: false);
        var (nextButton, nextLabel) = Button(primary: true);
        var buttons = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions = { new ColumnDefinition(new GridLength(1, GridUnitType.Star)), new ColumnDefinition(new GridLength(1.6, GridUnitType.Star)) }
        };
        buttons.Add(backButton, 0, 0);
        buttons.Add(nextButton, 1, 0);

        // השלב הנוכחי במרכז; מה שעבר זז ימינה ומה שעוד לא הגיע נכנס משמאל (קריאה מימין לשמאל)
        void Go(int n, bool animate = true)
        {
            int from = i;
            i = n;
            double dir = n > from ? 1 : -1;
            for (int k = 0; k < slides.Count; k++)
            {
                var s = slides[k];
                s.AbortAnimation("guide");
                s.InputTransparent = k != n;
                if (!animate) { s.Opacity = k == n ? 1 : 0; s.TranslationX = 0; continue; }
                if (k == from && k != n)
                    s.Animate("guide", new Animation
                    {
                        { 0, 1, new Animation(v => s.TranslationX = v, s.TranslationX, dir * 44, Easing.CubicIn) },
                        { 0, 0.7, new Animation(v => s.Opacity = v, s.Opacity, 0) }
                    }, length: 220);
                else if (k == n)
                {
                    s.TranslationX = -dir * 44;
                    s.Animate("guide", new Animation
                    {
                        { 0.15, 1, new Animation(v => s.TranslationX = v, -dir * 44, 0, Easing.CubicOut) },
                        { 0.15, 0.85, new Animation(v => s.Opacity = v, 0, 1) }
                    }, length: 420);
                }
                else s.Opacity = 0;
            }
            for (int k = 0; k < dotViews.Count; k++)
            {
                var d = dotViews[k];
                double target = k == n ? 22 : 7;
                d.BackgroundColor = k == n ? Theme.Primary : Theme.Line;
                d.AbortAnimation("dot");
                if (animate) d.Animate("dot", new Animation(v => d.WidthRequest = v, d.WidthRequest, target, Easing.CubicOut), length: 350);
                else d.WidthRequest = target;
            }
            backLabel.Text = n == 0 ? "דילוג" : "חזרה";
            nextLabel.Text = n < last ? "הבא" : notificationsOn ? "סיום" : "הפעלת התראות";
        }

        const string done = "done";
        backButton.OnTap(() => { if (i == 0) popups.ClosePanel(null); else Go(i - 1); });
        nextButton.OnTap(() => { if (i < last) Go(i + 1); else popups.ClosePanel(done); });

        // החלקה הצידה: ימינה = הבא, שמאלה = חזרה
        var swipeNext = new SwipeGestureRecognizer { Direction = SwipeDirection.Right };
        swipeNext.Swiped += (_, _) => { if (i < last) Go(i + 1); };
        var swipeBack = new SwipeGestureRecognizer { Direction = SwipeDirection.Left };
        swipeBack.Swiped += (_, _) => { if (i > 0) Go(i - 1); };
        stage.GestureRecognizers.Add(swipeNext);
        stage.GestureRecognizers.Add(swipeBack);

        Go(0, animate: false);
        var content = new VerticalStackLayout { Children = { stage, dots, buttons } };
        if (await popups.ShowPanel(content) == done && !notificationsOn)
            await LoginPage.RequestNotificationPermission();
    }

    /// <summary>שלב אחד: אייקון קטן מעל הכותרת (לא חובה), הכותרת, ואז טקסט או שורות.</summary>
    private static View Slide(Step step)
    {
        var stack = new VerticalStackLayout { Spacing = 14 };
        if (step.Art != null)
        {
            var art = new Border
            {
                WidthRequest = 56, HeightRequest = 56, StrokeThickness = 0, BackgroundColor = Theme.ButtonBg,
                HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 0, -4),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
                Content = Center(Theme.Icon(step.Art, Theme.Primary, 30))
            };
            stack.Children.Add(art);
        }
        stack.Children.Add(new Label { Text = step.Title, FontSize = 17, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center });
        if (step.Text != null)
            stack.Children.Add(new Label { Text = step.Text, FontSize = Theme.FontBody, TextColor = Theme.TextBody, LineHeight = 1.25, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.WordWrap });
        if (step.Rows != null)
        {
            var list = new VerticalStackLayout { Spacing = 12 };
            foreach (var (icon, name, text) in step.Rows)
            {
                var badge = new Border
                {
                    WidthRequest = 38, HeightRequest = 38, StrokeThickness = 0, BackgroundColor = Theme.ButtonBg, VerticalOptions = LayoutOptions.Start,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                    Content = Center(Theme.Icon(icon, Theme.Primary, 22))
                };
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
            stack.Children.Add(list);
        }
        return stack;
    }

    private static View Center(View v) { v.HorizontalOptions = LayoutOptions.Center; v.VerticalOptions = LayoutOptions.Center; return v; }

    /// <summary>כפתור בשורה התחתונה: ראשי (נייבי) או משני (מסגרת).</summary>
    private static (Border Button, Label Text) Button(bool primary)
    {
        var label = new Label
        {
            FontSize = 16, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center,
            TextColor = primary ? Theme.OnPrimary : Theme.ButtonText
        };
        var button = new Border
        {
            HeightRequest = 48, Padding = 0, Content = label,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            StrokeThickness = primary ? 0 : 1, Stroke = Theme.Line,
            Background = primary ? Theme.HeroBrush : new SolidColorBrush(Colors.Transparent),
            Shadow = primary ? Theme.ButtonShadow : null
        };
        return (button, label);
    }

    /// <summary>האם כבר מותר להציג התראות (ואז הכפתור האחרון הוא "סיום").</summary>
    private static async Task<bool> NotificationsAllowed()
    {
#if ANDROID
        try
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(33)) return true;
            return await Permissions.CheckStatusAsync<Permissions.PostNotifications>() == PermissionStatus.Granted;
        }
        catch { return false; }
#else
        await Task.CompletedTask;
        return true;
#endif
    }
}

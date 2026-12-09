using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "לוח שיעורים": השיעורים הקרובים, ומתחתם השיעורים שהתקיימו ב-3 החודשים האחרונים.
/// לכל שיעור קרוב שני כפתורים: "פרטי שיעור" (כמו במסך הבית - ביטול/העברה, הוספה ליומן, הצטרפות) ו"הערות וקבצים".
/// לחיצה על שיעור שהיה - הפרטים, הסיכום והקבצים.
/// </summary>
public class MyLessonsPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _list = new() { Padding = new Thickness(16, 8, 16, 24) };
    private readonly RefreshView _refresh;

    public MyLessonsPage()
    {
        Title = "לוח שיעורים";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        _refresh = new RefreshView { Content = new ScrollView { Content = _list }, RefreshColor = Theme.Primary };
        _refresh.Refreshing += async (s, e) => { await Load(); _refresh.IsRefreshing = false; };
        NavigationPage.SetHasNavigationBar(this, false);
        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        layout.Add(StudentMenu.TopBar(this, "לוח שיעורים", _popups), 0, 0);
        layout.Add(_refresh, 0, 1);
        Content = new Grid { Children = { layout, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private string? _shownSig;

    private async Task Load()
    {
        if (_list.Children.Count == 0)
            _list.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 80, 0, 0) });

        DateTime today = IsraelTime.Today;
        List<ScheduleEntry> upcoming, history;
        try
        {
            var range = CloudFunctions.GetSchedule(today, today.AddDays(Math.Min(ScheduleRules.Current.MaxDaysAhead, 21)), includeHistory: true);
            var result = await range;
            upcoming = result.Days.Values.SelectMany(d => d).Where(l => l.IsMine)
                .Where(l => DateTime.Parse(l.DateString).Add(TimeSpan.Parse(l.StartTimeString)).AddMinutes(l.DurationMinutes) > IsraelTime.Now)
                .OrderBy(l => l.DateString + l.StartTimeString).ToList();
            history = result.History ?? new List<ScheduleEntry>();
        }
        catch (Exception ex)
        {
            AppLog.Error("MyLessonsPage.Load", ex);
            if (_shownSig != null) return; // נשארים עם מה שכבר מוצג
            _list.Children.Clear();
            await _popups.ShowAlert("השיעורים לא נטענו", ex is CloudFunctionException ? ex.Message : "נסו שוב בעוד רגע.", "סגירה");
            return;
        }

        // אם השרת החזיר בדיוק מה שמוצג - לא בונים מחדש (חזרה לטאב בלי תקיעה)
        string sig = Newtonsoft.Json.JsonConvert.SerializeObject(new { upcoming, history });
        if (sig == _shownSig) return;
        _shownSig = sig;
        _list.Children.Clear();
        var upBody = AddSection("upcoming", "event", "השיעורים הקרובים", upcoming.Count > 0 ? upcoming.Count.ToString() : null);
        if (upcoming.Count == 0)
            upBody.Children.Add(new Label { Text = "אין שיעורים מתוכננים. אפשר לקבוע במסך \"קביעת שיעור\".", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, Margin = new Thickness(2, 4, 2, 8) });
        foreach (var lesson in upcoming)
        {
            var card = Card(lesson);
            var captured = lesson;
            if (card is Border { Content: Grid g } && g.Children.OfType<VerticalStackLayout>().FirstOrDefault() is { } body)
            {
                var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8, Margin = new Thickness(0, 10, 0, 2) };
                row.Add(CardButton("פרטי שיעור", "info", true, () => Run(() => StudentHomePage.ShowLessonDetails(_popups, FindParent<StudentTabs>(), captured), "Details")), 0, 0);
                row.Add(CardButton("הערות וקבצים", "edit_note", false, () => Run(EditNotes, "Notes")), 1, 0);
                body.Children.Add(row);
            }
            async Task EditNotes()
            {
                if (FindParent<StudentTabs>() is not { } tabs) return;
                await tabs.Calendar.HandleNotesAndFiles(captured, _popups);
                await Load();
            }
            upBody.Children.Add(card);
        }

        _notesCache = null; // הסיכומים נטענים מחדש בפעם הבאה שפותחים שיעור שהיה
        if (history.Count > 0)
        {
            var pastBody = AddSection("past", "history", "שיעורים שהתקיימו", "3 חודשים", top: 18);
            foreach (var lesson in history)
            {
                var card = Card(lesson, past: true);
                var captured = lesson;
                card.OnTap(async () => await ShowPastLesson(captured));
                pastBody.Children.Add(card);
            }
        }
    }

/// <summary>
    /// חלק בלוח: כותרת ומתחתיה מקום לשיעורים (מוחזר). לחיצה על הכותרת מצמצמת / פותחת את החלק,
    /// והבחירה נשמרת לפעם הבאה.
    /// </summary>
    private VerticalStackLayout AddSection(string key, string icon, string title, string? count, double top = 6)
    {
        string prefKey = $"board_collapsed_{key}";
        var body = new VerticalStackLayout { IsVisible = !Preferences.Default.Get(prefKey, false) };
        var chevron = Theme.Icon(body.IsVisible ? "expand_less" : "expand_more", Theme.TextMuted, 22);
        chevron.VerticalOptions = LayoutOptions.Center;
        var header = SectionHeader(icon, title, count, top, chevron);
        header.OnTap(() =>
        {
            body.IsVisible = !body.IsVisible;
            chevron.Text = body.IsVisible ? "expand_less" : "expand_more";
            Preferences.Default.Set(prefKey, !body.IsVisible);
        });
        _list.Children.Add(header);
        _list.Children.Add(body);
        return body;
    }

    /// <summary>כותרת של חלק בלוח: אייקון בריבוע קטן, הכותרת, כמה שיעורים יש (או התקופה), וחץ צמצום.</summary>
    private static View SectionHeader(string icon, string title, string? count, double top, Label chevron)
    {
        var g = new Grid
        {
            BackgroundColor = Colors.Transparent, // כל השורה לחיצה, לא רק הטקסט
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8, Margin = new Thickness(2, top, 2, 8)
        };
        g.Add(new Border
        {
            BackgroundColor = Theme.ButtonBg, StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
            WidthRequest = 32, HeightRequest = 32,
            Content = Theme.Icon(icon, Theme.PrimaryText, 19).Also(i => { i.HorizontalOptions = LayoutOptions.Center; i.VerticalOptions = LayoutOptions.Center; })
        }, 0, 0);
        g.Add(new Label { Text = title, FontSize = 17, TextColor = Theme.PrimaryText, VerticalOptions = LayoutOptions.Center }, 1, 0);
        if (count != null)
            g.Add(new Border
            {
                BackgroundColor = Theme.ButtonBg, StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                Padding = new Thickness(9, 2), VerticalOptions = LayoutOptions.Center,
                Content = new Label { Text = count, FontSize = Theme.FontCaption, TextColor = Theme.TextMuted }
            }, 2, 0);
        g.Add(chevron, 3, 0);
        return g;
    }

    private static async void Run(Func<Task> action, string name)
    {
        try { await action(); }
        catch (Exception ex) { AppLog.Error($"MyLessons.{name}", ex); }
    }

    /// <summary>כפתור קטן בכרטיס שיעור: לבן מלא (ראשי) או מסגרת בלבד.</summary>
    private static View CardButton(string text, string icon, bool primary, Action onTap)
    {
        var b = new Border
        {
            BackgroundColor = primary ? Theme.Surface : Colors.Transparent,
            Stroke = Theme.ChipBorder, StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
            Padding = new Thickness(6, 8),
            Content = new HorizontalStackLayout
            {
                Spacing = 5, HorizontalOptions = LayoutOptions.Center,
                Children = { Theme.Icon(icon, Theme.ButtonText, 17), new Label { Text = text, FontSize = Theme.FontSmall, TextColor = Theme.ButtonText, VerticalOptions = LayoutOptions.Center } }
            }
        };
        return b.OnTap(onTap);
    }

    private T? FindParent<T>() where T : Element
    {
        Element? e = Parent;
        while (e != null && e is not T) e = e.Parent;
        return e as T;
    }

    private List<LessonNote>? _notesCache;

    /// <summary>שיעור שהתקיים: פרטים, ההערה שכתבתי, הסיכום ושיעורי הבית של אופק, והקבצים.</summary>
    private async Task ShowPastLesson(ScheduleEntry lesson)
    {
        LessonNote? note = null;
        if (lesson.HasNote)
        {
            try
            {
                _notesCache ??= await CloudFunctions.MyLessonNotes();
                note = _notesCache.FirstOrDefault(n => n.DateString == lesson.DateString && n.StartTime == lesson.StartTimeString &&
                                                       (n.KidId ?? "") == (lesson.KidId ?? ""));
            }
            catch (Exception ex) { AppLog.Error("MyLessons.LoadNote", ex); }
        }

        // אותם "פרטי השיעור" כמו בכל מקום, ומתחת ההערה, הסיכום, שיעורי הבית והקבצים
        var content = new VerticalStackLayout { Spacing = 8, Children = { LessonDetailsView.Card(lesson, withNote: false) } };

        if (!string.IsNullOrWhiteSpace(lesson.StudentNotes))
            content.Children.Add(Section("sticky_note_2", "ההערה שלי", lesson.StudentNotes!, Theme.Surface, Theme.Text));

        if (note != null && !string.IsNullOrWhiteSpace(note.Summary))
            content.Children.Add(Section("menu_book", "סיכום השיעור", note.Summary, Theme.PrimarySoft, Theme.PrimaryText));
        if (note != null && !string.IsNullOrWhiteSpace(note.Homework))
            content.Children.Add(Section("assignment", "שיעורי בית", note.Homework, Theme.Surface, Theme.Text));
        if (NoteWorksheets.View(note?.Worksheets) is { } sheets) content.Children.Add(sheets);
        if (note == null)
            content.Children.Add(new Label { Text = "אין סיכום לשיעור הזה.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, Margin = new Thickness(2, 4) });

        // קבצים: של אופק (מהסיכום) ושלי (שצירפתי לשיעור)
        var teacherFiles = (note?.Files ?? new List<LessonFile>()).Where(f => !string.IsNullOrEmpty(f.Url)).ToList();
        var myFiles = (lesson.Files ?? new List<LessonFile>()).Where(f => !string.IsNullOrEmpty(f.Url)).ToList();
        AddFiles(content, "קבצים מאופק", teacherFiles);
        AddFiles(content, "קבצים שצירפתי", myFiles);

        await _popups.ShowDetailsSheet(LessonDetailsView.Title(lesson), content, "סגירה");
    }

    private void AddFiles(VerticalStackLayout content, string title, List<LessonFile> files)
    {
        if (files.Count == 0) return;
        content.Children.Add(Theme.SectionLabel(title));
        foreach (var file in files)
        {
            var url = file.Url!;
            content.Children.Add(Theme.FileRow(file, async () =>
            {
                try { await Launcher.OpenAsync(new Uri(url)); }
                catch (Exception ex) { AppLog.Error("MyLessons.OpenFile", ex); }
            }));
        }
    }

    /// <summary>תיבה צבעונית עם כותרת קטנה ואייקון, ומתחתיה הטקסט.</summary>
    private static View Section(string icon, string title, string text, Color bg, Color fg) => new Border
    {
        BackgroundColor = bg,
        Stroke = Theme.Line,
        StrokeThickness = bg == Theme.Surface ? 1 : 0,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Padding = new Thickness(12, 10),
        Content = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Meta(icon, title, fg),
                new Label { Text = text, FontSize = Theme.FontBody, TextColor = fg, LineBreakMode = LineBreakMode.WordWrap }
            }
        }
    };

    private static View Tag(string icon, string text) => new Border
    {
        BackgroundColor = Theme.PrimarySoft,
        StrokeThickness = 0,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
        Padding = new Thickness(9, 4),
        Margin = new Thickness(3, 0, 3, 0),
        Content = new HorizontalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Icon(icon, Theme.Primary, 15),
                new Label { Text = text, FontSize = Theme.FontCaption, TextColor = Theme.PrimaryText, VerticalOptions = LayoutOptions.Center }
            }
        }
    };

    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");

    private static View Card(ScheduleEntry lesson, bool past = false)
    {
        DateTime date = DateTime.Parse(lesson.DateString);
        var meta = new List<View>
        {
            Theme.Meta("event", date.ToString("dddd d/M", Hebrew), Theme.CardMeta),
            Theme.Meta("schedule", $"{lesson.DurationMinutes} דקות", Theme.CardMeta)
        };
        if (lesson.IsRecurring) meta.Add(Theme.Meta("repeat", "קבוע", Theme.CardMeta));
        else if (lesson.RecurringRequested) meta.Add(Theme.Meta("hourglass_top", "בקשה לשיעור קבוע", Theme.CardMeta));
        if (lesson.IsOnline) meta.Add(Theme.Meta("videocam", "אונליין", Theme.CardMeta));
        if (past && lesson.HasNote) meta.Add(Theme.Meta("menu_book", "יש סיכום", Theme.CardMeta));
        if (lesson.FileCount > 0) meta.Add(Theme.Meta("attach_file", $"{lesson.FileCount}", Theme.CardMeta));
        string title = (lesson.KidId != null ? $"{lesson.StudentName} · " : "") + (lesson.Subject ?? "שיעור");
        // שיעור שהתקיים: אותו כרטיס כמו שיעור קרוב, עמום ועם פס אפור
        var card = past
            ? Theme.LessonCard(title, lesson.StartTimeString, meta, Theme.TextFaint)
            : Theme.LessonCard(title, lesson.StartTimeString, meta);
        if (past) card.Opacity = 0.55;
        card.Margin = new Thickness(0, 0, 0, 8);
        return card;
    }
}

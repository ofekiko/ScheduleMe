using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "בית" של התלמיד/ההורה:
/// ברכה לפי השעה + התאריך, "השיעור הבא שלך" (פרטים, הערות וקבצים, הודעה לאופק בוואטסאפ),
/// שיעורי הבית האחרונים וסיכום השיעור האחרון.
/// </summary>
public class StudentHomePage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _body = new() { Padding = new Thickness(16, 18, 16, 28), Spacing = 12 };
    private readonly Label _greeting = new() { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = Theme.Text };
    private readonly Label _date = new() { FontSize = Theme.FontSmall, TextColor = Theme.TextMuted };
    private readonly VerticalStackLayout _cards = new() { Spacing = 12 };
    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");
    private string _name;

    public StudentHomePage(string studentName)
    {
        _name = studentName ?? "";
        Title = "בית";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        NavigationPage.SetHasNavigationBar(this, false);

        _body.Children.Add(new VerticalStackLayout { Spacing = 2, Children = { _greeting, _date } });
        _body.Children.Add(_cards);
        var refresh = new RefreshView { Content = new ScrollView { Content = _body }, RefreshColor = Theme.Primary };
        refresh.Refreshing += async (s, e) => { await Load(); refresh.IsRefreshing = false; };

        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        layout.Add(StudentMenu.TopBar(this, "ScheduleMe", _popups), 0, 0);
        layout.Add(refresh, 0, 1);
        Content = new Grid { Children = { layout, _popups } };
        PaintGreeting();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        PaintGreeting();
        await Load();
    }

    /// <summary>בוקר טוב (5-12) / צהריים טובים (12-17) / ערב טוב, והתאריך.</summary>
    private void PaintGreeting()
    {
        var now = IsraelTime.Now;
        string hello = now.Hour >= 5 && now.Hour < 12 ? "בוקר טוב" : now.Hour >= 12 && now.Hour < 17 ? "צהריים טובים" : "ערב טוב";
        string first = StudentMenu.FirstName(_name);
        _greeting.Text = first.Length > 0 ? $"{hello}, {first}" : hello;
        _date.Text = now.ToString("dddd, d בMMMM yyyy", Hebrew);
    }

    private StudentTabs? Tabs
    {
        get
        {
            Element? e = Parent;
            while (e != null && e is not StudentTabs) e = e.Parent;
            return e as StudentTabs;
        }
    }

    private async Task Load()
    {
        if (_cards.Children.Count == 0)
            _cards.Children.Add(new ActivityIndicator { IsRunning = true, Color = Theme.Primary, Margin = new Thickness(0, 60, 0, 0) });

        DateTime today = IsraelTime.Today;
        var profileTask = LoadProfile();
        var scheduleTask = CloudFunctions.GetSchedule(today, today.AddDays(Math.Max(ScheduleRules.Current.MaxDaysAhead, 14)));
        var notesTask = CloudFunctions.MyLessonNotes();
        _ = MessagesState.Refresh();

        ScheduleEntry? next = null;
        bool scheduleFailed = false;
        try
        {
            var result = await scheduleTask;
            next = result.Days.Values.SelectMany(d => d).Where(l => l.IsMine)
                .Where(l => DateTime.Parse(l.DateString).Add(TimeSpan.Parse(l.StartTimeString)).AddMinutes(l.DurationMinutes) > IsraelTime.Now)
                .OrderBy(l => l.DateString + l.StartTimeString).FirstOrDefault();
        }
        catch (Exception ex) { AppLog.Error("Home.Schedule", ex); scheduleFailed = true; }

        List<LessonNote> notes = new();
        try { notes = await notesTask; }
        catch (Exception ex) { AppLog.Error("Home.Notes", ex); }
        await profileTask;
        PaintGreeting();

        _cards.Children.Clear();
        _cards.Children.Add(scheduleFailed ? ErrorCard() : next == null ? NoLessonCard() : NextLessonCard(next));

        var homework = notes.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n.Homework));
        if (homework != null) _cards.Children.Add(HomeworkCard(homework));
        var summary = notes.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n.Summary));
        if (summary != null) _cards.Children.Add(SummaryCard(summary));
    }

    private async Task LoadProfile()
    {
        try
        {
            string? uid = FirebaseService.CurrentUid;
            if (uid == null) return;
            var student = await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
            if (!string.IsNullOrWhiteSpace(student?.FullName)) _name = student!.FullName;
            MessagesState.StudentName = _name;
        }
        catch (Exception ex) { AppLog.Error("Home.Profile", ex); }
    }

    // ---------------- כרטיסים ----------------

    /// <summary>"היום" / "מחר" / "יום שלישי · 15/12".</summary>
    private static string DayTag(DateTime date)
    {
        DateTime today = IsraelTime.Today;
        if (date == today) return "היום";
        if (date == today.AddDays(1)) return "מחר";
        return date.ToString("dddd · d/M", Hebrew);
    }

    private static string LessonName(ScheduleEntry l) =>
        (l.KidId != null && !string.IsNullOrEmpty(l.StudentName) ? $"{l.StudentName} · " : "") + (l.Subject ?? "שיעור");

    private static string TimeRange(ScheduleEntry l)
    {
        var start = TimeSpan.Parse(l.StartTimeString);
        return $"{l.StartTimeString}–{start.Add(TimeSpan.FromMinutes(l.DurationMinutes)):hh\\:mm}";
    }

    private static Border Tag(string text, bool strong) => new()
    {
        BackgroundColor = strong ? Theme.Primary : Theme.PrimarySoft, StrokeThickness = 0,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
        Padding = new Thickness(10, 3), VerticalOptions = LayoutOptions.Center,
        Content = new Label { Text = text, FontSize = Theme.FontCaption, FontAttributes = FontAttributes.Bold, TextColor = strong ? Theme.OnPrimary : Theme.PrimaryDark }
    };

    private static Button SmallButton(string text, Color bg, Color fg, Func<Task> onClick)
    {
        var b = new Button { Text = text, BackgroundColor = bg, TextColor = fg, CornerRadius = 12, FontSize = 15, HeightRequest = 46, Padding = new Thickness(6, 0) };
        b.Clicked += async (s, e) => { try { await onClick(); } catch (Exception ex) { AppLog.Error($"Home.{text}", ex); } };
        return b;
    }

    private View NextLessonCard(ScheduleEntry l)
    {
        DateTime date = DateTime.Parse(l.DateString);
        bool soon = date <= IsraelTime.Today.AddDays(1);

        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        head.Add(new Label { Text = "השיעור הבא שלך", FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center }, 0, 0);
        head.Add(Tag(DayTag(date), soon), 1, 0);

        var meta = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        void AddMeta(string icon, string text) { var m = Theme.Meta(icon, text, Theme.CardMeta); m.Margin = new Thickness(0, 0, 12, 2); meta.Children.Add(m); }
        AddMeta("schedule", StudentCalendarPage.DurationText(l.DurationMinutes));
        AddMeta(l.IsOnline ? "videocam" : "home", l.IsOnline ? "אונליין" : "פרונטלי");
        if (l.IsRecurring) AddMeta("repeat", "קבוע");
        if (l.FileCount > 0) AddMeta("attach_file", $"{l.FileCount} קבצים");

        var details = SmallButton("פרטי השיעור", Theme.Primary, Colors.White, () => ShowDetails(l));
        details.FontAttributes = FontAttributes.Bold;
        var notes = SmallButton("📎 הערות וקבצים", Theme.ButtonBg, Theme.ButtonText, () => EditNotes(l));
        var whatsapp = SmallButton("💬 הודעה לאופק", Color.FromArgb("#E7F8EE"), Color.FromArgb("#1F9D55"),
            () => StudentMenu.OpenWhatsApp($"היי אופק, לגבי השיעור ב{DayTag(date).Replace(" · ", " ")} בשעה {l.StartTimeString}: "));
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8 };
        row.Add(notes, 0, 0);
        row.Add(whatsapp, 1, 0);

        var stack = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                head,
                new Label { Text = $"{LessonName(l)} · {TimeRange(l)}", FontSize = 17, TextColor = Theme.Text },
                meta,
                details,
                row
            }
        };
        if (l.IsOnline && !string.IsNullOrEmpty(l.OnlineLink) && date == IsraelTime.Today)
        {
            var join = SmallButton("💻 הצטרפות לשיעור", Theme.SuccessSoft, Theme.Success, () => Launcher.OpenAsync(new Uri(l.OnlineLink!)));
            stack.Children.Insert(3, join);
        }
        return Theme.Card(stack, new Thickness(16, 14));
    }

    private View NoLessonCard()
    {
        var book = SmallButton("לקביעת שיעור", Theme.Primary, Colors.White, () => { Tabs?.ShowCalendar(); return Task.CompletedTask; });
        book.FontAttributes = FontAttributes.Bold;
        return Theme.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { Text = "השיעור הבא שלך", FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Theme.Text },
                new Label { Text = "אין שיעורים מתוכננים כרגע.", FontSize = Theme.FontBody, TextColor = Theme.TextMuted },
                book
            }
        }, new Thickness(16, 14));
    }

    private View ErrorCard()
    {
        var retry = SmallButton("נסו שוב", Theme.ButtonBg, Theme.ButtonText, Load);
        return Theme.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children = { new Label { Text = "לא הצלחנו לטעון את השיעורים. בדקו את החיבור.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted }, retry }
        }, new Thickness(16, 14));
    }

    private View HomeworkCard(LessonNote n)
    {
        var stack = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                Theme.Meta("assignment", $"שיעורי בית · {NoteWhen(n)}", Theme.Warning),
                new Label { Text = n.Homework, FontSize = Theme.FontBody, TextColor = Theme.Warning, LineBreakMode = LineBreakMode.WordWrap }
            }
        };
        return new Border
        {
            BackgroundColor = Theme.WarningSoft, StrokeThickness = 0, Padding = new Thickness(16, 12),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = Theme.Radius },
            Content = stack
        };
    }

    private View SummaryCard(LessonNote n)
    {
        var more = new Label { Text = "לסיכום המלא", FontSize = Theme.FontSmall, FontAttributes = FontAttributes.Bold, TextColor = Theme.Primary };
        var card = Theme.Card(new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                Theme.Meta("menu_book", $"סיכום השיעור האחרון · {NoteWhen(n)}", Theme.Slate),
                new Label { Text = n.Summary, FontSize = Theme.FontBody, TextColor = Theme.Text, MaxLines = 3, LineBreakMode = LineBreakMode.TailTruncation },
                more
            }
        }, new Thickness(16, 12));
        card.OnTap(() => Tabs?.ShowNotes());
        return card;
    }

    private static string NoteWhen(LessonNote n)
    {
        string who = n.KidId != null && !string.IsNullOrEmpty(n.StudentName) ? $"{n.StudentName} · " : "";
        return $"{who}{n.Subject} · {DateTime.Parse(n.DateString).ToString("dddd d/M", Hebrew)}";
    }

    // ---------------- פעולות ----------------

    private async Task ShowDetails(ScheduleEntry l)
    {
        DateTime date = DateTime.Parse(l.DateString);
        var lines = new List<string>
        {
            $"📅 {date.ToString("dddd d/M/yyyy", Hebrew)}",
            $"🕐 {TimeRange(l)} ({StudentCalendarPage.DurationText(l.DurationMinutes)})",
            l.IsOnline ? "💻 אונליין (גוגל מיט)" : "🏠 פרונטלי"
        };
        if (l.IsRecurring) lines.Add("🔁 שיעור קבוע - כל שבוע");
        if (!string.IsNullOrWhiteSpace(l.StudentNotes)) lines.Add($"📝 ההערה שלי: {l.StudentNotes}");
        if (l.FileCount > 0) lines.Add($"📎 {l.FileCount} קבצים מצורפים");

        const string inCalendar = "פתיחה ביומן (ביטול / העברה)";
        const string addToCalendar = "📅 הוספה ליומן שלי";
        var actions = new List<PopupAction> { new(inCalendar) };
        if (l.IsOnline && !string.IsNullOrEmpty(l.OnlineLink)) actions.Insert(0, new PopupAction("💻 קישור לשיעור", Theme.SuccessSoft, Theme.Success));
        actions.Add(new PopupAction(addToCalendar));

        string? action = await _popups.ShowDetailsSheet(LessonName(l), string.Join("\n", lines), "סגור", actions.ToArray());
        if (action == inCalendar && Tabs is { } tabs) await tabs.OpenInCalendar(l);
        else if (action == addToCalendar) await CalendarExport.Add(l);
        else if (action == "💻 קישור לשיעור") await Launcher.OpenAsync(new Uri(l.OnlineLink!));
    }

    private async Task EditNotes(ScheduleEntry l)
    {
        if (Tabs is not { } tabs) return;
        await tabs.Calendar.HandleNotesAndFiles(l, _popups);
        await Load();
    }
}

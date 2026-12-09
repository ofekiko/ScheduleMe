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
    private readonly Label _greeting = new() { FontSize = 24, FontAttributes = FontAttributes.None, TextColor = Theme.Text };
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
        _watcher.Start(Load);
        await StudentGuide.ShowIfFirstTime(_popups); // "איך זה עובד" - פעם אחת בכניסה הראשונה // שינוי ביומן (גם מטלפון אחר) - המסך מתעדכן לבד
    }

    private readonly ScheduleWatcher _watcher = new();

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _watcher.Stop();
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

    // תמונת מצב של המסך האחרון, שמורה במכשיר: בפתיחה מציירים אותה מיד ומרעננים מהשרת ברקע
    private static string SnapshotKey => $"home_snapshot_{FirebaseService.CurrentUid}";
    private class Snapshot
    {
        public List<ScheduleEntry> Lessons { get; set; } = new();
        public List<LessonNote> Notes { get; set; } = new();
    }

    private bool PaintSnapshot()
    {
        try
        {
            string json = Preferences.Default.Get(SnapshotKey, "");
            if (json.Length == 0) return false;
            var snap = System.Text.Json.JsonSerializer.Deserialize<Snapshot>(json);
            if (snap == null) return false;
            Paint(snap.Lessons, snap.Notes, scheduleFailed: false);
            return true;
        }
        catch (Exception ex) { AppLog.Error("Home.Snapshot", ex); return false; }
    }

    private async Task Load()
    {
        bool showing = _cards.Children.Count > 0 && _cards.Children[0] is not OfekTutor.Controls.GradientSpinner;
        if (!showing) showing = PaintSnapshot();
        if (!showing && _cards.Children.Count == 0)
            _cards.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 60, 0, 0) });

        DateTime today = IsraelTime.Today;
        var profileTask = LoadProfile();
        var scheduleTask = CloudFunctions.GetSchedule(today, today.AddDays(Math.Max(ScheduleRules.Current.MaxDaysAhead, 14)));
        var notesTask = CloudFunctions.MyLessonNotes();
        _ = MessagesState.Refresh();

        List<ScheduleEntry> mine = new();
        bool scheduleFailed = false;
        try
        {
            var result = await scheduleTask;
            mine = result.Days.Values.SelectMany(d => d).Where(l => l.IsMine).ToList();
        }
        catch (Exception ex) { AppLog.Error("Home.Schedule", ex); scheduleFailed = true; }

        List<LessonNote> notes = new();
        bool notesFailed = false;
        try { notes = await notesTask; }
        catch (Exception ex) { AppLog.Error("Home.Notes", ex); notesFailed = true; }
        await profileTask;
        PaintGreeting();

        // אין רשת אבל כבר מוצג המסך השמור: משאירים אותו במקום להחליף בהודעת שגיאה
        if ((scheduleFailed || notesFailed) && showing) return;

        if (!scheduleFailed && !notesFailed)
        {
            try
            {
                var snap = new Snapshot { Lessons = mine, Notes = notes.Take(10).ToList() };
                Preferences.Default.Set(SnapshotKey, System.Text.Json.JsonSerializer.Serialize(snap));
            }
            catch (Exception ex) { AppLog.Error("Home.SaveSnapshot", ex); }
        }
        Paint(mine, notes, scheduleFailed);
    }

    private void Paint(List<ScheduleEntry> lessons, List<LessonNote> notes, bool scheduleFailed)
    {
        DateTime today = IsraelTime.Today;
        var mine = lessons
            .Where(l => DateTime.Parse(l.DateString).Add(TimeSpan.Parse(l.StartTimeString)).AddMinutes(l.DurationMinutes) > IsraelTime.Now)
            .OrderBy(l => l.DateString + l.StartTimeString).ToList();
        ScheduleEntry? next = mine.FirstOrDefault();
        int upcoming = mine.Count(l => DateTime.Parse(l.DateString) < today.AddDays(14));

        _cards.Children.Clear();
        _cards.Children.Add(scheduleFailed ? ErrorCard() : next == null ? NoLessonCard() : NextLessonCard(next));

        // שורה של שני כרטיסים קטנים: שיעורי בית + כמה שיעורים בשבועיים הקרובים
        var homework = notes.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n.HomeworkText));
        if (!scheduleFailed)
        {
            var pair = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10 };
            if (homework != null)
            {
                pair.Add(HomeworkCard(homework), 0, 0);
                pair.Add(CountCard(upcoming), 1, 0);
            }
            else
            {
                var count = CountCard(upcoming);
                pair.Add(count, 0, 0);
                Grid.SetColumnSpan(count, 2);
            }
            _cards.Children.Add(pair);
        }
        else if (homework != null) _cards.Children.Add(HomeworkCard(homework));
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

    /// <summary>הכותרת הגדולה בכרטיס הבולט: "היום" / "מחר" / "יום חמישי".</summary>
    private static string DayTitle(DateTime date)
    {
        DateTime today = IsraelTime.Today;
        if (date == today) return "היום";
        if (date == today.AddDays(1)) return "מחר";
        return date.ToString("dddd", Hebrew);
    }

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
        Content = new Label { Text = text, FontSize = Theme.FontCaption, FontAttributes = FontAttributes.None, TextColor = strong ? Theme.OnPrimary : Theme.PrimaryDark }
    };

    private static Button SmallButton(string text, Color bg, Color fg, Func<Task> onClick)
    {
        var b = new Button { Text = text, BackgroundColor = bg, TextColor = fg, CornerRadius = 12, FontSize = 15, HeightRequest = 46, Padding = new Thickness(6, 0) };
        b.Clicked += async (s, e) => { try { await onClick(); } catch (Exception ex) { AppLog.Error($"Home.{text}", ex); } };
        return b;
    }

    /// <summary>
    /// הכרטיס הבולט: השיעור הבא - היום/מחר/שם היום בגדול (בלי המקצוע, התלמידים יודעים מה הם לומדים),
    /// התאריך מתחת, שם הילד (אצל הורה), השעה, ושלושה כפתורים (פרטים · הערות · הודעה).
    /// </summary>
    private View NextLessonCard(ScheduleEntry l)
    {
        DateTime date = DateTime.Parse(l.DateString);
        var faded = Theme.HeroFaded;

        var head = new Label { Text = "השיעור הבא שלך", FontSize = Theme.FontSmall, TextColor = faded };
        bool near = date <= IsraelTime.Today.AddDays(1);
        var dateLine = new Label { Text = date.ToString(near ? "dddd, d בMMMM" : "d בMMMM", Hebrew), FontSize = 15, TextColor = faded, Margin = new Thickness(0, -4, 0, 0) };

        var meta = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        void AddMeta(string icon, string text) { var m = Theme.Meta(icon, text, faded); m.Margin = new Thickness(0, 0, 12, 2); meta.Children.Add(m); }
        if (l.Pending) AddMeta("hourglass_top", l.MoveFrom != null ? "העברה ממתינה לאישור" : "ממתין לאישור של אופק");
        if (l.KidId != null && !string.IsNullOrEmpty(l.StudentName)) AddMeta("person", l.StudentName!);
        AddMeta("schedule", TimeRange(l));
        if (meta.Children.LastOrDefault() is HorizontalStackLayout timeMeta)   // השעה בתכלת במצב כהה
            foreach (var c in timeMeta.Children) { if (c is Label tl) tl.TextColor = Theme.HeroTime; }
        AddMeta(l.IsOnline ? "videocam" : "home", l.IsOnline ? "אונליין" : "פרונטלי");
        if (l.IsRecurring) AddMeta("repeat", "קבוע");
        if (l.FileCount > 0) AddMeta("attach_file", $"{l.FileCount} קבצים");

        async void Run(Func<Task> action, string name) { try { await action(); } catch (Exception ex) { AppLog.Error($"Home.{name}", ex); } }
        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 8, Margin = new Thickness(0, 6, 0, 0)
        };
        row.Add(Theme.HeroButton("פרטים", "info", true, () => Run(() => ShowLessonDetails(_popups, Tabs, l), "Details")), 0, 0);
        row.Add(Theme.HeroButton("הערות", "edit_note", false, () => Run(() => EditNotes(l), "Notes")), 1, 0);
        row.Add(Theme.HeroButton("הודעה", "chat", false, () => Run(() =>
            StudentMenu.OpenWhatsApp($"היי אופק, לגבי השיעור ב{DayTag(date).Replace(" · ", " ")} בשעה {l.StartTimeString}: "), "WhatsApp")), 2, 0);

        var stack = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                head,
                new Label { Text = DayTitle(date), FontSize = 30, TextColor = Theme.HeroText },
                dateLine,
                meta,
                row
            }
        };
        if (l.IsOnline && !string.IsNullOrEmpty(l.OnlineLink) && date == IsraelTime.Today)
            stack.Children.Add(Theme.HeroButton("הצטרפות לשיעור", "videocam", true, () => Run(() => Launcher.OpenAsync(new Uri(l.OnlineLink!)), "Join")));
        return Theme.HeroCard(stack);
    }

    /// <summary>כרטיס קטן: כמה שיעורים בשבועיים הקרובים (לחיצה פותחת את "השיעורים שלי").</summary>
    private View CountCard(int count)
    {
        var card = Theme.Card(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Meta("calendar_month", "בשבועיים הקרובים", Theme.Slate),
                new Label { Text = count == 1 ? "שיעור אחד" : $"{count} שיעורים", FontSize = 20, TextColor = Theme.Text },
                new Label { Text = "ללוח השיעורים", FontSize = Theme.FontSmall, TextColor = Theme.ButtonText }
            }
        }, new Thickness(14, 12));
        card.OnTap(() => Tabs?.ShowMyLessons());
        return card;
    }

    private View NoLessonCard()
    {
        var book = SmallButton("לקביעת שיעור", Theme.Primary, Colors.White, () => { Tabs?.ShowCalendar(); return Task.CompletedTask; });
        book.FontAttributes = FontAttributes.None;
        return Theme.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { Text = "השיעור הבא שלך", FontSize = 18, FontAttributes = FontAttributes.None, TextColor = Theme.Text },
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
                Theme.Meta("assignment", "שיעורי בית", Theme.Slate),
                new Label { Text = n.HomeworkText, FontSize = Theme.FontSmall, TextColor = Theme.Text, MaxLines = 3, LineBreakMode = LineBreakMode.TailTruncation },
                new Label { Text = n.Subject ?? "", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted }
            }
        };
        // כרטיס קטן בחצי רוחב; לחיצה פותחת את הסיכומים (שם רואים הכול)
        var card = Theme.Card(stack, new Thickness(14, 12));
        card.OnTap(() => Tabs?.ShowMyLessons());
        return card;
    }

    private View SummaryCard(LessonNote n)
    {
        var more = new Label { Text = "לסיכום המלא", FontSize = Theme.FontSmall, FontAttributes = FontAttributes.None, TextColor = Theme.ButtonText };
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
        card.OnTap(() => Tabs?.ShowMyLessons());
        return card;
    }

    private static string NoteWhen(LessonNote n)
    {
        string who = n.KidId != null && !string.IsNullOrEmpty(n.StudentName) ? $"{n.StudentName} · " : "";
        return $"{who}{n.Subject} · {DateTime.Parse(n.DateString).ToString("dddd d/M", Hebrew)}";
    }

    // ---------------- פעולות ----------------

    /// <summary>"פרטי השיעור" (גם מ"השיעורים שלי"): הפרטים, הצטרפות, הוספה ליומן, וביטול/העברה ביומן.</summary>
    public static async Task ShowLessonDetails(PopupHost popups, StudentTabs? tabs, ScheduleEntry l)
    {
        var content = LessonDetailsView.Card(l);

        const string link = "הצטרפות לשיעור";
        const string inCalendar = "ביטול או העברת השיעור";
        const string addToCalendar = "הוספה ליומן שלי";
        var actions = new List<PopupAction>();
        if (l.IsOnline && !string.IsNullOrEmpty(l.OnlineLink)) actions.Add(new PopupAction(link, Theme.SuccessSoft, Theme.Success, "videocam"));
        actions.Add(new PopupAction(addToCalendar, Icon: "event"));
        actions.Add(new PopupAction(inCalendar, Icon: "calendar_month"));

        string? action = await popups.ShowDetailsSheet(LessonDetailsView.Title(l), content, "סגירה", actions.ToArray());
        if (action == inCalendar && tabs != null) await tabs.OpenInCalendar(l);
        else if (action == addToCalendar) await CalendarExport.Add(l);
        else if (action == link) await Launcher.OpenAsync(new Uri(l.OnlineLink!));
    }
    private async Task EditNotes(ScheduleEntry l)
    {
        if (Tabs is not { } tabs) return;
        await tabs.Calendar.HandleNotesAndFiles(l, _popups);
        await Load();
    }
}

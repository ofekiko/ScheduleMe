using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "בית" של המורה: ברכה ותאריך, השיעור הבא, השיעורים של היום,
/// כמה נשאר לגבות, כמה שיעורים השבוע, ומי נרשם לאחרונה (עם חיוג ווואטסאפ).
/// </summary>
public class TeacherHomePage : ContentPage
{
    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");
    private const int SignupDays = 14; // "נרשמו לאחרונה" - שבועיים אחורה

    private readonly PopupHost _popups = new();
    private readonly Label _greeting = new() { FontSize = 24, TextColor = Theme.Text };
    private readonly Label _date = new() { FontSize = Theme.FontSmall, TextColor = Theme.TextMuted };
    private readonly VerticalStackLayout _cards = new() { Spacing = 12 };

    public TeacherHomePage()
    {
        Title = "בית";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        NavigationPage.SetHasNavigationBar(this, false);

        var body = new VerticalStackLayout
        {
            Padding = new Thickness(16, 18, 16, 28),
            Spacing = 12,
            Children = { new VerticalStackLayout { Spacing = 2, Children = { _greeting, _date } }, _cards }
        };
        var refresh = new RefreshView { Content = new ScrollView { Content = body }, RefreshColor = Theme.Primary };
        refresh.Refreshing += async (s, e) => { await Load(); refresh.IsRefreshing = false; };

        // הסרגל העליון כמו אצל התלמיד: ☰ מימין (תלמידים, הודעות, הגדרות), ScheduleMe באמצע, אייקון פרופיל משמאל
        var bar = Theme.FloatingBar(TeacherMenu.Burger(this), "ScheduleMe", Theme.Avatar());

        var layout = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        layout.Add(bar, 0, 0);
        layout.Add(refresh, 0, 1);
        Content = new Grid { Children = { layout, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _ = AppLog.FlushPendingCrash(); // קריסה מההפעלה הקודמת, אם הייתה
        await Load();
        _watcher.Start(Load); // שינוי ביומן (גם מטלפון אחר) - המסך מתעדכן לבד
    }

    private readonly ScheduleWatcher _watcher = new();

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _watcher.Stop();
    }

    private TeacherTabs? Tabs
    {
        get
        {
            Element? e = Parent;
            while (e != null && e is not TeacherTabs) e = e.Parent;
            return e as TeacherTabs;
        }
    }

    // ---------------- טעינה ----------------

    private sealed record Signup(string Uid, DateTime When, StudentModel Student);

    // שורה ב"נרשמו לאחרונה" כמו שמוצגת: נשמרת במכשיר יחד עם שאר המסך
    private sealed class SignupRow
    {
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "";
        public DateTime When { get; set; }
        public string? Phone { get; set; }
    }

    // תמונת מצב של המסך האחרון, שמורה במכשיר: בפתיחה מציירים אותה מיד ומרעננים מהשרת ברקע (כמו אצל התלמיד)
    private sealed class Snapshot
    {
        public List<ScheduleEntry> Week { get; set; } = new();
        public decimal? DebtSum { get; set; }
        public int DebtLessons { get; set; }
        public List<SignupRow> Signups { get; set; } = new();
        public List<RecurringRequest> Requests { get; set; } = new();
        public MonthSummaryResult? Month { get; set; }
    }

    public static string SnapshotKey(string uid) => $"teacher_home_{uid}";
    private string? _shownJson;   // מה שמצויר עכשיו, כדי לא לצייר שוב את אותו הדבר
    private Snapshot? _shown;
    private Task? _loading;

    private Snapshot? ReadSnapshot()
    {
        try
        {
            if (FirebaseService.CurrentUid is not { } uid) return null;
            string json = Preferences.Default.Get(SnapshotKey(uid), "");
            return json.Length == 0 ? null : System.Text.Json.JsonSerializer.Deserialize<Snapshot>(json);
        }
        catch (Exception ex) { AppLog.Error("TeacherHome.Snapshot", ex); return null; }
    }

    private void SaveSnapshot(Snapshot snap)
    {
        try
        {
            if (FirebaseService.CurrentUid is { } uid)
                Preferences.Default.Set(SnapshotKey(uid), System.Text.Json.JsonSerializer.Serialize(snap));
        }
        catch (Exception ex) { AppLog.Error("TeacherHome.SaveSnapshot", ex); }
    }

    // פתיחה של הטאב ומשיכה לרענון יכולות לקרות יחד: טעינה אחת בכל פעם
    private Task Load()
    {
        if (_loading is { IsCompleted: false }) return _loading;
        return _loading = LoadCore();
    }

    private async Task LoadCore()
    {
        if (_shown == null && ReadSnapshot() is { } saved) Paint(saved, debtLoading: true);
        if (_shown == null && _cards.Children.Count == 0)
            _cards.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 60, 0, 0) });

        DateTime today = IsraelTime.Today;
        DateTime weekStart = today.AddDays(-(int)today.DayOfWeek);
        var scheduleTask = CloudFunctions.GetSchedule(weekStart, weekStart.AddDays(6));
        var debtTask = LoadDebt();
        var signupsTask = LoadSignups();
        var requestsTask = Safe("Requests", CloudFunctions.AdminRecurringRequests);
        var monthTask = Safe("Month", () => CloudFunctions.AdminMonthSummary());

        List<ScheduleEntry>? week = null;
        try
        {
            var result = await scheduleTask;
            week = result.Days.Values.SelectMany(d => d).Where(l => !l.IsBlock && !l.IsHold)
                .OrderBy(l => l.DateString + l.StartTimeString).ToList();
        }
        catch (Exception ex) { AppLog.Error("TeacherHome.Schedule", ex); }

        if (week == null)
        {
            // אין רשת אבל המסך השמור כבר מוצג: משאירים אותו במקום להחליף בהודעת שגיאה
            if (_shown != null) return;
            PaintGreeting(null);
            _cards.Children.Clear();
            _cards.Children.Add(ErrorCard());
            return;
        }

        // היומן מגיע ראשון ומוצג מיד; החוב והנרשמים (איטיים יותר) מתעדכנים כשהם מגיעים
        var snap = new Snapshot { Week = week, DebtSum = _shown?.DebtSum, DebtLessons = _shown?.DebtLessons ?? 0, Signups = _shown?.Signups ?? new(),
                                  Requests = _shown?.Requests ?? new(), Month = _shown?.Month };
        Paint(snap, debtLoading: true);

        var debt = await debtTask;
        var signups = await signupsTask;
        if (debt is { } d) { snap.DebtSum = d.Sum; snap.DebtLessons = d.Lessons; }
        if (signups != null) snap.Signups = signups.Select(ToRow).ToList();
        var requests = await requestsTask;
        var month = await monthTask;
        if (requests != null) snap.Requests = requests;
        if (month != null) snap.Month = month;
        Paint(snap, debtLoading: false);
        if (debt != null && signups != null && requests != null && month != null) SaveSnapshot(snap);
    }

    private static async Task<T?> Safe<T>(string what, Func<Task<T>> load) where T : class
    {
        try { return await load(); }
        catch (Exception ex) { AppLog.Error($"TeacherHome.{what}", ex); return null; }
    }

    private void Paint(Snapshot snap, bool debtLoading)
    {
        string json = System.Text.Json.JsonSerializer.Serialize(snap) + debtLoading;
        _shown = snap;
        if (json == _shownJson) return;
        _shownJson = json;

        DateTime today = IsraelTime.Today;
        string todayKey = today.ToString("yyyy-MM-dd");
        var week = snap.Week;
        PaintGreeting(week.Count(l => l.DateString == todayKey));
        _cards.Children.Clear();

        var todays = week.Where(l => l.DateString == todayKey).ToList();
        var next = week.FirstOrDefault(l => End(l) > IsraelTime.Now);
        foreach (var r in snap.Requests) _cards.Children.Add(RequestCard(r));
        _cards.Children.Add(next != null ? NextLessonCard(next) : MessageCard("השיעור הבא", "אין עוד שיעורים השבוע."));
        _cards.Children.Add(TodayCard(todays));

        var stats = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 12 };
        stats.Add(DebtCard(snap.DebtSum is { } sum ? (sum, snap.DebtLessons) : null, debtLoading), 0, 0);
        stats.Add(WeekCard(week), 1, 0);
        _cards.Children.Add(stats);

        if (snap.Month != null) _cards.Children.Add(MonthCard(snap.Month));
        if (snap.Signups.Count > 0) _cards.Children.Add(SignupsCard(snap.Signups));
    }

    private static readonly string[] HebrewDays = { "ראשון", "שני", "שלישי", "רביעי", "חמישי", "שישי", "שבת" };

    /// <summary>בקשה של תלמיד לשיעור קבוע: מתי, ממתי, אילו שבועות כבר תפוסים, ואישור / דחייה.</summary>
    private View RequestCard(RecurringRequest r)
    {
        string from = DateTime.Parse(r.FromDate).ToString("d/M");
        var stack = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                CardHead("event_repeat", "בקשה לשיעור קבוע"),
                new Label { Text = r.StudentName, FontSize = Theme.FontBody, TextColor = Theme.Text, Margin = new Thickness(0, 6, 0, 0) },
                Small($"כל יום {HebrewDays[r.DayOfWeek % 7]} · {r.StartTime} · {StudentCalendarPage.DurationText(r.DurationMinutes)}" + (r.Subject.Length > 0 ? $" · {r.Subject}" : "")),
                Small($"מתחיל מ-{from}")
            }
        };
        if (r.Blocked != null)
            stack.Children.Add(Theme.Banner("block", $"אי אפשר לאשר: {r.Blocked}.", Theme.DangerSoft, Theme.DangerText).Also(b => b.Margin = new Thickness(0, 6, 0, 0)));
        else if (r.SkipDates.Count > 0)
        {
            string dates = string.Join(", ", r.SkipDates.Select(d => DateTime.Parse(d).ToString("d/M")));
            string text = r.SkipDates.Count == 1
                ? $"ב-{dates} השעה הזו כבר תפוסה. השיעור הקבוע לא ייקבע בשבוע הזה."
                : $"ב-{dates} השעה הזו כבר תפוסה. השיעור הקבוע לא ייקבע בשבועות האלה.";
            stack.Children.Add(Theme.Banner("info", text, Theme.WarningSoft, Theme.Warning).Also(b => b.Margin = new Thickness(0, 6, 0, 0)));
        }
        var buttons = new Grid { ColumnDefinitions = { new(GridLength.Star), new(new GridLength(1.4, GridUnitType.Star)) }, ColumnSpacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        buttons.Add(SmallButton("דחייה", Theme.ButtonBg, Theme.ButtonText, () => Respond(r, false)), 0, 0);
        var approve = SmallButton("אישור", Theme.Primary, Theme.OnPrimary, () => Respond(r, true));
        if (r.Blocked != null) { approve.IsEnabled = false; approve.Opacity = 0.45; }
        buttons.Add(approve, 1, 0);
        stack.Children.Add(buttons);
        return Theme.Card(stack, new Thickness(16, 12));
    }

    private async Task Respond(RecurringRequest r, bool approve)
    {
        if (!approve && !await _popups.ShowConfirm("דחיית הבקשה", $"{r.StudentName} יקבל/תקבל הודעה שהשיעור הקבוע לא אושר. השיעור שכבר נקבע נשאר.", "דחייה", "ביטול"))
            return;
        try
        {
            using (_popups.Busy(approve ? "מאשר..." : "דוחה...")) await CloudFunctions.AdminRespondRecurring(r.Id, approve);
            if (approve) await _popups.ShowAlert("השיעור הקבוע נקבע", $"{r.StudentName}, כל יום {HebrewDays[r.DayOfWeek % 7]} בשעה {r.StartTime}, החל מ-{DateTime.Parse(r.FromDate):d/M}. נשלחה הודעה.", "הבנתי");
        }
        catch (CloudFunctionException ex) { await _popups.ShowAlert("לא הצלחנו", ex.Message, "סגירה"); }
        await Load();
    }

    /// <summary>"החודש": שש משבצות עם השוואה לחודש הקודם. לחיצה פותחת את הסיכום המלא.</summary>
    private View MonthCard(MonthSummaryResult m)
    {
        string title = m.Ongoing ? $"{m.Current.Title.Split(' ')[0]} עד עכשיו" : m.Current.Title;
        var stack = new VerticalStackLayout
        {
            Spacing = 10,
            Children = { CardHead("insights", title, "לתשלומים", () => Tabs?.ShowPayments()), MonthlySummaryPage.Tiles(m) }
        };
        return Theme.Card(stack, new Thickness(12, 12)).OnTap(() => _ = Navigation.PushAsync(new MonthlySummaryPage(null, m)));
    }

    private static SignupRow ToRow(Signup s)
    {
        var st = s.Student;
        var kids = st.KidList.Select(k => k.Value.FullName).ToList();
        string kind = st.IsParent || kids.Count > 0
            ? "הורה" + (kids.Count > 0 ? " · " + string.Join(", ", kids) : "")
            : "תלמיד/ה" + (string.IsNullOrWhiteSpace(st.Grade) ? "" : $" · כיתה {st.Grade}");
        return new SignupRow { Name = string.IsNullOrWhiteSpace(st.FullName) ? "(בלי שם)" : st.FullName, Kind = kind, When = s.When, Phone = st.Phone };
    }

    /// <summary>כמה עוד לא שולם (מתחילת המעקב, כמו במסך החובות), או null אם נכשל.</summary>
    private static async Task<(decimal Sum, int Lessons)?> LoadDebt()
    {
        try
        {
            var settings = await FirebaseService.Db.Child("Settings").Child("Payments").OnceSingleAsync<PaymentSettings>();
            DateTime from = DateTime.TryParse(settings?.StartDate, out var start) ? start : IsraelTime.Today.AddMonths(-3);
            var result = await CloudFunctions.AdminPayments(from, IsraelTime.Today);
            var unpaid = result.Rows.Where(r => !r.Paid).ToList();
            return (unpaid.Sum(r => r.Price), unpaid.Count);
        }
        catch (Exception ex) { AppLog.Error("TeacherHome.Debt", ex); return null; }
    }

    /// <summary>מי נרשם בשבועיים האחרונים (/Signups/{uid} = זמן ההרשמה, נכתב בשרת ב-onStudentCreated).</summary>
    private static async Task<List<Signup>?> LoadSignups()
    {
        try
        {
            var since = DateTimeOffset.UtcNow.AddDays(-SignupDays).ToUnixTimeMilliseconds();
            var recent = (await FirebaseService.Db.Child("Signups").OnceAsync<long>())
                .Where(s => s.Object >= since)
                .OrderByDescending(s => s.Object)
                .Take(5).ToList();
            var students = await Task.WhenAll(recent.Select(async s =>
            {
                var st = await FirebaseService.Db.Child("Students").Child(s.Key).OnceSingleAsync<StudentModel>();
                return st == null ? null : new Signup(s.Key, IsraelTime.FromUnixMs(s.Object), st);
            }));
            return students.Where(s => s != null).Select(s => s!).ToList();
        }
        catch (Exception ex) { AppLog.Error("TeacherHome.Signups", ex); return null; }
    }

    private void PaintGreeting(int? todayCount)
    {
        var now = IsraelTime.Now;
        string hello = now.Hour >= 5 && now.Hour < 12 ? "בוקר טוב" : now.Hour >= 12 && now.Hour < 17 ? "צהריים טובים" : "ערב טוב";
        _greeting.Text = $"{hello}, אופק";
        string count = todayCount switch { null => "", 0 => " · אין שיעורים היום", 1 => " · שיעור אחד היום", _ => $" · {todayCount} שיעורים היום" };
        _date.Text = now.ToString("dddd, d בMMMM", Hebrew) + count;
    }

    // ---------------- כרטיסים ----------------

    private static DateTime Start(ScheduleEntry l) => DateTime.Parse(l.DateString).Add(TimeSpan.Parse(l.StartTimeString));
    private static DateTime End(ScheduleEntry l) => Start(l).AddMinutes(l.DurationMinutes);
    private static string Who(ScheduleEntry l) => string.IsNullOrWhiteSpace(l.StudentName) ? "תלמיד/ה" : l.StudentName!;
    private static string Name(ScheduleEntry l) => string.IsNullOrWhiteSpace(l.Subject) ? Who(l) : $"{Who(l)} · {l.Subject}";

    private static Label Small(string text, Color? color = null) =>
        new() { Text = text, FontSize = Theme.FontSmall, TextColor = color ?? Theme.TextMuted, LineBreakMode = LineBreakMode.WordWrap };

    private static Grid CardHead(string icon, string title, string? link = null, Action? onLink = null)
    {
        var head = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        head.Add(Theme.Meta(icon, title, Theme.Slate), 0, 0);
        if (link != null && onLink != null)
            head.Add(new Label { Text = link, FontSize = Theme.FontSmall, TextColor = Theme.ButtonText, VerticalOptions = LayoutOptions.Center }.OnTap(onLink), 1, 0);
        return head;
    }

    private static Button SmallButton(string text, Color bg, Color fg, Func<Task> onClick)
    {
        var b = new Button { Text = text, BackgroundColor = bg, TextColor = fg, CornerRadius = 12, FontSize = 15, HeightRequest = 44, Padding = new Thickness(6, 0) };
        b.Clicked += async (s, e) => { try { await onClick(); } catch (Exception ex) { AppLog.Error($"TeacherHome.{text}", ex); } };
        return b;
    }

    /// <summary>"עכשיו" / "בעוד 40 דקות" / "בעוד 3 שעות" / "מחר" / "יום שלישי".</summary>
    private static string When(ScheduleEntry l)
    {
        var now = IsraelTime.Now;
        DateTime start = Start(l);
        if (start <= now) return "עכשיו";
        if (start.Date == now.Date)
        {
            var left = start - now;
            return left.TotalMinutes < 60 ? $"בעוד {Math.Max(1, (int)left.TotalMinutes)} דקות"
                : left.TotalHours < 2 ? "בעוד שעה" : $"בעוד {(int)left.TotalHours} שעות";
        }
        return start.Date == now.Date.AddDays(1) ? "מחר" : start.ToString("dddd", Hebrew);
    }

    /// <summary>הכרטיס הבולט: הדרגה אינדיגו-סגול, השיעור הבא, וכפתורים (פרטים · ניווט/הצטרפות · הודעה).</summary>
    private View NextLessonCard(ScheduleEntry l)
    {
        var faded = Theme.HeroFaded;
        var head = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        head.Add(new Label { Text = "השיעור הבא", FontSize = Theme.FontSmall, TextColor = faded, VerticalOptions = LayoutOptions.Center }, 0, 0);
        head.Add(Theme.HeroTag(When(l)), 1, 0);

        var info = new List<string> { l.IsOnline ? "אונליין" : "פרונטלי" };
        if (l.IsRecurring) info.Add("שיעור קבוע");
        var infoText = new FormattedString();
        infoText.Spans.Add(new Span { Text = LessonDetailsView.TimeRange(l), TextColor = Theme.HeroTime });
        infoText.Spans.Add(new Span { Text = " · " + string.Join(" · ", info), TextColor = faded });

        async void Run(Func<Task> action, string name) { try { await action(); } catch (Exception ex) { AppLog.Error($"TeacherHome.{name}", ex); } }
        var buttons = new Grid { ColumnSpacing = 8 };
        void AddButton(View b) { buttons.ColumnDefinitions.Add(new(GridLength.Star)); buttons.Add(b, buttons.ColumnDefinitions.Count - 1, 0); }
        AddButton(Theme.HeroButton("פרטים", "info", true, () => Run(() => Open(l), "Details")));
        if (l.IsOnline && !string.IsNullOrEmpty(l.OnlineLink) && Start(l).Date == IsraelTime.Today)
            AddButton(Theme.HeroButton("הצטרפות", "videocam", false, () => Run(() => Launcher.OpenAsync(new Uri(l.OnlineLink!)), "Join")));
        else if (!l.IsOnline && !string.IsNullOrWhiteSpace(l.StudentAddress))
            AddButton(Theme.HeroButton("ניווט", "navigation", false, () => Run(() => Launcher.OpenAsync($"https://waze.com/ul?q={Uri.EscapeDataString(l.StudentAddress!)}&navigate=yes"), "Waze")));
        if (PaymentsPage.WhatsAppNumber(l.StudentPhone) is { } number)
            AddButton(Theme.HeroButton("הודעה", "chat", false, () => Run(() => Launcher.OpenAsync($"https://wa.me/{number}"), "WhatsApp")));

        return Theme.HeroCard(new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                head,
                new Label { Text = Name(l), FontSize = 22, TextColor = Theme.HeroText, Margin = new Thickness(0, 2, 0, 0) },
                new Label { FormattedText = infoText, FontSize = Theme.FontSmall },
                new ContentView { Content = buttons, Margin = new Thickness(0, 6, 0, 0) }
            }
        });
    }

    private View TodayCard(List<ScheduleEntry> lessons)
    {
        var stack = new VerticalStackLayout { Spacing = 0, Children = { CardHead("event", "היום", "ליומן", () => Tabs?.ShowCalendar()) } };
        if (lessons.Count == 0)
        {
            stack.Children.Add(Small("אין שיעורים היום.").Also(l => l.Margin = new Thickness(0, 10, 0, 2)));
            return Theme.Card(stack, new Thickness(16, 12));
        }
        foreach (var l in lessons)
        {
            bool done = End(l) <= IsraelTime.Now;
            var row = new Grid
            {
                ColumnDefinitions = { new(new GridLength(52)), new(GridLength.Star), new(GridLength.Auto) },
                ColumnSpacing = 8, Padding = new Thickness(0, 11)
            };
            Color fg = done ? Theme.TextFaint : Theme.Text;
            row.Add(new Label { Text = l.StartTimeString, FontSize = Theme.FontBody, TextColor = fg, VerticalOptions = LayoutOptions.Center }, 0, 0);
            row.Add(new Label { Text = Name(l), FontSize = Theme.FontBody, TextColor = fg, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation }, 1, 0);
            row.Add(done ? Small("הסתיים", Theme.TextFaint).Also(x => x.VerticalOptions = LayoutOptions.Center)
                         : Theme.Icon(l.IsOnline ? "videocam" : "home", Theme.Slate, 20), 2, 0);
            var captured = l;
            row.OnTap(() => _ = Open(captured));
            stack.Children.Add(new BoxView { HeightRequest = 1, Color = Theme.Line, Margin = new Thickness(0, 6, 0, 0) });
            stack.Children.Add(row);
        }
        return Theme.Card(stack, new Thickness(16, 12, 16, 4));
    }

    private View DebtCard((decimal Sum, int Lessons)? debt, bool loading)
    {
        string value = debt is { } d ? $"₪{d.Sum:#,0.##}" : "–";
        string sub = debt is { } x ? (x.Lessons == 0 ? "הכול שולם" : x.Lessons == 1 ? "שיעור אחד" : $"{x.Lessons} שיעורים") : loading ? "טוען…" : "לא נטען";
        return StatCard("payments", "לגבייה", value, sub, () => Tabs?.ShowPayments());
    }

    private View WeekCard(List<ScheduleEntry> week)
    {
        double hours = week.Sum(l => l.DurationMinutes) / 60.0;
        string value = week.Count == 1 ? "שיעור אחד" : $"{week.Count} שיעורים";
        return StatCard("bar_chart", "השבוע", value, $"{hours:0.#} שעות", () => Tabs?.ShowCalendar());
    }

    private static View StatCard(string icon, string title, string value, string sub, Action onTap) =>
        Theme.Card(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Meta(icon, title, Theme.Slate),
                new Label { Text = value, FontSize = 22, TextColor = Theme.Text, Margin = new Thickness(0, 4, 0, 0) },
                Small(sub)
            }
        }, new Thickness(16, 12)).OnTap(onTap);

    private View SignupsCard(List<SignupRow> signups)
    {
        var stack = new VerticalStackLayout { Spacing = 0, Children = { CardHead("person_add", "נרשמו לאחרונה") } };
        foreach (var s in signups)
        {
            var row = new Grid
            {
                ColumnDefinitions = { new(GridLength.Star), new(new GridLength(40)), new(new GridLength(40)) },
                Padding = new Thickness(0, 10)
            };
            row.Add(new VerticalStackLayout
            {
                Spacing = 1,
                Children =
                {
                    new Label { Text = s.Name, FontSize = Theme.FontBody, TextColor = Theme.Text },
                    Small($"{s.Kind} · {Ago(s.When)}")
                }
            }, 0, 0);
            if (!string.IsNullOrWhiteSpace(s.Phone))
            {
                string phone = s.Phone;
                row.Add(IconButton("call", "חיוג", () => PhoneDialer.Open(phone)), 1, 0);
                if (PaymentsPage.WhatsAppNumber(phone) is { } number)
                    row.Add(IconButton("chat", "וואטסאפ", () => _ = Launcher.OpenAsync($"https://wa.me/{number}")), 2, 0);
            }
            stack.Children.Add(new BoxView { HeightRequest = 1, Color = Theme.Line, Margin = new Thickness(0, 6, 0, 0) });
            stack.Children.Add(row);
        }
        return Theme.Card(stack, new Thickness(16, 12, 16, 4));
    }

    private View IconButton(string icon, string name, Action onTap)
    {
        var view = Theme.Icon(icon, Theme.Slate, 22);
        view.HorizontalOptions = LayoutOptions.Center;
        view.VerticalOptions = LayoutOptions.Center;
        SemanticProperties.SetDescription(view, name);
        return view.OnTap(() =>
        {
            try { onTap(); }
            catch (Exception ex) { AppLog.Error($"TeacherHome.{name}", ex); _ = _popups.ShowAlert("לא נפתח", "נסה שוב.", "סגירה"); }
        });
    }

    private static string Ago(DateTime when)
    {
        int days = (IsraelTime.Today - when.Date).Days;
        return days <= 0 ? "היום" : days == 1 ? "אתמול" : $"לפני {days} ימים";
    }

    private View MessageCard(string title, string text) =>
        Theme.Card(new VerticalStackLayout { Spacing = 8, Children = { Theme.Meta("schedule", title, Theme.Slate), Small(text) } }, new Thickness(16, 14));

    private View ErrorCard() =>
        Theme.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children = { Small("לא הצלחנו לטעון את היומן. בדוק את החיבור."), SmallButton("נסה שוב", Theme.ButtonBg, Theme.ButtonText, Load) }
        }, new Thickness(16, 14));

    private async Task Open(ScheduleEntry l)
    {
        if (Tabs is { } tabs) await tabs.OpenInCalendar(l);
    }
}

internal static class ViewExtensions
{
    public static T Also<T>(this T view, Action<T> change) { change(view); return view; }
}

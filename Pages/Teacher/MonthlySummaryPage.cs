using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// סיכום חודשי למורה: שיעורים, שעות, הכנסה, לא שולם, ביטולים ותלמידים - בהשוואה לחודש הקודם,
/// ופירוט לפי תלמיד, לפי מקצוע וביטולים. נפתח מכרטיס "החודש" בבית ומהתשלומים.
/// </summary>
public class MonthlySummaryPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _body = new() { Spacing = 12 };
    private readonly Label _title = new() { FontSize = 18, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center };
    private readonly Label _next;
    private DateTime _month;

    public MonthlySummaryPage(DateTime? month = null, MonthSummaryResult? preloaded = null)
    {
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        NavigationPage.SetHasNavigationBar(this, false);
        _month = new DateTime((month ?? IsraelTime.Today).Year, (month ?? IsraelTime.Today).Month, 1);

        var back = Theme.BarTile("arrow_forward").OnTap(() => _ = Navigation.PopAsync());
        var bar = Theme.FloatingBar(back, "סיכום חודשי", null);

        var prev = Theme.Icon("chevron_right", Theme.Slate, 28).OnTap(() => Go(-1));
        _next = Theme.Icon("chevron_left", Theme.Slate, 28).OnTap(() => Go(1));
        var nav = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, Padding = new Thickness(16, 12, 16, 0) };
        nav.Add(prev, 0);
        nav.Add(_title, 1);
        nav.Add(_next, 2);

        var page = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star) } };
        page.Add(bar, 0, 0);
        page.Add(nav, 0, 1);
        page.Add(new ScrollView { Content = new VerticalStackLayout { Padding = new Thickness(16, 12, 16, 28), Children = { _body } } }, 0, 2);
        Content = new Grid { Children = { page, _popups } };

        if (preloaded != null) Paint(preloaded);
        else _ = Load();
    }

    private void Go(int delta)
    {
        var target = _month.AddMonths(delta);
        if (target > IsraelTime.Today) return;
        _month = target;
        _ = Load();
    }

    private async Task Load()
    {
        _title.Text = MonthTitle(_month);
        _next.Opacity = _month.AddMonths(1) > IsraelTime.Today ? 0.25 : 1;
        _body.Children.Clear();
        _body.Children.Add(new Controls.GradientSpinner { Margin = new Thickness(0, 40, 0, 0) });
        try
        {
            var result = await CloudFunctions.AdminMonthSummary(_month.ToString("yyyy-MM"));
            if (result != null && result.Current.Month == _month.ToString("yyyy-MM")) Paint(result);
        }
        catch (Exception ex)
        {
            AppLog.Error("MonthlySummary.Load", ex);
            _body.Children.Clear();
            _body.Children.Add(Theme.Card(Small("לא הצלחנו לטעון את הסיכום. בדקו את החיבור ונסו שוב."), new Thickness(16, 14)));
        }
    }

    private static string MonthTitle(DateTime m) => m.ToString("MMMM yyyy", new System.Globalization.CultureInfo("he-IL"));

    private void Paint(MonthSummaryResult r)
    {
        var c = r.Current;
        _title.Text = c.Title + (r.Ongoing ? " · עד עכשיו" : "");
        _next.Opacity = _month.AddMonths(1) > IsraelTime.Today ? 0.25 : 1;
        _body.Children.Clear();

        _body.Children.Add(Theme.Card(Tiles(r), new Thickness(12)));

        // לפי תלמיד
        var students = new VerticalStackLayout { Spacing = 0, Children = { Head("person", "לפי תלמיד") } };
        if (c.ByStudent.Count == 0) students.Children.Add(Small("אין שיעורים בחודש הזה.").Also(l => l.Margin = new Thickness(0, 8, 0, 4)));
        double maxAmount = c.ByStudent.Select(s => s.Amount).DefaultIfEmpty(0).Max();
        foreach (var s in c.ByStudent)
            students.Children.Add(Line($"{s.Name} · {LessonsText(s.Lessons)}", Money(s.Amount), maxAmount > 0 ? s.Amount / maxAmount : 0));
        _body.Children.Add(Theme.Card(students, new Thickness(16, 12, 16, 8)));

        // לפי מקצוע
        var subjects = new VerticalStackLayout { Spacing = 0, Children = { Head("menu_book", "לפי מקצוע") } };
        int maxLessons = c.BySubject.Select(s => s.Lessons).DefaultIfEmpty(0).Max();
        foreach (var s in c.BySubject)
            subjects.Children.Add(Line(s.Subject, LessonsText(s.Lessons), maxLessons > 0 ? (double)s.Lessons / maxLessons : 0));
        if (c.Partial) subjects.Children.Add(Small("חלק מהשיעורים של החודש הזה כבר בארכיון, בלי פירוט לפי מקצוע.").Also(l => l.Margin = new Thickness(0, 6, 0, 4)));
        else if (c.BySubject.Count == 0) subjects.Children.Add(Small("אין שיעורים בחודש הזה.").Also(l => l.Margin = new Thickness(0, 8, 0, 4)));
        _body.Children.Add(Theme.Card(subjects, new Thickness(16, 12, 16, 8)));

        // ביטולים
        var cancels = new VerticalStackLayout { Spacing = 0, Children = { Head("event_busy", "ביטולים") } };
        cancels.Children.Add(Line("בזמן", $"{c.Cancellations - c.LateCancellations}"));
        cancels.Children.Add(Line("מאוחר (עם תשלום)", c.LateCancellations == 0 ? "0" : $"{c.LateCancellations} · {Money(c.LateFees)}"));
        if (c.TeacherCancellations > 0) cancels.Children.Add(Line("מתוכם ביטלת את", $"{c.TeacherCancellations}"));
        cancels.Children.Add(Small("ביטולים נספרים מדצמבר 2026. מאוחר = פחות מ-6 שעות לפני השיעור.").Also(l => l.Margin = new Thickness(0, 6, 0, 4)));
        _body.Children.Add(Theme.Card(cancels, new Thickness(16, 12, 16, 8)));
    }

    // ---- חלקים משותפים לכרטיס "החודש" בבית ----

    internal static string Money(double v) => $"{v:#,0} ₪";
    private static string LessonsText(int n) => n == 1 ? "שיעור אחד" : $"{n} שיעורים";

    private static Label Small(string text, Color? color = null) =>
        new() { Text = text, FontSize = Theme.FontSmall, TextColor = color ?? Theme.TextMuted, LineBreakMode = LineBreakMode.WordWrap };

    private static View Head(string icon, string title) =>
        Theme.Meta(icon, title, Theme.Slate).Also(v => v.Margin = new Thickness(0, 0, 0, 4));

    /// <summary>שורה: טקסט מימין, ערך משמאל, ופס יחסי מתחת (אם share לא null).</summary>
    private static View Line(string text, string value, double? share = null)
    {
        var row = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, Padding = new Thickness(0, 8, 0, 8) };
        row.Add(new Label { Text = text, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.TailTruncation }, 0, 0);
        row.Add(new Label { Text = value, FontSize = Theme.FontBody, TextColor = Theme.TextMuted }, 1, 0);
        if (share is { } s)
        {
            var track = new Grid { HeightRequest = 6, Margin = new Thickness(0, 6, 0, 0), ColumnDefinitions = { new(new GridLength(Math.Max(s, 0.02), GridUnitType.Star)), new(new GridLength(Math.Max(1 - s, 0), GridUnitType.Star)) } };
            track.Add(new Border { BackgroundColor = Theme.Line, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 3 } }.Also(b => Grid.SetColumnSpan(b, 2)), 0, 0);
            track.Add(new Border { BackgroundColor = Theme.Navy, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 3 } }, 0, 0);
            row.RowDefinitions.Add(new(GridLength.Auto));
            row.RowDefinitions.Add(new(GridLength.Auto));
            row.Add(track, 0, 1);
            Grid.SetColumnSpan(track, 2);
        }
        return new VerticalStackLayout { Children = { new BoxView { HeightRequest = 1, Color = Theme.Line }, row } };
    }

    /// <summary>שש המשבצות: שיעורים, שעות, הכנסה, לא שולם, ביטולים, תלמידים פעילים - עם השוואה לחודש הקודם.</summary>
    internal static View Tiles(MonthSummaryResult r)
    {
        var c = r.Current;
        var p = r.Previous;
        string prevName = p.Title.Split(' ')[0];
        double hours = c.Minutes / 60.0, prevHours = p.Minutes / 60.0;

        bool compare = p.Lessons > 0; // בלי שיעורים בחודש הקודם (למשל לפני שהאפליקציה התחילה) - אין למה להשוות
        (string Text, Color Color) Diff(double d, string unit = "")
        {
            if (!compare) return ("", Theme.TextMuted);
            if (Math.Abs(d) < 0.05) return ($"כמו ב{prevName}", Theme.TextMuted);
            string n = $"{Math.Abs(d):0.#}{unit}";
            return d > 0 ? ($"+{n} מ{prevName}", Theme.Success) : ($"−{n} מ{prevName}", Theme.Warning);
        }
        var income = p.Income > 0 ? Diff(Math.Round((c.Income - p.Income) / p.Income * 100), "%") : ("", Theme.TextMuted);
        int unpaidCount = c.UnpaidStudents.Count;

        var tiles = new (string Title, string Value, (string Text, Color Color) Sub)[]
        {
            ("שיעורים", $"{c.Lessons}", Diff(c.Lessons - p.Lessons)),
            ("שעות", $"{hours:0.#}", Diff(hours - prevHours)),
            ("הכנסה", Money(c.Income), income),
            ("לא שולם", Money(c.Unpaid), (unpaidCount == 0 ? "הכל שולם" : unpaidCount == 1 ? "תלמיד אחד" : $"{unpaidCount} תלמידים", Theme.TextMuted)),
            ("ביטולים", $"{c.Cancellations}", (c.LateCancellations == 0 ? "אין מאוחרים" : c.LateCancellations == 1 ? "1 מאוחר" : $"{c.LateCancellations} מאוחרים",
                                               c.LateCancellations > 0 ? Theme.Warning : Theme.TextMuted)),
            ("תלמידים פעילים", $"{c.ActiveStudents}", (c.NewStudents == 0 ? "" : c.NewStudents == 1 ? "תלמיד חדש" : $"{c.NewStudents} חדשים", Theme.Success))
        };

        var grid = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 8, RowSpacing = 8 };
        for (int i = 0; i < tiles.Length; i++)
        {
            var t = tiles[i];
            if (grid.RowDefinitions.Count <= i / 2) grid.RowDefinitions.Add(new(GridLength.Auto));
            var stack = new VerticalStackLayout
            {
                Spacing = 1,
                Children =
                {
                    new Label { Text = t.Title, FontSize = 12, TextColor = Theme.TextMuted },
                    new Label { Text = t.Value, FontSize = 19, TextColor = Theme.Text }
                }
            };
            if (t.Sub.Text.Length > 0) stack.Children.Add(new Label { Text = t.Sub.Text, FontSize = 12, TextColor = t.Sub.Color });
            grid.Add(new Border
            {
                BackgroundColor = Theme.Page, StrokeThickness = 0, Padding = new Thickness(10, 8),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 11 }, Content = stack
            }, i % 2, i / 2);
        }
        return grid;
    }
}

using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// "תלמידים" (מתפריט הצד של המורה): כל מי שרשום, עם חיפוש לפי שם או טלפון.
/// בכל שורה: שם, כיתה ויחידות, טלפון, וכפתורי וואטסאפ וחיוג. בהורה - גם הילדים.
/// לחיצה על השורה פותחת את כל הפרטים (אימייל, כתובת, ילדים).
/// </summary>
public class StudentsPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _list = new() { Spacing = 10 };
    private readonly Entry _search = new() { Placeholder = "חיפוש לפי שם או טלפון", FontSize = Theme.FontBody, BackgroundColor = Colors.Transparent };
    private List<StudentModel> _students = new();

    public StudentsPage()
    {
        Title = "תלמידים";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        _search.TextColor = Theme.Text;
        _search.PlaceholderColor = Theme.TextFaint;
        _search.TextChanged += (s, e) => Draw();

        var searchBox = new Border
        {
            BackgroundColor = Theme.Surface, Stroke = Theme.Line, StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(10, 0),
            Content = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 6,
                Children = { Theme.Icon("search", Theme.TextFaint, 20) }
            }
        };
        ((Grid)searchBox.Content).Add(_search, 1, 0);

        var refresh = new RefreshView
        {
            RefreshColor = Theme.Primary,
            Content = new ScrollView { Content = new VerticalStackLayout { Padding = new Thickness(16, 14, 16, 24), Spacing = 12, Children = { searchBox, _list } } }
        };
        refresh.Refreshing += async (s, e) => { await Load(); refresh.IsRefreshing = false; };
        Content = new Grid { Children = { refresh, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_students.Count == 0) await Load();
    }

    private async Task Load()
    {
        if (_students.Count == 0)
            _list.Children.Add(new GradientSpinner { Margin = new Thickness(0, 60, 0, 0) });
        try
        {
            var all = await FirebaseService.Db.Child("Students").OnceAsync<StudentModel>();
            _students = all.Where(s => s.Object != null).Select(s => { s.Object.Uid = s.Key; return s.Object; })
                .OrderBy(s => s.FullName ?? "", StringComparer.Create(new System.Globalization.CultureInfo("he-IL"), true)).ToList();
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentsPage.Load", ex);
            _list.Children.Clear();
            await _popups.ShowAlert("התלמידים לא נטענו", "נסה שוב.", "סגירה");
            return;
        }
        Title = $"תלמידים · {_students.Count}";
        Draw();
    }

    private static string Digits(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());

    private void Draw()
    {
        string q = (_search.Text ?? "").Trim();
        string qDigits = Digits(q);
        var shown = q.Length == 0 ? _students : _students.Where(s =>
            (s.FullName ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
            (s.Kids?.Values.Any(k => (k.FullName ?? "").Contains(q, StringComparison.OrdinalIgnoreCase)) ?? false) ||
            (qDigits.Length >= 3 && Digits(s.Phone).Contains(qDigits))).ToList();

        _list.Children.Clear();
        if (shown.Count == 0)
        {
            _list.Children.Add(new Label
            {
                Text = q.Length == 0 ? "עדיין אין תלמידים רשומים." : "לא נמצאו תלמידים.",
                FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 30, 0, 0)
            });
            return;
        }
        foreach (var s in shown) _list.Children.Add(Card(s));
    }

    private static string GradeText(string? grade, string? units) =>
        string.Join(" · ", new[] { grade, string.IsNullOrWhiteSpace(units) ? null : $"{units} יח\"ל" }.Where(x => !string.IsNullOrWhiteSpace(x)));

    private View Card(StudentModel s)
    {
        string name = string.IsNullOrWhiteSpace(s.FullName) ? "(בלי שם)" : s.FullName;
        var avatar = new Border
        {
            WidthRequest = 40, HeightRequest = 40, StrokeThickness = 0, BackgroundColor = Theme.PrimarySoft,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(), VerticalOptions = LayoutOptions.Center,
            Content = new Label { Text = name[..1], FontSize = 17, TextColor = Theme.ButtonText, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
        };

        var info = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
        info.Children.Add(new Label { Text = s.IsParent ? $"{name} (הורה)" : name, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.TailTruncation });
        string grade = s.IsParent ? "" : GradeText(s.Grade, s.Units);
        if (grade.Length > 0) info.Children.Add(new Label { Text = grade, FontSize = Theme.FontCaption, TextColor = Theme.TextMuted });
        if (!string.IsNullOrWhiteSpace(s.Phone))
            info.Children.Add(new Label { Text = $"⁦{s.Phone}⁩", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted });

        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10
        };
        row.Add(avatar, 0, 0);
        row.Add(info, 1, 0);
        var actions = new HorizontalStackLayout { Spacing = 6, VerticalOptions = LayoutOptions.Center };
        if (PaymentsPage.WhatsAppNumber(s.Phone) is { } number)
            actions.Children.Add(IconButton("chat", Theme.SuccessSoft, Theme.Success, () => Open($"https://wa.me/{number}")));
        if (!string.IsNullOrWhiteSpace(s.Phone))
        {
            string phone = s.Phone;
            actions.Children.Add(IconButton("call", Theme.PrimarySoft, Theme.Primary, () => Dial(phone)));
        }
        row.Add(actions, 2, 0);

        var stack = new VerticalStackLayout { Spacing = 8, Children = { row } };
        var kids = s.Kids?.Values.Where(k => !string.IsNullOrWhiteSpace(k.FullName)).ToList() ?? new();
        if (kids.Count > 0)
        {
            var chips = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, Margin = new Thickness(50, 0, 0, 0) };
            foreach (var k in kids)
            {
                string g = GradeText(k.Grade, k.Units);
                chips.Children.Add(new Border
                {
                    BackgroundColor = Theme.TakenBg, StrokeThickness = 0, Padding = new Thickness(9, 3), Margin = new Thickness(0, 0, 6, 4),
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                    Content = new Label { Text = g.Length > 0 ? $"{k.FullName} · {g}" : k.FullName, FontSize = Theme.FontCaption, TextColor = Theme.TextBody }
                });
            }
            stack.Children.Add(chips);
        }

        var card = Theme.Card(stack, new Thickness(14, 12));
        card.OnTap(() => _ = ShowDetails(s, name, kids));
        return card;
    }

    private static View IconButton(string icon, Color bg, Color fg, Action onTap) => new Border
    {
        WidthRequest = 40, HeightRequest = 40, BackgroundColor = bg, StrokeThickness = 0,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Content = Theme.Icon(icon, fg, 21)
    }.OnTap(onTap);

    private static void Open(string url) => _ = Launcher.OpenAsync(new Uri(url)).ContinueWith(t => { if (t.Exception != null) AppLog.Error("StudentsPage.Open", t.Exception); });

    private static void Dial(string phone)
    {
        try { PhoneDialer.Open(phone); }
        catch (Exception ex) { AppLog.Error("StudentsPage.Dial", ex); }
    }

    /// <summary>כל הפרטים של התלמיד/ההורה, עם וואטסאפ וחיוג למטה.</summary>
    private async Task ShowDetails(StudentModel s, string name, List<KidModel> kids)
    {
        var rows = new List<(string Icon, string Label, string Value)>();
        if (!string.IsNullOrWhiteSpace(s.Phone)) rows.Add(("call", "טלפון", $"⁦{s.Phone}⁩"));
        if (!string.IsNullOrWhiteSpace(s.Email)) rows.Add(("mail", "אימייל", s.Email));
        if (!string.IsNullOrWhiteSpace(s.Address)) rows.Add(("home", "כתובת", s.Address));
        if (!s.IsParent && GradeText(s.Grade, s.Units) is { Length: > 0 } g) rows.Add(("school", "כיתה", g));
        foreach (var k in kids) rows.Add(("person", "ילד/ה", GradeText(k.Grade, k.Units) is { Length: > 0 } kg ? $"{k.FullName} · {kg}" : k.FullName));

        var body = new VerticalStackLayout { Spacing = 0 };
        for (int i = 0; i < rows.Count; i++)
        {
            if (i > 0) body.Children.Add(new BoxView { HeightRequest = 1, Color = Theme.Line });
            var r = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(new GridLength(24)), new ColumnDefinition(new GridLength(64)), new ColumnDefinition(GridLength.Star) },
                ColumnSpacing = 12, Padding = new Thickness(0, 11)
            };
            r.Add(Theme.Icon(rows[i].Icon, Theme.Slate, 20), 0, 0);
            r.Add(new Label { Text = rows[i].Label, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, VerticalOptions = LayoutOptions.Center }, 1, 0);
            r.Add(new Label { Text = rows[i].Value, FontSize = Theme.FontBody, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.WordWrap }, 2, 0);
            body.Children.Add(r);
        }
        if (rows.Count == 0)
            body.Children.Add(new Label { Text = "אין פרטים נוספים.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, Margin = new Thickness(0, 11) });

        const string whatsapp = "וואטסאפ", call = "חיוג", delete = "מחיקת התלמיד";
        var actions = new List<PopupAction>();
        string? number = PaymentsPage.WhatsAppNumber(s.Phone);
        if (number != null) actions.Add(new PopupAction(whatsapp, Theme.SuccessSoft, Theme.Success, "chat"));
        if (!string.IsNullOrWhiteSpace(s.Phone)) actions.Add(new PopupAction(call, Icon: "call"));
        if (!string.IsNullOrEmpty(s.Uid)) actions.Add(new PopupAction(delete, Theme.DangerSoft, Theme.Danger, "delete"));

        string? choice = await _popups.ShowDetailsSheet(s.IsParent ? $"{name} (הורה)" : name, Theme.Card(body, new Thickness(14, 2)), "סגירה", actions.ToArray());
        if (choice == whatsapp && number != null) Open($"https://wa.me/{number}");
        else if (choice == call) Dial(s.Phone);
        else if (choice == delete) await Delete(s, name);
    }

    /// <summary>מחיקה מלאה: הפרטים, השיעורים העתידיים והחשבון עצמו (אחר כך אפשר להירשם שוב עם אותו מייל).</summary>
    private async Task Delete(StudentModel s, string name)
    {
        bool ok = await _popups.ShowConfirm($"למחוק את {name}?",
            "יימחקו הפרטים, החשבון, השיעורים העתידיים, הסיכומים והקבצים. שיעורים קבועים יופסקו מהיום. " +
            "שיעורים שכבר התקיימו יישארו בתשלומים. אי אפשר לבטל את המחיקה.", "כן, מחק", "ביטול");
        if (!ok) return;
        try
        {
            using (_popups.Busy("מוחק..."))
                await CloudFunctions.AdminDeleteStudent(s.Uid);
            PopupHost.Toast($"{name} נמחק/ה");
            _students.Remove(s);
            Title = $"תלמידים · {_students.Count}";
            Draw();
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentsPage.Delete", ex);
            await _popups.ShowAlert("לא נמחק", ex is CloudFunctionException ? ex.Message : "נסה שוב בעוד רגע.", "סגירה");
        }
    }
}

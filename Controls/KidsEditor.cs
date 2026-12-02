namespace OfekTutor.Controls;

/// <summary>ילד/ה בחשבון משפחתי (Students/{uid}/Kids/{kidId}).</summary>
public class KidModel
{
    public string FullName { get; set; } = "";
    public string? Grade { get; set; }
    public string? Units { get; set; }
}

/// <summary>
/// רשימת הילדים בחשבון משפחתי, לעריכה: שם, כיתה ויחידות לכל ילד, וכפתורי הוספה/הסרה.
/// משמש גם בהרשמה וגם בעמוד הפרופיל.
/// </summary>
public class KidsEditor : ContentView
{
    public static readonly string[] Grades = { "א'", "ב'", "ג'", "ד'", "ה'", "ו'", "ז'", "ח'", "ט'", "י'", "י\"א", "י\"ב" };
    public static readonly string[] UnitOptions = { "3 יחידות", "4 יחידות", "5 יחידות", "חטיבת ביניים/יסודי (ללא יחידות)" };

    private const int MaxKids = 6;

    private sealed record Row(string Id, View View, Entry Name, Picker Grade, Picker Units);

    private readonly List<Row> _rows = new();
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };
    private readonly Button _addButton;

    public KidsEditor()
    {
        _addButton = new Button
        {
            Text = "+ הוספת ילד/ה",
            BackgroundColor = Theme.ButtonBg,
            TextColor = Theme.ButtonText,
            FontAttributes = FontAttributes.Bold,
            CornerRadius = 12,
            HeightRequest = 46,
            HorizontalOptions = LayoutOptions.Fill
        };
        _addButton.Clicked += (s, e) => AddRow(NewId(), new KidModel());

        Content = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { Text = "לכל ילד/ה: שם, כיתה ויחידות לימוד.", FontSize = 14, TextColor = Theme.TextMuted },
                _list,
                _addButton
            }
        };
    }

    /// <summary>מחליף את הרשימה בילדים הקיימים. בלי ילדים - מוצגת שורה ריקה אחת.</summary>
    public void SetKids(IDictionary<string, KidModel>? kids)
    {
        _rows.Clear();
        _list.Children.Clear();
        if (kids != null)
        {
            foreach (var (id, kid) in kids) AddRow(id, kid);
        }
        if (_rows.Count == 0) AddRow(NewId(), new KidModel());
    }

    /// <summary>הילדים כפי שמולאו (בלי שורות ריקות לגמרי), לפי המפתח שלהם.</summary>
    public Dictionary<string, KidModel> GetKids() =>
        _rows.Where(r => !string.IsNullOrWhiteSpace(r.Name.Text) || r.Grade.SelectedItem != null || r.Units.SelectedItem != null)
             .ToDictionary(r => r.Id, r => new KidModel
             {
                 FullName = (r.Name.Text ?? "").Trim(),
                 Grade = r.Grade.SelectedItem as string,
                 Units = r.Units.SelectedItem as string
             });

    /// <summary>מחזיר הודעת שגיאה אם משהו חסר, אחרת null.</summary>
    public string? Validate()
    {
        var kids = GetKids();
        if (kids.Count == 0) return "צריך להוסיף לפחות ילד/ה אחד/ת.";
        if (kids.Values.Any(k => string.IsNullOrWhiteSpace(k.FullName) || k.Grade == null || k.Units == null))
            return "לכל ילד/ה צריך למלא שם, כיתה ויחידות לימוד.";
        if (kids.Values.GroupBy(k => k.FullName).Any(g => g.Count() > 1))
            return "לשני ילדים יש אותו שם. כדאי להוסיף שם משפחה או כינוי כדי להבדיל ביניהם.";
        return null;
    }

    private static string NewId() => "k" + Guid.NewGuid().ToString("N")[..8];

    private void AddRow(string id, KidModel kid)
    {
        var name = new Entry { Placeholder = "שם הילד/ה", Text = kid.FullName, TextColor = Color.FromArgb("#111827"), PlaceholderColor = Color.FromArgb("#9CA3AF") };
        var grade = new Picker { Title = "כיתה", ItemsSource = Grades, SelectedItem = kid.Grade, TextColor = Color.FromArgb("#111827"), TitleColor = Color.FromArgb("#9CA3AF") };
        var units = new Picker { Title = "יחידות לימוד", ItemsSource = UnitOptions, SelectedItem = kid.Units, TextColor = Color.FromArgb("#111827"), TitleColor = Color.FromArgb("#9CA3AF") };

        var remove = new Button
        {
            Text = "הסרה",
            FontSize = 13,
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#DC2626"),
            Padding = new Thickness(8, 0),
            HorizontalOptions = LayoutOptions.End
        };

        // כל שדה במסגרת משלו, כמו בשאר הטפסים
        static View Field(string icon, View input) => new Border
        {
            BackgroundColor = Colors.White,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(12, 0),
            MinimumHeightRequest = 48,
            Content = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
                ColumnSpacing = 8,
                Children = { Theme.Icon(icon, Theme.TextFaint, 20), input }
            }
        };
        Grid.SetColumn(name, 1);
        Grid.SetColumn(grade, 1);
        Grid.SetColumn(units, 1);
        name.BackgroundColor = grade.BackgroundColor = units.BackgroundColor = Colors.Transparent;
        name.FontSize = grade.FontSize = units.FontSize = 16;

        var card = new Border
        {
            BackgroundColor = Theme.Page,
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(10, 10, 10, 4),
            Content = new VerticalStackLayout { Spacing = 6, Children = { Field("child_care", name), Field("school", grade), Field("menu_book", units), remove } }
        };

        var row = new Row(id, card, name, grade, units);
        remove.Clicked += (s, e) =>
        {
            _rows.Remove(row);
            _list.Children.Remove(card);
            if (_rows.Count == 0) AddRow(NewId(), new KidModel());
            UpdateButtons();
        };

        _rows.Add(row);
        _list.Children.Add(card);
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        _addButton.IsVisible = _rows.Count < MaxKids;
    }
}

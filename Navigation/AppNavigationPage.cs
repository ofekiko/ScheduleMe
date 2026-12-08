namespace OfekTutor;

/// <summary>
/// NavigationPage שהכותרת שלו תמיד באמצע הסרגל (בברירת המחדל של אנדרואיד היא בצד).
/// כל מסך שנכנס אליו (גם מסכים שנפתחים אחר כך) מקבל TitleView ממורכז שמתעדכן לפי Title.
/// </summary>
public class AppNavigationPage : NavigationPage
{
    public AppNavigationPage(Page root) : base(root)
    {
        ApplyTheme();
        CenterTitle(root);
        Pushed += (s, e) => { CenterTitle(e.Page); PaintPage(e.Page); };
    }

    /// <summary>צבעי הסרגל לפי המצב (בהיר / כהה): כמו החלק העליון של הדרגת הרקע, כדי שהסרגל ימשיך את המסך.</summary>
    public void ApplyTheme()
    {
        BarBackgroundColor = Theme.Page;
        BarBackground = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Color.FromArgb(Theme.Graphite ? "#17191D" : Theme.Dark ? "#16234A" : Theme.Blue switch { 1 => "#DCE7FB", 2 => "#FAFAF8", _ => "#E3EDFF" }), 0f),
            new GradientStop(Color.FromArgb(Theme.Graphite ? "#17191D" : Theme.Dark ? "#0E1630" : Theme.Blue == 2 ? "#FAFAF8" : Theme.Blue switch { 1 => "#E6EEFB", 2 => "#F5F5F2", _ => "#F3F6FC" }), 1f)
        }, new Point(1, 0), new Point(0, 0));
        BarTextColor = Theme.Text;
        foreach (var p in Navigation.NavigationStack)
        {
            if (GetTitleView(p) is Label l) l.TextColor = Theme.Text;
            PaintPage(p);
        }
    }

    /// <summary>הרקע של מסך: בכחול 1 / כחול 2 הרקע מהקוד (הסגנון ב-Styles.xaml יודע רק בהיר / כהה).</summary>
    private static void PaintPage(Page p)
    {
        if (Theme.Blue > 0 || Theme.Graphite) p.Background = Theme.PageBrush;
        else p.ClearValue(VisualElement.BackgroundProperty);
    }

    /// <summary>כותרת ממורכזת למסך - גם בתוך NavigationPage וגם בתוך ה-Shell (הרשמה, פרטיות ממסך הכניסה).</summary>
    public static void CenterTitle(Page page)
    {
        if (GetTitleView(page) == null) SetTitleView(page, TitleLabel(page));
        if (Shell.GetTitleView(page) == null) Shell.SetTitleView(page, TitleLabel(page));
    }

    private static Label TitleLabel(Page page)
    {
        var label = new Label
        {
            FontSize = 20,
            FontAttributes = FontAttributes.None,
            TextColor = Theme.Text,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation,
            BindingContext = page
        };
        label.SetBinding(Label.TextProperty, nameof(Page.Title));
        return label;
    }
}

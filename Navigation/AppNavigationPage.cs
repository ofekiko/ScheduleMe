namespace OfekTutor;

/// <summary>
/// NavigationPage שהכותרת שלו תמיד באמצע הסרגל (בברירת המחדל של אנדרואיד היא בצד).
/// כל מסך שנכנס אליו (גם מסכים שנפתחים אחר כך) מקבל TitleView ממורכז שמתעדכן לפי Title.
/// </summary>
public class AppNavigationPage : NavigationPage
{
    public AppNavigationPage(Page root) : base(root)
    {
        BarBackgroundColor = Theme.Page;
        // אותם צבעים כמו החלק העליון של הדרגת הרקע, כדי שהסרגל ימשיך את המסך
        BarBackground = new LinearGradientBrush(new GradientStopCollection
        {
            new GradientStop(Color.FromArgb("#E0E7FF"), 0f),
            new GradientStop(Color.FromArgb("#F4F2FF"), 1f)
        }, new Point(1, 0), new Point(0, 0));
        BarTextColor = Theme.Text;
        CenterTitle(root);
        Pushed += (s, e) => CenterTitle(e.Page);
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

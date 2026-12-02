namespace OfekTutor;

/// <summary>
/// NavigationPage שהכותרת שלו תמיד באמצע הסרגל (בברירת המחדל של אנדרואיד היא בצד).
/// כל מסך שנכנס אליו (גם מסכים שנפתחים אחר כך) מקבל TitleView ממורכז שמתעדכן לפי Title.
/// </summary>
public class AppNavigationPage : NavigationPage
{
    public AppNavigationPage(Page root) : base(root)
    {
        BarBackgroundColor = Theme.Surface;
        BarBackground = new SolidColorBrush(Theme.Surface);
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
            FontAttributes = FontAttributes.Bold,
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

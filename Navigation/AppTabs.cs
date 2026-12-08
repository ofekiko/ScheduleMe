using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;

namespace OfekTutor;

/// <summary>
/// סרגל טאבים בתחתית המסך. כל טאב הוא NavigationPage משלו (כדי שאפשר יהיה לפתוח ממנו מסכים נוספים).
/// טאב נבחר = כחול כהה (Primary), לא נבחר = Slate.
/// </summary>
public abstract class AppTabs : Microsoft.Maui.Controls.TabbedPage
{
    /// <summary>באיזה מצב (כהה / בהיר) המסכים נבנו - App.CheckTheme בונה מחדש אם המצב השתנה.</summary>
    public string BuiltKey { get; } = Theme.Key;

    protected AppTabs()
    {
        FlowDirection = FlowDirection.RightToLeft;
        // אם המצב השתנה בזמן שהטאבים נבנו (למשל בפתיחה, לפני שהטלפון דיווח שהוא כהה)
        Appearing += (s, e) => { if (BuiltKey != Theme.Key) App.CheckTheme(); };
        BarBackgroundColor = Theme.Surface;
        SelectedTabColor = Theme.Primary;
        UnselectedTabColor = Theme.Slate;
        On<Microsoft.Maui.Controls.PlatformConfiguration.Android>().SetToolbarPlacement(ToolbarPlacement.Bottom);
        // אין מעבר בין טאבים בהחלקה - ההחלקה שמורה למעבר ימים ביומן (CalendarSwipe)
        On<Microsoft.Maui.Controls.PlatformConfiguration.Android>().SetIsSwipePagingEnabled(false);

        // האייקון של הטאב הנבחר בכחול, השאר באפור (הצבע של אייקון מגופן לא משתנה לבד)
        CurrentPageChanged += async (s, e) =>
        {
            PaintIcons();
            // מה שנשאר פתוח בטאב הקודם נסגר: חלונות קופצים, מקלדת, מצב העברת שיעור
            Controls.PopupHost.DismissAll();
            HideKeyboard();
            if (_previous is NavigationPage prevNav && prevNav.RootPage is ITabLeave leaving) leaving.OnTabLeft();
            _previous = CurrentPage;
            if (CurrentPage is NavigationPage nav && _resetOnReturn.Contains(nav) && nav.Navigation.NavigationStack.Count > 1)
                await nav.PopToRootAsync(false);
        };

#if ANDROID
        // באנדרואיד הסרגל לא מקבל את כיוון ה-RTL של הדף:
        // מכריחים RTL כדי שהטאב הראשון יהיה מימין (כמו בעברית).
        Loaded += (s, e) =>
        {
            ForceRtl();
            // הסרגל נוצר לפעמים רגע אחרי Loaded
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), ForceRtl);
        };
#endif
    }

    private readonly HashSet<NavigationPage> _resetOnReturn = new();
    private Page? _previous;

    private static void HideKeyboard()
    {
#if ANDROID
        // דרך החלון הראשי (תמיד קיים) - השדה שהיה בפוקוס כבר לא על המסך אחרי מעבר הטאב
        var activity = Platform.CurrentActivity;
        var decor = activity?.Window?.DecorView;
        if (activity == null || decor == null) return;
        var imm = activity.GetSystemService(Android.Content.Context.InputMethodService) as Android.Views.InputMethods.InputMethodManager;
        imm?.HideSoftInputFromWindow(decor.WindowToken, Android.Views.InputMethods.HideSoftInputFlags.None);
        activity.CurrentFocus?.ClearFocus();
#endif
    }

#if ANDROID
    private void ForceRtl()
    {
        if (Handler?.PlatformView is not Android.Views.View root) return;
        var top = root.RootView ?? root;
        AndroidX.ViewPager2.Widget.ViewPager2? pager = null;
        Walk(top);

        // שינוי הכיוון אחרי שהדפדפן כבר נטען יכול להשאיר אותו על דף אחר מהטאב הנבחר
        // (האפליקציה נפתחה על "יומן" במקום "בית") - מחזירים אותו לטאב הנבחר
        int index = Children.IndexOf(CurrentPage);
        if (pager != null && index >= 0 && pager.CurrentItem != index)
            pager.SetCurrentItem(index, false);

        void Walk(Android.Views.View v)
        {
            if (v is AndroidX.ViewPager2.Widget.ViewPager2 vp)
            {
                vp.LayoutDirection = Android.Views.LayoutDirection.Rtl;
                pager ??= vp;
            }
            else if (v is Google.Android.Material.BottomNavigation.BottomNavigationView bar)
            {
                v.LayoutDirection = Android.Views.LayoutDirection.Rtl;
                FloatingBar(bar);
            }
            if (v is Android.Views.ViewGroup g)
                for (int i = 0; i < g.ChildCount; i++)
                    if (g.GetChildAt(i) is { } child) Walk(child);
        }
    }

    /// <summary>
    /// סרגל הטאבים "צף": מלבן לבן מעוגל עם צל, מרווח מהקצוות, הטאב הנבחר על רקע אינדיגו בהיר,
    /// והטקסט בפונט של האפליקציה. מאחורי הסרגל - אותה הדרגה כמו בתחתית המסכים.
    /// </summary>
    private static void FloatingBar(Google.Android.Material.BottomNavigation.BottomNavigationView bar)
    {
        float d = bar.Context?.Resources?.DisplayMetrics?.Density ?? 3f;
        int Px(double dp) => (int)Math.Round(dp * d);

        var bg = new Android.Graphics.Drawables.GradientDrawable();
        bool dark = Theme.Dark;
        int blue = Theme.Blue;
        bool graphite = Theme.Graphite;
        bg.SetColor(graphite ? Android.Graphics.Color.Argb(245, 26, 28, 32) : dark ? Android.Graphics.Color.Argb(235, 15, 23, 42) : blue >= 2 ? Android.Graphics.Color.Argb(245, 255, 255, 255) : Android.Graphics.Color.Argb(240, 255, 255, 255));
        bg.SetCornerRadius(Px(18));
        bg.SetStroke(Px(1), dark ? Android.Graphics.Color.Argb(38, 255, 255, 255) : Android.Graphics.Color.Argb(255, 255, 255, 255));
        bar.Background = bg;
        bar.Elevation = Px(8);
        if (OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            bar.SetOutlineSpotShadowColor(dark ? Android.Graphics.Color.Argb(200, 0, 0, 0) : Android.Graphics.Color.Argb(70, 15, 23, 42));
            bar.SetOutlineAmbientShadowColor(dark ? Android.Graphics.Color.Argb(120, 0, 0, 0) : Android.Graphics.Color.Argb(40, 15, 23, 42));
        }
        if (Theme.Test)
        {
            // test: סרגל לבן אטום עם מסגרת דקה, בלי צל, פינות 12 כמו הכרטיסים
            bg.SetColor(Android.Graphics.Color.White);
            bg.SetCornerRadius(Px(12));
            bg.SetStroke(Px(1), Android.Graphics.Color.ParseColor("#E7E5E0"));
            bar.Elevation = 0;
        }

        if (bar.LayoutParameters is Android.Views.ViewGroup.MarginLayoutParams lp && lp.LeftMargin != Px(12))
        {
            lp.SetMargins(Px(12), Px(4), Px(12), Px(10));
            bar.LayoutParameters = lp;
        }

        bar.ItemActiveIndicatorEnabled = true;
        bar.ItemActiveIndicatorColor = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.ParseColor(graphite ? "#9FB2E6" : dark ? "#1F3358" : blue == 1 ? "#DCE7FF" : blue >= 2 ? "#1F2D5C" : "#E0EAFF"));
        bar.ItemActiveIndicatorWidth = Px(60);
        bar.ItemActiveIndicatorHeight = Px(32);
        bar.ItemActiveIndicatorShapeAppearance = Google.Android.Material.Shape.ShapeAppearanceModel.InvokeBuilder()
            .SetAllCornerSizes(Px(16)).Build();

        if (bar.Parent is Android.Views.View parent)
            parent.Background = new Android.Graphics.Drawables.GradientDrawable(
                Android.Graphics.Drawables.GradientDrawable.Orientation.RightLeft!,
                graphite
                    ? new int[] { Android.Graphics.Color.ParseColor("#121316"), Android.Graphics.Color.ParseColor("#101114") }
                    : dark
                    ? new int[] { Android.Graphics.Color.ParseColor("#0F1A33"), Android.Graphics.Color.ParseColor("#22163F") }
                    : blue == 1 ? new int[] { Android.Graphics.Color.ParseColor("#F7FAFE"), Android.Graphics.Color.ParseColor("#FFFFFF") }
                    : Theme.Test ? new int[] { Android.Graphics.Color.ParseColor("#F1F1EE"), Android.Graphics.Color.ParseColor("#F1F1EE") }
                    : blue >= 2 ? new int[] { Android.Graphics.Color.ParseColor("#F3F3F0"), Android.Graphics.Color.ParseColor("#F1F1EE") }
                    : new int[] { Android.Graphics.Color.ParseColor("#F1F5FD"), Android.Graphics.Color.ParseColor("#F1EEFD") });

        // הטקסט של הטאב הנבחר באותו גודל כמו של השאר: אחרת אנדרואיד מגדיל אותו ומזיז את הטאב קצת למטה כשלוחצים
        bar.LabelVisibilityMode = Google.Android.Material.Navigation.NavigationBarView.LabelVisibilityLabeled;
        if (bar.ItemTextAppearanceInactive != 0 && bar.ItemTextAppearanceActive != bar.ItemTextAppearanceInactive)
            bar.ItemTextAppearanceActive = bar.ItemTextAppearanceInactive;

        // טקסט הטאבים ב-Rubik (אנדרואיד לא לוקח את הפונט של MAUI לבד)
        var fonts = Microsoft.Maui.Controls.Application.Current?.Handler?.MauiContext?.Services.GetService<IFontManager>();
        var typeface = fonts?.GetTypeface(Microsoft.Maui.Font.OfSize("Rubik", 12));
        if (typeface != null) SetFont(bar);

        void SetFont(Android.Views.View v)
        {
            if (v is Android.Widget.TextView tv)
            {
                tv.Typeface = typeface;
                tv.SetTextSize(Android.Util.ComplexUnitType.Sp, 12);
            }
            else if (v is Android.Views.ViewGroup g)
                for (int i = 0; i < g.ChildCount; i++)
                    if (g.GetChildAt(i) is { } child) SetFont(child);
        }
    }
#endif

    private readonly Dictionary<Page, string> _icons = new();

    private void PaintIcons()
    {
        foreach (var (page, icon) in _icons)
            page.IconImageSource = Theme.IconSource(icon, page == CurrentPage ? Theme.TabIconSelected : Theme.Slate);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        PaintIcons();
    }

    /// <param name="resetOnReturn">כשחוזרים לטאב, הוא נפתח שוב במסך הראשי שלו (ולא במסך פנימי שנשאר פתוח).</param>
    protected void AddTab(Page page, string title, string icon, bool resetOnReturn = true)
    {
        page.Title = title;
        var nav = new AppNavigationPage(page)
        {
            Title = title,
            IconImageSource = Theme.IconSource(icon)
        };
        if (resetOnReturn) _resetOnReturn.Add(nav);

        // ב-Windows אין כפתור "חזור" בתוך טאבים (מגבלה של MAUI) - מוסיפים כפתור משלנו לכל מסך שנפתח מהטאב.
        // באנדרואיד יש כפתור חזור של המערכת וחץ בסרגל, אז אין צורך.
        if (DeviceInfo.Current.Platform == DevicePlatform.WinUI)
        {
            nav.Pushed += (s, e) =>
            {
                if (e.Page.ToolbarItems.Any(t => t.Text == "חזור")) return;
                e.Page.ToolbarItems.Insert(0, new ToolbarItem
                {
                    Text = "חזור",
                    IconImageSource = Theme.IconSource("arrow_forward", Theme.Text, 22),
                    Order = ToolbarItemOrder.Primary,
                    Command = new Command(async () => await nav.PopAsync())
                });
            };
        }

        _icons[nav] = icon;
        Children.Add(nav);
    }
}

/// <summary>
/// הטאבים של התלמיד/ההורה: בית · יומן · השיעורים שלי · סיכומים.
/// הפרופיל, ההודעות, צור קשר וההתנתקות - בתפריט הצד (☰ בראש כל מסך, Controls/StudentMenu).
/// </summary>
public class StudentTabs : AppTabs
{
    private const int CalendarTab = 1, LessonsTab = 2, NotesTab = 3;
    public StudentCalendarPage Calendar { get; }
    public string StudentName { get; }
    public string StudentEmail { get; }

    /// <summary>מ"השיעורים שלי" / מסך הבית: עובר לטאב היומן ופותח בו את השיעור.</summary>
    public async Task OpenInCalendar(ScheduleEntry lesson)
    {
        Calendar.SelectDate(DateTime.Parse(lesson.DateString));
        CurrentPage = Children[CalendarTab];
        await Task.Delay(150); // שהמעבר בין הטאבים יסתיים לפני שהחלון נפתח
        await Calendar.OpenLesson(lesson);
    }

    public void ShowCalendar() => CurrentPage = Children[CalendarTab];
    public void ShowNotes() => CurrentPage = Children[NotesTab];
    public void ShowMyLessons() => CurrentPage = Children[LessonsTab];

    public StudentTabs(string studentName, string studentEmail)
    {
        StudentName = studentName ?? "";
        StudentEmail = studentEmail ?? "";
        MessagesState.StudentName = studentName ?? "";
        Calendar = new StudentCalendarPage(studentName, studentEmail);
        AddTab(new StudentHomePage(studentName), "בית", "home");
        AddTab(Calendar, "קביעת שיעור", "calendar_month");
        AddTab(new MyLessonsPage(), "השיעורים שלי", "list_alt");
        AddTab(new LessonNotesPage(), "סיכומים", "menu_book");
        CurrentPage = Children[0]; // האפליקציה נפתחת תמיד על "בית"
    }
}

/// <summary>הטאבים של המורה: בית · יומן · תשלומים. תלמידים, הודעות והגדרות - בתפריט הצד (☰, Controls/TeacherMenu).</summary>
public class TeacherTabs : AppTabs
{
    private const int CalendarTab = 1, PaymentsTab = 2;
    private readonly AdminDashboardPage _calendar = new();

    public void ShowCalendar() => CurrentPage = Children[CalendarTab];
    public void ShowPayments() => CurrentPage = Children[PaymentsTab];

    /// <summary>ממסך הבית: עובר ליומן, ביום של השיעור, ופותח את פרטי השיעור.</summary>
    public async Task OpenInCalendar(ScheduleEntry lesson)
    {
        CurrentPage = Children[CalendarTab];
        await Task.Delay(150); // שהמעבר בין הטאבים יסתיים לפני שהחלון נפתח
        await _calendar.OpenLesson(lesson);
    }

    public TeacherTabs()
    {
        AddTab(new TeacherHomePage(), "בית", "home");
        AddTab(_calendar, "יומן", "calendar_month");
        AddTab(new PaymentsPage(), "תשלומים", "payments");
    }
}

/// <summary>מסך ראשי של טאב שרוצה לנקות מצב זמני כשעוברים לטאב אחר (למשל מצב העברת שיעור).</summary>
public interface ITabLeave
{
    void OnTabLeft();
}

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
    public string BuiltKey { get; private set; } = Theme.Key;

    protected AppTabs()
    {
        FlowDirection = FlowDirection.RightToLeft;
        // אם המצב השתנה בזמן שהטאבים נבנו (למשל בפתיחה, לפני שהטלפון דיווח שהוא כהה)
        Appearing += (s, e) => { if (BuiltKey != Theme.Key) App.CheckTheme(); };
        BarBackgroundColor = Theme.Surface;
        // הטקסט של הטאב הנבחר: בכהה לבן (הכחול לא נראה טוב על הסרגל הכהה)
        SelectedTabColor = Theme.Pick(Color.FromArgb("#1F2D5C"), Colors.White);
        UnselectedTabColor = Theme.Slate;
        On<Microsoft.Maui.Controls.PlatformConfiguration.Android>().SetToolbarPlacement(ToolbarPlacement.Bottom);
        // החלקה הצידה עוברת בין הטאבים, חוץ מביומן - שם היא מחליפה ימים (CalendarSwipe)
        UpdateSwipePaging();

        // האייקון של הטאב הנבחר בכחול, השאר באפור (הצבע של אייקון מגופן לא משתנה לבד)
        CurrentPageChanged += async (s, e) =>
        {
            PaintIcons();
            UpdateSwipePaging();
            // מה שנשאר פתוח בטאב הקודם נסגר: חלונות קופצים, מקלדת, מצב העברת שיעור
            Controls.PopupHost.DismissAll();
            HideKeyboard();
            if (_previous is NavigationPage prevNav && prevNav.RootPage is ITabLeave leaving) leaving.OnTabLeft();
            _previous = CurrentPage;
            if (CurrentPage is NavigationPage tapped && tapped.RootPage is ITabTap start) start.OnTabTapped();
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
            // ולפעמים גם אחרי זה (בפתיחה איטית): בלי זה הסרגל נשאר בלי העיצוב ובכיוון הפוך
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(1200), ForceRtl);
        };
#endif
    }

    private readonly HashSet<NavigationPage> _resetOnReturn = new();

    /// <summary>היומן הוא הטאב השני אצל התלמיד ואצל המורה.</summary>
    private const int CalendarTabIndex = 1;

    /// <summary>מעבר בין טאבים בהחלקה - בכל הטאבים חוץ מהיומן (שם ההחלקה מחליפה ימים).</summary>
    private void UpdateSwipePaging()
    {
        bool onCalendar = CurrentPage != null && Children.IndexOf(CurrentPage) == CalendarTabIndex;
        On<Microsoft.Maui.Controls.PlatformConfiguration.Android>().SetIsSwipePagingEnabled(!onCalendar);
    }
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
        Google.Android.Material.BottomNavigation.BottomNavigationView? tabBar = null;
        Walk(top);
        if (pager != null && tabBar != null) KeepPageAboveBar(pager, tabBar);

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
                WatchReselect(bar);
                tabBar = bar;
            }
            if (v is Android.Views.ViewGroup g)
                for (int i = 0; i < g.ChildCount; i++)
                    if (g.GetChildAt(i) is { } child) Walk(child);
        }
    }

    private Google.Android.Material.BottomNavigation.BottomNavigationView? _reselectBar;

    /// <summary>לחיצה על הטאב שכבר פתוח: מסך שמממש ITabTap חוזר להתחלה.</summary>
    private void WatchReselect(Google.Android.Material.BottomNavigation.BottomNavigationView bar)
    {
        if (_reselectBar == bar) return;
        _reselectBar = bar;
        bar.ItemReselected += (s, e) =>
        {
            var menu = bar.Menu;
            if (menu == null) return;
            for (int i = 0; i < menu.Size() && i < Children.Count; i++)
                if (menu.GetItem(i) == e.Item && Children[i] is NavigationPage nav && nav.RootPage is ITabTap start)
                {
                    if (nav.Navigation.NavigationStack.Count > 1) _ = nav.PopToRootAsync(false);
                    start.OnTabTapped();
                }
        };
    }

    /// <summary>
    /// הדף נגמר בדיוק בראש הסרגל (כמו באתר: הכפתור "קביעת שיעור" כולו מעל הסרגל).
    /// MAUI קובע את גובה הדף לפי הסרגל המקורי, ולא מתעדכן כשהסרגל צף מעל כפתורי הניווט.
    /// </summary>
    private static void KeepPageAboveBar(AndroidX.ViewPager2.Widget.ViewPager2 pager, Google.Android.Material.BottomNavigation.BottomNavigationView bar)
    {
        void Align()
        {
            if (bar.Height == 0 || pager.Height == 0 || pager.LayoutParameters is not Android.Views.ViewGroup.MarginLayoutParams lp) return;
            int[] p = new int[2], b = new int[2];
            pager.GetLocationInWindow(p);
            bar.GetLocationInWindow(b);
            int overlap = p[1] + pager.Height - b[1];
            if (Math.Abs(overlap) <= 1) return;
            lp.BottomMargin = Math.Max(0, lp.BottomMargin + overlap);
            pager.LayoutParameters = lp;
        }
        if (bar.Tag?.ToString() != "aligned")
        {
            bar.Tag = "aligned";
            bar.LayoutChange += (s, e) => bar.Post(Align);
            pager.LayoutChange += (s, e) => bar.Post(Align);
        }
        bar.Post(Align);
    }

    /// <summary>
    /// סרגל הטאבים: מלבן אטום צף עם פינות 16 וצל רך (בכהה גם מסגרת דקה), מרווח מהקצוות.
    /// הטאב הנבחר בצבע ההדגשה (כחול לילה בבהיר, תכלת בכהה), והטקסט בפונט של האפליקציה.
    /// </summary>
    private static void FloatingBar(Google.Android.Material.BottomNavigation.BottomNavigationView bar)
    {
        float d = bar.Context?.Resources?.DisplayMetrics?.Density ?? 3f;
        int Px(double dp) => (int)Math.Round(dp * d);

        bool dark = Theme.Dark;
        var bg = new Android.Graphics.Drawables.GradientDrawable();
        bg.SetColor(Android.Graphics.Color.ParseColor(dark ? "#1D2025" : "#FFFFFF"));
        bg.SetCornerRadius(Px(16));
        // בבהיר: בלי מסגרת, צל רך כחלחל מרים את הסרגל. בכהה: מסגרת דקה וצל שחור.
        bar.Background = bg;
        bar.Elevation = 0; // בלי צל ומסגרת: בכהה הם נראו כמו ריבוע שחור סביב הסרגל
        if (OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            var shadow = Android.Graphics.Color.ParseColor(dark ? "#000000" : "#1F2D5C");
            bar.SetOutlineAmbientShadowColor(shadow);
            bar.SetOutlineSpotShadowColor(shadow);
        }

        // אנדרואיד מוסיף לסרגל ריפוד בגובה כפתורי הניווט של הטלפון, והרקע שלו נמתח מאחוריהם
        // ("ריבוע ענק"). במקום זה: בלי הריפוד, והסרגל צף מעל הכפתורים במרווח קטן.
        AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(bar, new BarInsets(Px(12), Px(4), Px(10)));
        AndroidX.Core.View.ViewCompat.RequestApplyInsets(bar);

        bar.ItemActiveIndicatorEnabled = true;
        bar.ItemActiveIndicatorColor = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.ParseColor(dark ? "#3D5291" : "#1F2D5C"));
        bar.ItemActiveIndicatorWidth = Px(60);
        bar.ItemActiveIndicatorHeight = Px(32);
        bar.ItemActiveIndicatorShapeAppearance = Google.Android.Material.Shape.ShapeAppearanceModel.InvokeBuilder()
            .SetAllCornerSizes(Px(16)).Build();
        // הסימון גבוה מהאייקון (32 מול 24), ובסרגל של 56 הוא נכנס לתוך הטקסט שמתחתיו:
        // סרגל קצת יותר גבוה ומרווח קבוע בין הסימון לטקסט
        // כמו באתר: מרווח שווה מעל הסימון ומתחת לטקסט, והטקסט צמוד לסימון
        bar.SetMinimumHeight(Px(68)); // גובה מעבר לתוכן נכנס בין האייקון לטקסט ומוריד את הטקסט
        bar.ItemPaddingTop = Px(11);
        bar.ItemPaddingBottom = Px(12);
        bar.ActiveIndicatorLabelPadding = Px(2);

        // מאחורי הסרגל: צבע אחד, כמו שורת הניווט של הטלפון (MainActivity)
        if (bar.Parent is Android.Views.View parent)
            parent.SetBackgroundColor(Microsoft.Maui.Platform.ColorExtensions.ToPlatform(Theme.Page)); // בצבע המסך, בלי פס כהה מאחורי הסרגל

        // הטקסט של הטאב הנבחר באותו גודל כמו של השאר: אחרת אנדרואיד מגדיל אותו ומזיז את הטאב קצת למטה כשלוחצים
        bar.LabelVisibilityMode = Google.Android.Material.Navigation.NavigationBarView.LabelVisibilityLabeled;
        if (bar.ItemTextAppearanceInactive != 0 && bar.ItemTextAppearanceActive != bar.ItemTextAppearanceInactive)
            bar.ItemTextAppearanceActive = bar.ItemTextAppearanceInactive;

        // טקסט הטאבים ב-Rubik (אנדרואיד לא לוקח את הפונט של MAUI לבד)
        var fonts = Microsoft.Maui.Controls.Application.Current?.Handler?.MauiContext?.Services.GetService<IFontManager>();
        var typeface = fonts?.GetTypeface(Microsoft.Maui.Font.OfSize("Rubik", 12));
        // חמישה טאבים (תלמיד): טקסט קצת יותר קטן כדי ש"קביעת שיעור" ייכנס בשורה אחת
        float textSize = (bar.Menu?.Size() ?? 0) >= 5 ? 11 : 12;
        if (typeface != null) SetFont(bar);

        void SetFont(Android.Views.View v)
        {
            if (v is Android.Widget.TextView tv)
            {
                tv.Typeface = typeface;
                tv.SetTextSize(Android.Util.ComplexUnitType.Sp, textSize);
                tv.SetMaxLines(1);
            }
            else if (v is Android.Views.ViewGroup g)
                for (int i = 0; i < g.ChildCount; i++)
                    if (g.GetChildAt(i) is { } child) SetFont(child);
        }
    }
#endif

#if ANDROID
    /// <summary>הסרגל מעל כפתורי הניווט: מרווח תחתון = גובה הכפתורים + gap, ובלי ריפוד פנימי.</summary>
    private sealed class BarInsets(int side, int top, int gap) : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public AndroidX.Core.View.WindowInsetsCompat OnApplyWindowInsets(Android.Views.View v, AndroidX.Core.View.WindowInsetsCompat insets)
        {
            int nav = insets.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.NavigationBars()).Bottom;
            v.SetPadding(v.PaddingLeft, 0, v.PaddingRight, 0);
            if (v.LayoutParameters is Android.Views.ViewGroup.MarginLayoutParams lp
                && (lp.BottomMargin != nav + gap || lp.LeftMargin != side))
            {
                lp.SetMargins(side, top, side, nav + gap);
                v.LayoutParameters = lp;
            }
            return insets;
        }
    }
#endif

    private readonly Dictionary<Page, string> _icons = new();

    private readonly Dictionary<(string, bool), ImageSource> _iconCache = new();
    private readonly Dictionary<Page, bool> _painted = new();

    /// <summary>
    /// אייקון נבחר / לא נבחר. רק לטאבים שהמצב שלהם השתנה, ומאותו אובייקט שמור:
    /// יצירת אייקון חדש לכל הטאבים בכל מעבר ציירה את כל הסרגל מחדש ותקעה את המעבר.
    /// </summary>
    /// <summary>אחרי שהצבעים הוחלפו במקום (ThemeSwap): אייקוני הטאבים והסרגל התחתון (שמצוירים באנדרואיד ישירות) בצבעים החדשים.</summary>
    public void RefreshTheme()
    {
        BuiltKey = Theme.Key;
        _iconCache.Clear();
        _painted.Clear();
        PaintIcons();
#if ANDROID
        ForceRtl();
#endif
    }

    private void PaintIcons()
    {
        foreach (var (page, icon) in _icons)
        {
            bool on = page == CurrentPage;
            if (_painted.TryGetValue(page, out bool was) && was == on) continue;
            if (!_iconCache.TryGetValue((icon, on), out var src))
                _iconCache[(icon, on)] = src = Theme.IconSource(icon, on ? Theme.TabIconSelected : Theme.Slate);
            page.IconImageSource = src;
            _painted[page] = on;
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        PaintIcons();
#if ANDROID
        Dispatcher.Dispatch(ForceRtl);
#endif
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
/// הטאבים של התלמיד/ההורה: בית · יומן · לוח שיעורים · דפי עבודה.
/// סיכום ושיעורי בית של שיעור שעבר: בלוח השיעורים, בלחיצה על השיעור.
/// הפרופיל, ההודעות, צור קשר וההתנתקות - בתפריט הצד (☰ בראש כל מסך, Controls/StudentMenu).
/// </summary>
public class StudentTabs : AppTabs
{
    private const int CalendarTab = 1, LessonsTab = 2;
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
    public void ShowMyLessons() => CurrentPage = Children[LessonsTab];

    public StudentTabs(string studentName, string studentEmail)
    {
        StudentName = studentName ?? "";
        StudentEmail = studentEmail ?? "";
        MessagesState.StudentName = studentName ?? "";
        Calendar = new StudentCalendarPage(studentName, studentEmail);
        AddTab(new StudentHomePage(studentName), "בית", "home");
        AddTab(Calendar, "קביעת שיעור", "calendar_month");
        AddTab(new MyLessonsPage(), "לוח שיעורים", "list_alt");
        AddTab(new WorksheetsPage(teacher: false), WorksheetsPage.CachedTitle, "folder_open");
        CurrentPage = Children[0]; // האפליקציה נפתחת תמיד על "בית"
    }
}

/// <summary>הטאבים של המורה: בית · יומן · תשלומים · דפי עבודה. תלמידים, הודעות והגדרות - בתפריט הצד (☰, Controls/TeacherMenu).</summary>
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
        AddTab(new WorksheetsPage(teacher: true), WorksheetsPage.CachedTitle, "folder_open");
    }
}

/// <summary>מסך ראשי של טאב שרוצה לנקות מצב זמני כשעוברים לטאב אחר (למשל מצב העברת שיעור).</summary>
public interface ITabLeave
{
    void OnTabLeft();
}

/// <summary>מסך ראשי של טאב שחוזר להתחלה כשלוחצים על הטאב (גם כשכבר נמצאים בו).</summary>
public interface ITabTap
{
    void OnTabTapped();
}

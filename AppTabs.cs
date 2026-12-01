using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;

namespace OfekTutor;

/// <summary>
/// סרגל טאבים בתחתית המסך. כל טאב הוא NavigationPage משלו (כדי שאפשר יהיה לפתוח ממנו מסכים נוספים).
/// טאב נבחר = כחול כהה (Primary), לא נבחר = Slate.
/// </summary>
public abstract class AppTabs : Microsoft.Maui.Controls.TabbedPage
{
    protected AppTabs()
    {
        FlowDirection = FlowDirection.RightToLeft;
        BarBackgroundColor = Theme.Surface;
        SelectedTabColor = Theme.Primary;
        UnselectedTabColor = Theme.Slate;
        On<Microsoft.Maui.Controls.PlatformConfiguration.Android>().SetToolbarPlacement(ToolbarPlacement.Bottom);

        // האייקון של הטאב הנבחר בכחול, השאר באפור (הצבע של אייקון מגופן לא משתנה לבד)
        CurrentPageChanged += (s, e) => PaintIcons();
    }

    private readonly Dictionary<Page, string> _icons = new();

    private void PaintIcons()
    {
        foreach (var (page, icon) in _icons)
            page.IconImageSource = Theme.IconSource(icon, page == CurrentPage ? Theme.Primary : Theme.Slate);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        PaintIcons();
    }

    protected void AddTab(Page page, string title, string icon)
    {
        page.Title = title;
        var nav = new NavigationPage(page)
        {
            Title = title,
            IconImageSource = Theme.IconSource(icon),
            BarBackgroundColor = Theme.Surface,
            BarBackground = new SolidColorBrush(Theme.Surface),
            BarTextColor = Theme.Text
        };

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

/// <summary>הטאבים של התלמיד/ההורה: יומן · השיעורים שלי · סיכומים · פרופיל.</summary>
public class StudentTabs : AppTabs
{
    public StudentTabs(string studentName, string studentEmail)
    {
        AddTab(new StudentCalendarPage(studentName, studentEmail), "יומן", "calendar_month");
        AddTab(new MyLessonsPage(), "השיעורים שלי", "list_alt");
        AddTab(new LessonNotesPage(), "סיכומים", "menu_book");
        AddTab(new StudentAccountPage(studentEmail), "פרופיל", "person");
    }
}

/// <summary>הטאבים של המורה: יומן · תשלומים · הגדרות.</summary>
public class TeacherTabs : AppTabs
{
    public TeacherTabs()
    {
        AddTab(new AdminDashboardPage(), "יומן", "calendar_month");
        AddTab(new PaymentsPage(), "תשלומים", "payments");
        AddTab(new SettingsPage(), "הגדרות", "settings");
    }
}

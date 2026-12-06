using Microsoft.Extensions.DependencyInjection;

namespace OfekTutor;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		Appearance.Apply(this);   // אוטומטי / בהיר / כהה - מה שנבחר במכשיר הזה
		// בהיר / כהה לפי הבחירה (Appearance), ובאוטומטי - לפי הגדרת הטלפון.
		// מסכים שנבנים בקוד (Theme.cs) לוקחים את הצבעים כשהם נבנים, לכן כשהמצב משתנה בונים מחדש את המסך הראשי.
		// לא סומכים רק על האירוע של MAUI (לפעמים הוא לא מגיע): בודקים גם כשהאפליקציה חוזרת לקדמת המסך.
		RequestedThemeChanged += (s, e) => CheckTheme();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new AppShell());
		window.Created += (s, e) => CheckTheme();
		window.Resumed += (s, e) => CheckTheme();
		window.Activated += (s, e) => CheckTheme();
		return window;
	}

	/// <summary>אם המסך הראשי נבנה במצב אחר מהמצב הנוכחי - בונים אותו מחדש (על אותו טאב).</summary>
	public static void CheckTheme() => MainThread.BeginInvokeOnMainThread(() =>
	{
#if ANDROID
		MainActivity.ApplySystemBars();
#endif
		var app = Current;
		if (app == null || app.Windows.Count == 0) return;
		var window = app.Windows[0];
		bool dark = Theme.Dark;
		try
		{
			switch (window.Page)
			{
				case StudentTabs st when st.BuiltDark != dark:
					Controls.PopupHost.DismissAll();
					window.Page = Same(st, new StudentTabs(st.StudentName, st.StudentEmail));
					break;
				case TeacherTabs tt when tt.BuiltDark != dark:
					Controls.PopupHost.DismissAll();
					window.Page = Same(tt, new TeacherTabs());
					break;
				case AppNavigationPage nav: nav.ApplyTheme(); break;
				// מסך הכניסה (Shell, XAML) מתעדכן לבד
			}
		}
		catch (Exception ex) { AppLog.Error("App.ThemeChanged", ex); }
	});

	/// <summary>הטאבים החדשים נפתחים על אותו טאב שהיה פתוח (למשל הגדרות, כשהמראה נבחר שם).</summary>
	private static AppTabs Same(AppTabs old, AppTabs fresh)
	{
		int index = old.Children.IndexOf(old.CurrentPage);
		if (index > 0 && index < fresh.Children.Count) fresh.CurrentPage = fresh.Children[index];
		return fresh;
	}
}

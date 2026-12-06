using Microsoft.Extensions.DependencyInjection;

namespace OfekTutor;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		Appearance.Apply();   // אוטומטי / בהיר / כהה - מה שנבחר במכשיר הזה
		_builtFor = RequestedTheme;
		// בהיר / כהה לפי הבחירה (Appearance), ובאוטומטי - לפי הגדרת הטלפון. מסכים שנבנים בקוד (Theme.cs) לוקחים את הצבעים כשהם נבנים,
		// לכן כשההגדרה משתנה בזמן שהאפליקציה פתוחה - בונים מחדש את המסך הראשי.
		RequestedThemeChanged += (s, e) => MainThread.BeginInvokeOnMainThread(Rebuild);
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}

	private AppTheme _builtFor = AppTheme.Unspecified;

	private void Rebuild()
	{
		var theme = RequestedTheme;
		if (theme == _builtFor) return;
		_builtFor = theme;
#if ANDROID
		MainActivity.ApplySystemBars();
#endif
		if (Windows.Count == 0) return;
		var window = Windows[0];
		try
		{
			Controls.PopupHost.DismissAll();
			switch (window.Page)
			{
				case StudentTabs st: window.Page = Same(st, new StudentTabs(st.StudentName, st.StudentEmail)); break;
				case TeacherTabs tt: window.Page = Same(tt, new TeacherTabs()); break;
				case AppNavigationPage nav: nav.ApplyTheme(); break;
				// מסך הכניסה (Shell, XAML) מתעדכן לבד
			}
		}
		catch (Exception ex) { AppLog.Error("App.ThemeChanged", ex); }
	}

	/// <summary>הטאבים החדשים נפתחים על אותו טאב שהיה פתוח (למשל הגדרות, כשהמראה נבחר שם).</summary>
	private static AppTabs Same(AppTabs old, AppTabs fresh)
	{
		int index = old.Children.IndexOf(old.CurrentPage);
		if (index > 0 && index < fresh.Children.Count) fresh.CurrentPage = fresh.Children[index];
		return fresh;
	}
}

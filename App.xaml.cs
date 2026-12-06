using Microsoft.Extensions.DependencyInjection;

namespace OfekTutor;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		// בהיר / כהה לפי הגדרת הטלפון. מסכים שנבנים בקוד (Theme.cs) לוקחים את הצבעים כשהם נבנים,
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
				case StudentTabs st: window.Page = new StudentTabs(st.StudentName, st.StudentEmail); break;
				case TeacherTabs: window.Page = new TeacherTabs(); break;
				case AppNavigationPage nav: nav.ApplyTheme(); break;
				// מסך הכניסה (Shell, XAML) מתעדכן לבד
			}
		}
		catch (Exception ex) { AppLog.Error("App.ThemeChanged", ex); }
	}
}

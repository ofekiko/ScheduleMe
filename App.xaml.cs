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

	/// <summary>
	/// מחליף את המסך הראשי (אחרי התחברות). לא דרך Application.MainPage: כש-CreateWindow מוחלף,
	/// MAUI זורק "Both MainPage was set and CreateWindow was overridden" אם החלון נבנה מחדש.
	/// </summary>
	public static void SetRoot(Page page)
	{
		if (Current?.Windows.Count > 0) Current.Windows[0].Page = page;
	}

	/// <summary>אם המסך הראשי נבנה במצב אחר מהמצב הנוכחי - בונים אותו מחדש (על אותו טאב).</summary>
	public static void CheckTheme() => MainThread.BeginInvokeOnMainThread(async () =>
	{
		Appearance.Apply();   // באוטומטי: אם הטלפון החליף מצב, האפליקציה עוברת איתו
#if ANDROID
		MainActivity.ApplySystemBars();
#endif
		var app = Current;
		if (app == null || app.Windows.Count == 0) return;
		var window = app.Windows[0];
		string key = Theme.Key;
		try
		{
			switch (window.Page)
			{
				case StudentTabs st when st.BuiltKey != key:
					Controls.PopupHost.DismissAll();
					await SwapKeepingPlace(window, st, () => Same(st, new StudentTabs(st.StudentName, st.StudentEmail)));
					break;
				case TeacherTabs tt when tt.BuiltKey != key:
					Controls.PopupHost.DismissAll();
					await SwapKeepingPlace(window, tt, () => Same(tt, new TeacherTabs()));
					break;
				case AppNavigationPage nav: nav.ApplyTheme(); break;
				// מסך הכניסה (Shell, XAML) מתעדכן לבד
			}
		}
		catch (Exception ex) { AppLog.Error("App.ThemeChanged", ex); }
	});

	/// <summary>
	/// מעבר בין בהיר לכהה: המסכים נבנים מחדש בצבעים החדשים (הצבעים קבועים בכל רכיב),
	/// ומה שהיה פתוח חוזר מיד - תפריט הצד או ההגדרות - כדי שהמשתמש יישאר באותו מקום.
	/// </summary>
	private static async Task SwapKeepingPlace(Window window, Page old, Func<Page> build)
	{
		bool menuOpen = Controls.StudentMenu.IsOpen;
		Type? pushed = old is AppTabs ot && ot.CurrentPage is NavigationPage on && on.Navigation.NavigationStack.Count > 1 ? on.CurrentPage?.GetType() : null;
#if ANDROID
		// רקע החלון בצבע החדש - אחרת מאחורי הרקע המוחשך של התפריט נשאר הצבע הישן (שחור אחרי מעבר לבהיר)
		Platform.CurrentActivity?.Window?.DecorView?.SetBackgroundColor(Microsoft.Maui.Platform.ColorExtensions.ToPlatform(Theme.Page));
#endif
		var fresh = build();
		window.Page = fresh;
		if (fresh is not AppTabs ft || ft.CurrentPage is not NavigationPage fn) return;
		try
		{
			if (pushed == typeof(SettingsPage)) await fn.PushAsync(new SettingsPage(), false);
			else if (menuOpen) Controls.StudentMenu.ReopenOn(fn.CurrentPage);
		}
		catch (Exception ex) { AppLog.Error("App.SwapKeepingPlace", ex); }
	}

	/// <summary>הטאבים החדשים נפתחים על אותו טאב שהיה פתוח (למשל הגדרות, כשהמראה נבחר שם).</summary>
	private static AppTabs Same(AppTabs old, AppTabs fresh)
	{
		int index = old.Children.IndexOf(old.CurrentPage);
		if (index > 0 && index < fresh.Children.Count) fresh.CurrentPage = fresh.Children[index];
		return fresh;
	}
}

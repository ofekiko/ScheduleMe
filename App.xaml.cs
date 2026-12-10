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
					await FadeSwap(window, st, () => Same(st, new StudentTabs(st.StudentName, st.StudentEmail)));
					break;
				case TeacherTabs tt when tt.BuiltKey != key:
					Controls.PopupHost.DismissAll();
					await FadeSwap(window, tt, () => Same(tt, new TeacherTabs()));
					break;
				case AppNavigationPage nav: nav.ApplyTheme(); break;
				// מסך הכניסה (Shell, XAML) מתעדכן לבד
			}
		}
		catch (Exception ex) { AppLog.Error("App.ThemeChanged", ex); }
	});

	/// <summary>
	/// מעבר רך בין בהיר לכהה: המסך הישן דוהה אל צבע הרקע החדש, והמסך החדש נכנס בדהייה (במקום קפיצה).
	/// </summary>
	private static async Task FadeSwap(Window window, Page old, Func<Page> build)
	{
#if ANDROID
		// מאחורי המסך בזמן הדהייה: הרקע של המצב החדש (ולא שחור / לבן)
		Platform.CurrentActivity?.Window?.DecorView?.SetBackgroundColor(Microsoft.Maui.Platform.ColorExtensions.ToPlatform(Theme.Page));
#endif
		await old.FadeTo(0, 160, Easing.CubicIn);
		var fresh = build();
		fresh.Opacity = 0;
		window.Page = fresh;
		await Task.Delay(30); // שהמסך החדש יצויר לפני שהוא מופיע
		await fresh.FadeTo(1, 240, Easing.CubicOut);
	}

	/// <summary>הטאבים החדשים נפתחים על אותו טאב שהיה פתוח (למשל הגדרות, כשהמראה נבחר שם).</summary>
	private static AppTabs Same(AppTabs old, AppTabs fresh)
	{
		int index = old.Children.IndexOf(old.CurrentPage);
		if (index > 0 && index < fresh.Children.Count) fresh.CurrentPage = fresh.Children[index];
		return fresh;
	}
}

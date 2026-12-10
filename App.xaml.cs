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
		ThemeSwap.Init(this);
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

	/// <summary>אם המסך הראשי צבוע במצב אחר מהמצב הנוכחי - מחליפים את הצבעים שלו במקום.</summary>
	public static void CheckTheme() => MainThread.BeginInvokeOnMainThread(() =>
	{
		Appearance.Apply();   // באוטומטי: אם הטלפון החליף מצב, האפליקציה עוברת איתו
		var app = Current;
		var window = app?.Windows.Count > 0 ? app.Windows[0] : null;
		string key = Theme.Key;
#if ANDROID
		// תמונה של המסך כמו שהוא עכשיו (לפני שהצבעים והסרגלים מתחלפים) - דוהה מעל הצבעים החדשים, כמו באתר
		var cover = window?.Page is AppTabs t0 && t0.BuiltKey != key ? Cover() : null;
		MainActivity.ApplySystemBars();
#endif
		if (window == null) return;
		try
		{
			switch (window.Page)
			{
				// הצבעים מוחלפים במקום (כמו באתר): בלי לבנות את המסכים מחדש, ומה שפתוח נשאר פתוח
				case AppTabs tabs when tabs.BuiltKey != key:
					ThemeSwap.Apply(window);
					tabs.RefreshTheme();
#if ANDROID
					FadeOut(cover);
					cover = null;
#endif
					break;
				case AppNavigationPage nav: nav.ApplyTheme(); break;
				// מסך הכניסה (Shell, XAML) מתעדכן לבד
			}
		}
		catch (Exception ex) { AppLog.Error("App.ThemeChanged", ex); }
#if ANDROID
		FadeOut(cover);   // אם ההחלפה לא קרתה (או נכשלה) - שהתמונה לא תישאר על המסך
#endif
	});

#if ANDROID
	/// <summary>תמונה של כל החלון, מונחת מעליו.</summary>
	private static Android.Widget.ImageView? Cover()
	{
		try
		{
			if (Platform.CurrentActivity?.Window?.DecorView is not Android.Views.ViewGroup decor || decor.Width <= 0 || decor.Height <= 0) return null;
			var bmp = Android.Graphics.Bitmap.CreateBitmap(decor.Width, decor.Height, Android.Graphics.Bitmap.Config.Argb8888!);
			decor.Draw(new Android.Graphics.Canvas(bmp));
			var cover = new Android.Widget.ImageView(decor.Context);
			cover.SetImageBitmap(bmp);
			cover.SetScaleType(Android.Widget.ImageView.ScaleType.FitXy);
			decor.AddView(cover, new Android.Views.ViewGroup.LayoutParams(Android.Views.ViewGroup.LayoutParams.MatchParent, Android.Views.ViewGroup.LayoutParams.MatchParent));
			return cover;
		}
		catch (Exception ex) { AppLog.Error("App.Cover", ex); return null; }
	}

	/// <summary>התמונה הישנה דוהה תוך 0.35 שניות מעל הצבעים החדשים, ואז נמחקת.</summary>
	private static void FadeOut(Android.Widget.ImageView? cover)
	{
		if (cover == null) return;
		try
		{
			cover.Animate()!.Alpha(0f).SetDuration(350).SetInterpolator(new Android.Views.Animations.AccelerateDecelerateInterpolator())
				.WithEndAction(new Java.Lang.Runnable(() =>
				{
					(cover.Parent as Android.Views.ViewGroup)?.RemoveView(cover);
					cover.SetImageDrawable(null);
				}));
		}
		catch (Exception ex)
		{
			AppLog.Error("App.FadeOut", ex);
			(cover.Parent as Android.Views.ViewGroup)?.RemoveView(cover);
		}
	}
#endif

	/// <summary>הטאבים החדשים נפתחים על אותו טאב שהיה פתוח (למשל הגדרות, כשהמראה נבחר שם).</summary>
	private static AppTabs Same(AppTabs old, AppTabs fresh)
	{
		int index = old.Children.IndexOf(old.CurrentPage);
		if (index > 0 && index < fresh.Children.Count) fresh.CurrentPage = fresh.Children[index];
		return fresh;
	}
}

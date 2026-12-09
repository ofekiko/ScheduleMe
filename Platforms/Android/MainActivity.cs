using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Plugin.Firebase.CloudMessaging; // חובה עבור פיירבייס

namespace OfekTutor;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        _current = this;
        ApplySystemBars();

        // כפתור "חזור" של הטלפון: צעד אחד אחורה באפליקציה (Navigation/AppBack), ורק מ"בית" יוצאים
        OnBackPressedDispatcher.AddCallback(this, new BackCallback(this));

        // יצירת ערוץ ההתראות (חובה כדי שאנדרואיד לא יזרוק את ההתראה לפח)
        CreateNotificationChannel();
        
        // האזנה להודעות נכנסות מפיירבייס
        if (Intent != null)
        {
            FirebaseCloudMessagingImplementation.OnNewIntent(Intent);
        }
    }

    private static MainActivity? _current;

    private sealed class BackCallback(MainActivity activity) : AndroidX.Activity.OnBackPressedCallback(true)
    {
        public override void HandleOnBackPressed()
        {
            if (AppBack.Handle()) return;
            // ההתנהגות הרגילה (יציאה מהאפליקציה)
            Enabled = false;
            activity.OnBackPressedDispatcher.OnBackPressed();
            Enabled = true;
        }
    }

    // הגדרת הכהה / בהיר של הטלפון השתנתה בזמן שהאפליקציה פתוחה
    public override void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        App.CheckTheme();
    }

    /// <summary>
    /// סרגל המצב (שעון, סוללה) לפי המצב: בהיר - רקע לבנדר עם אייקונים כהים; כהה - כחול לילה עם אייקונים בהירים.
    /// נקרא בפתיחה ושוב כשהגדרת הטלפון משתנה (App.Rebuild).
    /// </summary>
    public static void ApplySystemBars()
    {
        var window = _current?.Window;
        if (window == null) return;
        bool dark = OfekTutor.Theme.Dark;
#pragma warning disable CA1422 // SetStatusBarColor / SetNavigationBarColor - עדיין עובד בגרסאות שבהן הסרגל לא שקוף
        window.SetStatusBarColor(Android.Graphics.Color.ParseColor(OfekTutor.Theme.Graphite ? "#17191D" : dark ? "#16234A" : OfekTutor.Theme.Blue switch { 1 => "#DCE7FB", 2 => "#FAFAF8", _ => "#E3EDFF" }));
        window.SetNavigationBarColor(Microsoft.Maui.Platform.ColorExtensions.ToPlatform(OfekTutor.Theme.Page)); // כמו המסך והרקע מאחורי סרגל הטאבים
#pragma warning restore CA1422
        var insets = AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView);
        insets.AppearanceLightStatusBars = !dark;
        insets.AppearanceLightNavigationBars = !dark;
    }

    // זיהוי החלקה הצידה בכל המסך (לפני שכפתור או גלילה תופסים את המגע) - בשביל מעבר ימים ביומן
    private float _swipeX, _swipeY;
    private long _swipeTime;
    private bool _swipeTracking;

    public override bool DispatchTouchEvent(Android.Views.MotionEvent? e)
    {
        if (e != null)
        {
            switch (e.ActionMasked)
            {
                case Android.Views.MotionEventActions.Down:
                    _swipeX = e.RawX; _swipeY = e.RawY; _swipeTime = e.EventTime; _swipeTracking = true;
                    break;
                case Android.Views.MotionEventActions.PointerDown: // שתי אצבעות - לא החלקה
                case Android.Views.MotionEventActions.Cancel:
                    _swipeTracking = false;
                    break;
                case Android.Views.MotionEventActions.Up when _swipeTracking:
                    _swipeTracking = false;
                    float dx = e.RawX - _swipeX, dy = e.RawY - _swipeY;
                    float density = Resources?.DisplayMetrics?.Density ?? 1;
                    if (Math.Abs(dx) > 60 * density && Math.Abs(dx) > 1.7f * Math.Abs(dy) && e.EventTime - _swipeTime < 800)
                        CalendarSwipe.Raise(_swipeX, _swipeY, next: dx > 0);
                    break;
            }
        }
        return base.DispatchTouchEvent(e);
    }

    protected override void OnNewIntent(Intent intent)
    {
        base.OnNewIntent(intent);
        if (intent != null)
        {
            FirebaseCloudMessagingImplementation.OnNewIntent(intent);
        }
    }

    private void CreateNotificationChannel()
    {
        // בדיקה שאנחנו באנדרואיד 8 (Oreo) ומעלה
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
        {
            var channelId = "default_channel";
            var channelName = "Tutor Notifications";
            var channel = new NotificationChannel(channelId, channelName, NotificationImportance.High);
            
            // הפעלת צליל ורטט
            channel.EnableVibration(true);
            channel.EnableLights(true);

            var notificationManager = (NotificationManager)GetSystemService(NotificationService);
            notificationManager?.CreateNotificationChannel(channel);
        }
    }
}
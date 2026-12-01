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

        // סרגל המצב (שעון, סוללה): רקע אוף-וויט עם אייקונים כהים, שיהיו קריאים על הרקע הבהיר של האפליקציה
        if (Window != null)
        {
#pragma warning disable CA1422 // SetStatusBarColor - עדיין עובד בגרסאות שבהן הסרגל לא שקוף
            Window.SetStatusBarColor(Android.Graphics.Color.ParseColor("#FBFAF7"));
#pragma warning restore CA1422
            AndroidX.Core.View.WindowCompat.GetInsetsController(Window, Window.DecorView).AppearanceLightStatusBars = true;
        }

        // יצירת ערוץ ההתראות (חובה כדי שאנדרואיד לא יזרוק את ההתראה לפח)
        CreateNotificationChannel();
        
        // האזנה להודעות נכנסות מפיירבייס
        if (Intent != null)
        {
            FirebaseCloudMessagingImplementation.OnNewIntent(Intent);
        }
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
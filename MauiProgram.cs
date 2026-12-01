using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents; 
using Plugin.Firebase.Core; 

#if ANDROID
using Plugin.Firebase.Core.Platforms.Android; 
#endif

namespace OfekTutor;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        AppLog.HookGlobalHandlers();
        AppLog.Info("App starting");

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureLifecycleEvents(events => 
            {
#if ANDROID
                // חזרנו לאתחול הנקי שעובד חלק בגרסה החדשה!
                events.AddAndroid(android => android.OnCreate((activity, savedInstanceState) =>
                    CrossFirebase.Initialize(activity, () => activity)));
#endif
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                // אייקונים (Google Material Icons, Apache 2.0) - משתמשים בשם האייקון כטקסט, למשל "calendar_today"
                fonts.AddFont("MaterialIconsOutlined-Regular.otf", "MaterialIcons");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
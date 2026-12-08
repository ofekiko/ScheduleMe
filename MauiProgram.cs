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
                fonts.AddFont("Rubik-Regular.ttf", "Rubik");
                fonts.AddFont("Rubik-Medium.ttf", "RubikMedium");
                // אייקונים (Google Material Icons, Apache 2.0) - משתמשים בשם האייקון כטקסט, למשל "calendar_today"
                fonts.AddFont("MaterialIconsOutlined-Regular.otf", "MaterialIcons");
            })
            .ConfigureMauiHandlers(handlers =>
            {
#if ANDROID
                // הגיליון שעולה מלמטה: גרירה למטה מכל מקום עליו
                handlers.AddHandler<OfekTutor.Controls.SheetBorder, OfekTutor.Controls.SheetBorderHandler>();
#endif
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        RemoveFieldUnderlines();

        return builder.Build();
    }

    /// <summary>
    /// באנדרואיד לכל שדה (טקסט / בחירה / תאריך / שעה) יש קו תחתון בולט. כל השדות שלנו כבר בתוך מסגרת מעוגלת,
    /// אז מורידים את הקו, ובמקומו המסגרת נצבעת בכחול כשמקלידים בשדה.
    /// </summary>
    private static void RemoveFieldUnderlines()
    {
#if ANDROID
        static void NoLine(Android.Views.View v) =>
            v.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);

        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (h, v) => NoLine(h.PlatformView));
        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("NoUnderline", (h, v) => NoLine(h.PlatformView));
        Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping("NoUnderline", (h, v) => NoLine(h.PlatformView));
        Microsoft.Maui.Handlers.DatePickerHandler.Mapper.AppendToMapping("NoUnderline", (h, v) => NoLine(h.PlatformView));
        Microsoft.Maui.Handlers.TimePickerHandler.Mapper.AppendToMapping("NoUnderline", (h, v) => NoLine(h.PlatformView));
#endif
        // המסגרת של השדה בכחול בזמן הקלדה (במקום הקו)
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("FocusFrame", (h, v) => HookFocusFrame(v as VisualElement));
        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("FocusFrame", (h, v) => HookFocusFrame(v as VisualElement));
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, object> Hooked = new();

    private static void HookFocusFrame(VisualElement? field)
    {
        if (field == null || Hooked.TryGetValue(field, out _)) return;
        Hooked.Add(field, new object());
        Brush? original = null;
        field.Focused += (s, e) =>
        {
            if (FindFrame(field) is not Border frame) return;
            original ??= frame.Stroke;
            frame.Stroke = new SolidColorBrush(Theme.Primary);
        };
        field.Unfocused += (s, e) =>
        {
            if (FindFrame(field) is Border frame && original != null) frame.Stroke = original;
        };
    }

    /// <summary>המסגרת הקרובה של השדה (עד 3 רמות מעליו).</summary>
    private static Border? FindFrame(Element field)
    {
        var p = field.Parent;
        for (int i = 0; i < 3 && p != null; i++, p = p.Parent)
            if (p is Border b) return b;
        return null;
    }
}
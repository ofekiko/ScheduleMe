using Microsoft.Maui.Controls.Shapes;

namespace OfekTutor;

/// <summary>
/// בחירת המראה: אוטומטי (לפי הטלפון), בהיר (כחול 2) או כהה (כחול 2 כהה - גרפיט). נשמר במכשיר.
/// באוטומטי המצב נקבע לפי ההגדרה של הטלפון עצמו (Resources.System), לא לפי מה שהאפליקציה כפתה קודם -
/// כך מעבר מ"כהה" ל"אוטומטי" בטלפון בהיר באמת חוזר לבהיר. בכל פעם שהמצב נבדק (App.CheckTheme) הבחירה מוחלת מחדש.
/// </summary>
public static class Appearance
{
    private const string Key = "appearance";
    // הערכים השמורים נשארו מהגרסאות הקודמות: blue2 = בהיר, blue3 = כהה
    public const string Auto = "auto", Light = "blue2", Dark = "blue3";

    private static string? _current;
    public static string Current => _current ??= Normalize(Preferences.Default.Get(Key, Auto));

    /// <summary>בחירות ישנות (בהיר / כחול 1 / כהה הישנים) עוברות לבהיר / כהה החדשים.</summary>
    private static string Normalize(string? value) => value switch
    {
        Light or "light" or "blue1" or "test" => Light,   // test = הבהיר השטוח שנבדק לפני שהפך לבהיר
        Dark or "dark" => Dark,
        _ => Auto
    };

    /// <summary>האם הטלפון עצמו במצב כהה (בלי קשר למה שנבחר באפליקציה).</summary>
    public static bool SystemDark
    {
        get
        {
#if ANDROID
            var config = Android.Content.Res.Resources.System?.Configuration;
            if (config != null)
                return (config.UiMode & Android.Content.Res.UiMode.NightMask) == Android.Content.Res.UiMode.NightYes;
#endif
            return Application.Current?.PlatformAppTheme == AppTheme.Dark;
        }
    }

    /// <summary>האם האפליקציה מוצגת עכשיו בכהה: כהה, או אוטומטי כשהטלפון כהה.</summary>
    public static bool IsDark => Current == Dark || (Current == Auto && SystemDark);

    /// <summary>מחיל את הבחירה (בפתיחה, אחרי שינוי, וכשהטלפון מחליף מצב). משנה רק אם צריך.</summary>
    public static void Apply(Application? app = null)
    {
        app ??= Application.Current;
        if (app == null) return;
        var wanted = IsDark ? AppTheme.Dark : AppTheme.Light;
        if (app.UserAppTheme != wanted) app.UserAppTheme = wanted;
    }

    public static void Set(string value)
    {
        value = Normalize(value);
        if (value == Current) return;
        Preferences.Default.Set(Key, value);
        _current = value;
        Apply();
        App.CheckTheme();   // בונה מחדש מיד, גם אם האירוע של MAUI לא הגיע
    }

    /// <summary>שורת "מראה": שלושה כפתורים צמודים (אוטומטי / בהיר / כהה), הנבחר מלא.</summary>
    public static View Picker()
    {
        var options = new[] { (Auto, "אוטומטי"), (Light, "בהיר"), (Dark, "כהה") };
        var grid = new Grid { ColumnSpacing = 3 };
        var segments = new List<(string value, Border box, Label label)>();

        void Paint()
        {
            foreach (var (value, box, label) in segments)
            {
                bool on = value == Current;
                box.Background = on ? Theme.HeroBrush : new SolidColorBrush(Colors.Transparent);
                label.TextColor = on ? Colors.White : Theme.ButtonText;
            }
        }

        for (int i = 0; i < options.Length; i++)
        {
            var (value, text) = options[i];
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var label = new Label { Text = text, FontSize = 13, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center };
            var box = new Border
            {
                StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 9 },
                HeightRequest = 36, Content = label
            };
            box.OnTap(async () =>
            {
                if (value == Current) return;
                await Slide(value);   // הבחירה עוברת בדהייה לכפתור החדש
                Set(value);
                Paint(); // אם הצבעים לא השתנו (למשל מבהיר לאוטומטי כשהטלפון בהיר) המסך לא נבנה מחדש
            });
            segments.Add((value, box, label));
            grid.Add(box, i, 0);
        }
        Paint();

        // הכפתור הקודם מתבהר והחדש מתמלא (180ms) - לפני שהמסך מתחלף
        Task Slide(string target)
        {
            var done = new TaskCompletionSource();
            var fill = Theme.Dark ? Color.FromArgb("#3D5291") : Theme.Navy;
            var empty = fill.WithAlpha(0);
            new Animation(v =>
            {
                foreach (var (value, box, label) in segments)
                {
                    double on = value == target ? v : value == Current ? 1 - v : 0;
                    box.Background = new SolidColorBrush(Lerp(empty, fill, on));
                    label.TextColor = Lerp(Theme.ButtonText, Colors.White, on);
                }
            }, 0, 1, Easing.CubicOut).Commit(grid, "seg", length: 180, finished: (_, _) => done.TrySetResult());
            return done.Task;
        }
        static Color Lerp(Color a, Color b, double t) => new(
            (float)(a.Red + (b.Red - a.Red) * t), (float)(a.Green + (b.Green - a.Green) * t),
            (float)(a.Blue + (b.Blue - a.Blue) * t), (float)(a.Alpha + (b.Alpha - a.Alpha) * t));

        return new Border
        {
            BackgroundColor = Theme.ButtonBg, StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(4), Content = grid
        };
    }
}

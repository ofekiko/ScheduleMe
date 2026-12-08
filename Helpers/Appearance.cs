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
    /// <summary>"test": בהיר שטוח לבדיקה (בלי צללים, הדרגות וזכוכית). מבוסס על בהיר - ראו Theme.Test.</summary>
    public const string Test = "test";

    private static string? _current;
    public static string Current => _current ??= Normalize(Preferences.Default.Get(Key, Auto));

    /// <summary>בחירות ישנות (בהיר / כחול 1 / כהה הישנים) עוברות לבהיר / כהה החדשים.</summary>
    private static string Normalize(string? value) => value switch
    {
        Light or "light" or "blue1" => Light,
        Dark or "dark" => Dark,
        Test => Test,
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

    /// <summary>שורת "מראה": ארבעה כפתורים צמודים (אוטומטי / בהיר / כהה / test), הנבחר מלא.</summary>
    public static View Picker()
    {
        var options = new[] { (Auto, "אוטומטי"), (Light, "בהיר"), (Dark, "כהה"), (Test, "test") };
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
            box.OnTap(() =>
            {
                Set(value);
                Paint(); // אם הצבעים לא השתנו (למשל מבהיר לאוטומטי כשהטלפון בהיר) המסך לא נבנה מחדש
            });
            segments.Add((value, box, label));
            grid.Add(box, i, 0);
        }
        Paint();

        return new Border
        {
            BackgroundColor = Theme.ButtonBg, StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(4), Content = grid
        };
    }
}

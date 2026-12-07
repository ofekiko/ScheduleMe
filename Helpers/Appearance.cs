using Microsoft.Maui.Controls.Shapes;

namespace OfekTutor;

/// <summary>
/// בחירת המראה: בהיר, כהה, כחול 1, כחול 2 או כחול 2 כהה (נשמר כ-blue3). נשמר במכשיר.
/// כל עוד לא נבחר כלום - אוטומטי: בהיר או כהה לפי הגדרת הטלפון.
/// שינוי הבחירה מחליף את UserAppTheme, ו-App בונה את המסכים מחדש בצבעים החדשים.
/// </summary>
public static class Appearance
{
    private const string Key = "appearance";
    public const string Auto = "auto", Light = "light", Dark = "dark", Blue1 = "blue1", Blue2 = "blue2", Blue3 = "blue3";

    private static string? _current;
    public static string Current => _current ??= Preferences.Default.Get(Key, Auto);

    /// <summary>1 = כחול 1, 2 = כחול 2, 3 = כחול 2 כהה, אחרת 0.</summary>
    public static int BlueStyle => Current switch { Blue1 => 1, Blue2 => 2, Blue3 => 3, _ => 0 };

    /// <summary>מחיל את הבחירה השמורה (בפתיחת האפליקציה ואחרי שינוי).</summary>
    public static void Apply(Application? app = null)
    {
        app ??= Application.Current;
        if (app == null) return;
        app.UserAppTheme = Current switch
        {
            Light or Blue1 or Blue2 => AppTheme.Light,
            Dark or Blue3 => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
    }

    public static void Set(string value)
    {
        if (value == Current) return;
        Preferences.Default.Set(Key, value);
        _current = value;
        Apply();
        App.CheckTheme();   // בונה מחדש מיד, גם אם האירוע של MAUI לא הגיע
    }

    /// <summary>מה מסומן בשורה: הבחירה, ובאוטומטי - בהיר או כהה לפי הטלפון.</summary>
    private static string Effective => Current == Auto ? (Theme.Dark ? Dark : Light) : Current;

    /// <summary>שורת "מראה": חמישה כפתורים צמודים, הנבחר מלא.</summary>
    public static View Picker()
    {
        var options = new[] { (Light, "בהיר"), (Dark, "כהה"), (Blue1, "כחול 1"), (Blue2, "כחול 2"), (Blue3, "כחול כהה") };
        var grid = new Grid { ColumnSpacing = 3 };
        var segments = new List<(string value, Border box, Label label)>();

        void Paint()
        {
            foreach (var (value, box, label) in segments)
            {
                bool on = value == Effective;
                box.Background = on ? Theme.HeroBrush : new SolidColorBrush(Colors.Transparent);
                label.TextColor = on ? Colors.White : Theme.ButtonText;
            }
        }

        for (int i = 0; i < options.Length; i++)
        {
            var (value, text) = options[i];
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var label = new Label { Text = text, FontSize = 12, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center };
            var box = new Border
            {
                StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 9 },
                HeightRequest = 36, Content = label
            };
            box.OnTap(() =>
            {
                Set(value);
                Paint(); // אם הצבעים לא השתנו (למשל מאוטומטי לכהה כשהטלפון כהה) המסך לא נבנה מחדש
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

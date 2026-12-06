using Microsoft.Maui.Controls.Shapes;

namespace OfekTutor;

/// <summary>
/// בחירת המראה: אוטומטי (לפי הטלפון), בהיר או כהה. נשמר במכשיר.
/// שינוי הבחירה מחליף את UserAppTheme, ו-App בונה את המסכים מחדש בצבעים החדשים.
/// </summary>
public static class Appearance
{
    private const string Key = "appearance";
    public const string Auto = "auto", Light = "light", Dark = "dark";

    public static string Current => Preferences.Default.Get(Key, Auto);

    /// <summary>מחיל את הבחירה השמורה (בפתיחת האפליקציה ואחרי שינוי).</summary>
    public static void Apply(Application? app = null)
    {
        app ??= Application.Current;
        if (app == null) return;
        app.UserAppTheme = Current switch
        {
            Light => AppTheme.Light,
            Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
    }

    public static void Set(string value)
    {
        if (value == Current) return;
        Preferences.Default.Set(Key, value);
        Apply();
        App.CheckTheme();   // בונה מחדש מיד, גם אם האירוע של MAUI לא הגיע
    }

    /// <summary>שורת "מראה": שלושה כפתורים צמודים, הנבחר בהדרגה.</summary>
    public static View Picker()
    {
        var options = new[] { (Auto, "אוטומטי"), (Light, "בהיר"), (Dark, "כהה") };
        var grid = new Grid { ColumnSpacing = 4 };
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
            var label = new Label { Text = text, FontSize = 14, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center };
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

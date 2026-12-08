namespace OfekTutor.Controls;

/// <summary>
/// סמל טעינה: טבעת בהדרגה (שקוף -> סגול -> אינדיגו) שמסתובבת, כמו באתר.
/// מחליף את ה-ActivityIndicator הרגיל בחלון הטעינה ובמסכים שנטענים.
/// </summary>
public class GradientSpinner : GraphicsView
{
    private const string AnimationName = "GradientSpinnerTurn";

    public GradientSpinner()
    {
        WidthRequest = 40;
        HeightRequest = 40;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Center;
        BackgroundColor = Colors.Transparent;
        InputTransparent = true;
        Drawable = new Ring();
        Loaded += (s, e) => Start();
        Unloaded += (s, e) => this.AbortAnimation(AnimationName);
        PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(IsVisible)) { if (IsVisible) Start(); else this.AbortAnimation(AnimationName); }
        };
    }

    private void Start()
    {
        if (this.AnimationIsRunning(AnimationName)) return;
        new Animation(v => Rotation = v, 0, 360).Commit(this, AnimationName, length: 900, easing: Easing.Linear, repeat: () => IsVisible);
    }

    private sealed class Ring : IDrawable
    {
        private static Color Violet => Theme.Test ? Theme.Navy : Theme.HeroEnd;    // בהיר #7C3AED, כהה #8B5CF6
        private static Color Indigo => Theme.Test ? Theme.Navy : Theme.HeroStart;  // בהיר #4F46E5, כהה #3B82F6

        public void Draw(ICanvas canvas, RectF rect)
        {
            const float stroke = 4.5f;
            const int segments = 48;
            float size = Math.Min(rect.Width, rect.Height) - stroke;
            float x = rect.Center.X - size / 2, y = rect.Center.Y - size / 2;
            canvas.StrokeSize = stroke;
            canvas.StrokeLineCap = LineCap.Butt;
            for (int i = 0; i < segments; i++)
            {
                float t = (i + 1f) / segments;           // 0 = זנב שקוף, 1 = ראש אינדיגו
                var color = t < 0.55f
                    ? Violet.WithAlpha(t / 0.55f)
                    : new Color(Violet.Red + (Indigo.Red - Violet.Red) * (t - 0.55f) / 0.45f,
                                Violet.Green + (Indigo.Green - Violet.Green) * (t - 0.55f) / 0.45f,
                                Violet.Blue + (Indigo.Blue - Violet.Blue) * (t - 0.55f) / 0.45f);
                canvas.StrokeColor = color;
                float start = 90 - i * 360f / segments;
                canvas.DrawArc(x, y, size, size, start, start - 360f / segments - 0.8f, true, false);
            }
        }
    }
}

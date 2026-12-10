using System.Runtime.CompilerServices;

namespace OfekTutor;

/// <summary>
/// מעבר בין בהיר לכהה במקום, כמו באתר: עוברים על כל מה שעל המסך (כל הטאבים, המסכים שנפתחו מהם וחלונות פתוחים)
/// ומחליפים כל צבע, מברשת וצל שיצאו מ-Theme בבן הזוג שלהם במצב השני. שום דבר לא נבנה מחדש -
/// התפריט, הגלילה והמסך הפתוח נשארים בדיוק איפה שהיו.
/// </summary>
public static class ThemeSwap
{
    // כל המאפיינים שמחזיקים צבע / מברשת / צל / אייקון
    private static readonly BindableProperty[] ColorProps =
    {
        VisualElement.BackgroundColorProperty, VisualElement.BackgroundProperty, VisualElement.ShadowProperty,
        Label.TextColorProperty,
        Button.TextColorProperty, Button.BorderColorProperty, Button.ImageSourceProperty,
        Microsoft.Maui.Controls.Border.StrokeProperty,
        BoxView.ColorProperty,
        InputView.TextColorProperty, InputView.PlaceholderColorProperty,
        Picker.TextColorProperty, Picker.TitleColorProperty,
        DatePicker.TextColorProperty, TimePicker.TextColorProperty,
        ActivityIndicator.ColorProperty, CheckBox.ColorProperty,
        Switch.OnColorProperty, Switch.ThumbColorProperty,
        ProgressBar.ProgressColorProperty, RefreshView.RefreshColorProperty,
        Microsoft.Maui.Controls.Shapes.Shape.FillProperty, Microsoft.Maui.Controls.Shapes.Shape.StrokeProperty,
        Image.SourceProperty, ImageButton.SourceProperty, ImageButton.BorderColorProperty,
        Page.IconImageSourceProperty,
        NavigationPage.BarBackgroundColorProperty, NavigationPage.BarBackgroundProperty, NavigationPage.BarTextColorProperty,
        TabbedPage.BarBackgroundColorProperty, TabbedPage.BarBackgroundProperty, TabbedPage.BarTextColorProperty,
        TabbedPage.SelectedTabColorProperty, TabbedPage.UnselectedTabColorProperty,
        Span.TextColorProperty, Span.BackgroundColorProperty,
    };

    // רכיבים שהצל הריק (כרטיס בכהה) הורד מהם - כדי להחזיר להם את הצל כשחוזרים לבהיר
    private static readonly ConditionalWeakTable<VisualElement, Shadow> _hidden = new();

    /// <summary>
    /// כל רכיב שנכנס למסך עם הצל הריק: מורידים את הצל (בכהה אין צל לכרטיסים, וכל צל באנדרואיד הוא שכבה נוספת),
    /// וזוכרים אותו כדי לדעת איזה צל לשים במעבר לבהיר.
    /// </summary>
    public static void Init(Application app) => app.DescendantAdded += (s, e) =>
    {
        if (e.Element is VisualElement ve) HideEmptyShadow(ve);
    };

    private static void HideEmptyShadow(VisualElement ve)
    {
        if (ve.Shadow is { } sh && Theme.IsNoShadow(sh))
        {
            _hidden.AddOrUpdate(ve, sh);
            ve.Shadow = null!;
        }
    }

    /// <summary>מחליף את הצבעים של כל מה שבחלון למצב הנוכחי.</summary>
    public static void Apply(Window window)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        try
        {
            if (window.Page != null) Walk(window.Page, seen);
            foreach (var modal in window.Navigation.ModalStack) Walk(modal, seen);
        }
        catch (Exception ex) { AppLog.Error("ThemeSwap.Apply", ex); }
    }

    private static void Walk(Element e, HashSet<object> seen)
    {
        if (!seen.Add(e)) return;
        Swap(e);
        if (e is Label { FormattedText: { } text })
            foreach (var span in text.Spans) Swap(span);
        if (e is AppNavigationPage appNav) appNav.ApplyTheme();
        if (e is NavigationPage nav)
            foreach (var p in nav.Navigation.NavigationStack)
            {
                Walk(p, seen);
                if (NavigationPage.GetTitleView(p) is { } title) Walk(title, seen);
            }
        if (e is TabbedPage tabs)
            foreach (var p in tabs.Children) Walk(p, seen);
        if (e is IVisualTreeElement tree)
            foreach (var child in tree.GetVisualChildren())
                if (child is Element ce) Walk(ce, seen);
    }

    private static void Swap(BindableObject o)
    {
        foreach (var bp in ColorProps)
        {
            if (!o.IsSet(bp)) continue;
            var value = o.GetValue(bp);
            if (value == null) continue;
            if (value is Shadow sh && o is VisualElement sve)
            {
                if (!Theme.TryTwin(sh, out var other) || other is not Shadow next) continue;
                if (Theme.IsNoShadow(next)) { _hidden.AddOrUpdate(sve, next); sve.Shadow = null!; }
                else sve.Shadow = next;
                continue;
            }
            var mapped = Map(value);
            if (mapped != null) o.SetValue(bp, mapped);
        }
        // עובי מסגרת שתלוי במצב (Theme.Edge)
        if (o is Microsoft.Maui.Controls.Border b && Theme.TryEdge(b, out var thick)) b.StrokeThickness = thick;
        // כרטיס שהצל שלו הורד בכהה: בבהיר הצל חוזר
        if (o is VisualElement ve && ve.Shadow == null && _hidden.TryGetValue(ve, out var empty)
            && Theme.TryTwin(empty, out var back) && back is Shadow light && !Theme.IsNoShadow(light))
        {
            _hidden.Remove(ve);
            ve.Shadow = light;
        }
    }

    /// <summary>הערך במצב השני, או null אם הוא לא תלוי במצב.</summary>
    private static object? Map(object value)
    {
        if (Theme.TryTwin(value, out var twin)) return twin;
        switch (value)
        {
            case SolidColorBrush solid when solid.Color != null && Theme.TryTwin(solid.Color, out var c):
                return new SolidColorBrush((Color)c);
            case LinearGradientBrush linear when MapStops(linear.GradientStops) is { } ls:
                return new LinearGradientBrush(ls, linear.StartPoint, linear.EndPoint);
            case RadialGradientBrush radial when MapStops(radial.GradientStops) is { } rs:
                return new RadialGradientBrush(rs, radial.Center, radial.Radius);
            case FontImageSource font when font.Color != null && Theme.TryTwin(font.Color, out var fc):
                return new FontImageSource { Glyph = font.Glyph, FontFamily = font.FontFamily, Size = font.Size, Color = (Color)fc, FontAutoScalingEnabled = font.FontAutoScalingEnabled };
        }
        return null;
    }

    private static GradientStopCollection? MapStops(GradientStopCollection stops)
    {
        bool any = false;
        var result = new GradientStopCollection();
        foreach (var stop in stops)
        {
            var color = stop.Color;
            if (color != null && Theme.TryTwin(color, out var t)) { color = (Color)t; any = true; }
            result.Add(new GradientStop(color, stop.Offset));
        }
        return any ? result : null;
    }
}

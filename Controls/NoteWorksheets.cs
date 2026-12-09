using Microsoft.Maui.Controls.Shapes;

namespace OfekTutor;

/// <summary>
/// דפי עבודה מהספרייה שהמורה צירף לשיעורי הבית: שם (ורמה), כפתור "פתיחה" וכפתור "תשובות" כשיש.
/// מופיע בפרטי שיעור שעבר (לוח שיעורים).
/// </summary>
public static class NoteWorksheets
{
    public static View? View(List<NoteWorksheet>? list)
    {
        var ok = (list ?? new()).Where(w => !string.IsNullOrEmpty(w.Url)).ToList();
        if (ok.Count == 0) return null;
        var stack = new VerticalStackLayout { Spacing = 6 };
        stack.Children.Add(Theme.Meta("description", ok.Count == 1 ? "דף עבודה לשיעורי הבית" : "דפי עבודה לשיעורי הבית"));
        foreach (var w in ok) stack.Children.Add(Row(w));
        return stack;
    }

    private static View Row(NoteWorksheet w)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8
        };
        var name = new HorizontalStackLayout { Spacing = 6, VerticalOptions = LayoutOptions.Center };
        name.Children.Add(new Label { Text = w.Title, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.TailTruncation, VerticalOptions = LayoutOptions.Center });
        if (!string.IsNullOrEmpty(w.Level))
            name.Children.Add(new Border
            {
                StrokeThickness = 0, BackgroundColor = Theme.ButtonBg, Padding = new Thickness(6, 1),
                StrokeShape = new RoundRectangle { CornerRadius = 6 }, VerticalOptions = LayoutOptions.Center,
                Content = new Label { Text = w.Level, FontSize = 11, TextColor = Theme.TextMuted }
            });
        grid.Add(name, 0, 0);
        if (!string.IsNullOrEmpty(w.AnswersUrl))
            grid.Add(new Border
            {
                HeightRequest = 38, StrokeThickness = 1, Stroke = Theme.ChipBorder, BackgroundColor = Theme.Surface, Padding = new Thickness(10, 0),
                StrokeShape = new RoundRectangle { CornerRadius = 10 }, VerticalOptions = LayoutOptions.Center,
                Content = new Label { Text = "תשובות", FontSize = Theme.FontSmall, TextColor = Theme.ButtonText, VerticalOptions = LayoutOptions.Center }
            }.OnTap(async () => await Open(w.AnswersUrl!)), 1, 0);
        grid.Add(new Border
        {
            HeightRequest = 38, StrokeThickness = 0, BackgroundColor = Theme.Primary, Padding = new Thickness(14, 0),
            StrokeShape = new RoundRectangle { CornerRadius = 10 }, VerticalOptions = LayoutOptions.Center,
            Content = new Label { Text = "פתיחה", FontSize = Theme.FontSmall, TextColor = Theme.OnPrimary, VerticalOptions = LayoutOptions.Center }
        }.OnTap(async () => await Open(w.Url)), 2, 0);
        return Theme.Card(grid, new Thickness(12, 8));
    }

    private static async Task Open(string url)
    {
        try { await Launcher.OpenAsync(new Uri(url)); }
        catch (Exception ex) { AppLog.Error("NoteWorksheets.Open", ex); }
    }
}

using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// התלמיד/ההורה: הסיכומים ושיעורי הבית שאופק כתב, מהחדש לישן (מ-myLessonNotes).
/// בחשבון משפחתי מופיע על כל סיכום לאיזה ילד הוא.
/// </summary>
public class LessonNotesPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _list = new() { Padding = 15, Spacing = 12 };

    public LessonNotesPage()
    {
        Title = "סיכומים ושיעורי בית";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Color.FromArgb("#EFF6FF");
        Content = new Grid { Children = { new ScrollView { Content = _list }, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private async Task Load()
    {
        _list.Children.Clear();
        _list.Children.Add(new ActivityIndicator { IsRunning = true, Color = Color.FromArgb("#2563EB"), Margin = new Thickness(0, 80, 0, 0) });

        List<LessonNote> notes;
        try
        {
            notes = await CloudFunctions.MyLessonNotes();
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNotesPage.Load", ex);
            _list.Children.Clear();
            await _popups.ShowAlert("שגיאה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו לטעון את הסיכומים.", "סגור");
            return;
        }

        _list.Children.Clear();
        if (notes.Count == 0)
        {
            _list.Children.Add(new Label
            {
                Text = "עדיין אין סיכומים.\nאחרי שיעור, אופק יכול לכתוב כאן סיכום ושיעורי בית.",
                HorizontalTextAlignment = TextAlignment.Center,
                FontSize = 16,
                TextColor = Color.FromArgb("#6B7280"),
                Margin = new Thickness(0, 80, 0, 0)
            });
            return;
        }

        foreach (var note in notes) _list.Children.Add(Card(note));
    }

    private static View Card(LessonNote note)
    {
        string who = note.KidId != null && !string.IsNullOrEmpty(note.StudentName) ? $"{note.StudentName} · " : "";
        var stack = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                new Label
                {
                    Text = $"{who}{note.Subject}",
                    FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#111827")
                },
                new Label
                {
                    Text = $"{DateTime.Parse(note.DateString):dd/MM/yyyy} בשעה {note.StartTime}",
                    FontSize = 13, TextColor = Color.FromArgb("#6B7280")
                }
            }
        };

        if (!string.IsNullOrWhiteSpace(note.Summary))
        {
            stack.Children.Add(new Label { Text = note.Summary, FontSize = 15, TextColor = Color.FromArgb("#111827"), LineBreakMode = LineBreakMode.WordWrap });
        }

        if (!string.IsNullOrWhiteSpace(note.Homework))
        {
            var homework = new Border
            {
                BackgroundColor = Color.FromArgb("#FEF3C7"),
                Stroke = Colors.Transparent,
                Padding = new Thickness(10, 8),
                Margin = new Thickness(0, 4, 0, 0),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
                Content = new Label
                {
                    Text = $"📚 שיעורי בית:\n{note.Homework}",
                    FontSize = 15, TextColor = Color.FromArgb("#92400E"), LineBreakMode = LineBreakMode.WordWrap
                }
            };
            stack.Children.Add(homework);
        }

        foreach (var file in note.Files ?? new List<LessonFile>())
        {
            if (string.IsNullOrEmpty(file.Url)) continue;
            var url = file.Url;
            stack.Children.Add(new Button
            {
                Text = $"📎 {file.Name} ({file.SizeText})",
                BackgroundColor = Color.FromArgb("#EFF6FF"),
                TextColor = Color.FromArgb("#111827"),
                CornerRadius = 8,
                FontSize = 14,
                LineBreakMode = LineBreakMode.MiddleTruncation,
                Command = new Command(async () =>
                {
                    try { await Launcher.OpenAsync(new Uri(url)); }
                    catch (Exception ex) { AppLog.Error("LessonNotesPage.OpenFile", ex); }
                })
            });
        }

        return new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Color.FromArgb("#E5E7EB"),
            Padding = 15,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = stack
        };
    }
}

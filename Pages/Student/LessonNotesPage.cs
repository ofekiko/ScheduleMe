using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// התלמיד/ההורה: הסיכומים ושיעורי הבית שאופק כתב, מהחדש לישן (מ-myLessonNotes).
/// בחשבון משפחתי מופיע על כל סיכום לאיזה ילד הוא.
/// </summary>
public class LessonNotesPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _list = new() { Padding = new Thickness(16, 14, 16, 24), Spacing = 12 };

    public LessonNotesPage()
    {
        Title = "סיכומים ושיעורי בית";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        NavigationPage.SetHasNavigationBar(this, false);
        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        layout.Add(StudentMenu.TopBar(this, "סיכומים ושיעורי בית", _popups), 0, 0);
        layout.Add(new ScrollView { Content = _list }, 0, 1);
        Content = new Grid { Children = { layout, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private string? _shownSig; // מה מוצג עכשיו: אם השרת החזיר אותו דבר, לא בונים מחדש (חזרה לטאב בלי תקיעה)

    private async Task Load()
    {
        // התוכן הקודם נשאר על המסך עד שהחדש מגיע; ספינר רק בפעם הראשונה
        if (_list.Children.Count == 0)
            _list.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 80, 0, 0) });

        List<LessonNote> notes;
        try
        {
            notes = await CloudFunctions.MyLessonNotes();
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNotesPage.Load", ex);
            if (_shownSig != null) return; // נשארים עם מה שכבר מוצג
            _list.Children.Clear();
            await _popups.ShowAlert("הסיכומים לא נטענו", ex is CloudFunctionException ? ex.Message : "נסו שוב בעוד רגע.", "סגירה");
            return;
        }

        string sig = Newtonsoft.Json.JsonConvert.SerializeObject(notes);
        if (sig == _shownSig) return;
        _shownSig = sig;
        _list.Children.Clear();
        if (notes.Count == 0)
        {
            _list.Children.Add(new VerticalStackLayout
            {
                Spacing = 8,
                Margin = new Thickness(0, 70, 0, 0),
                Children =
                {
                    Theme.Icon("menu_book", Theme.TextFaint, 44),
                    new Label { Text = "עדיין אין סיכומים", FontSize = 17, FontAttributes = FontAttributes.None, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center },
                    new Label { Text = "אחרי שיעור, אופק יכול לכתוב כאן סיכום ושיעורי בית.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center }
                }
            });
            return;
        }

        foreach (var note in notes) _list.Children.Add(Card(note));
    }

    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");

    /// <summary>
    /// כרטיס סיכום: מקצוע (וילד בחשבון משפחתי) ותאריך, הסיכום, שיעורי הבית בתיבה משלהם, והקבצים.
    /// </summary>
    private static View Card(LessonNote note)
    {
        string who = note.KidId != null && !string.IsNullOrEmpty(note.StudentName) ? $"{note.StudentName} · " : "";
        var header = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 10
        };
        header.Add(new Border
        {
            WidthRequest = 40, HeightRequest = 40, StrokeThickness = 0,
            BackgroundColor = Theme.PrimarySoft,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = Theme.Icon("menu_book", Theme.Primary, 22)
        }, 0, 0);
        header.Add(new VerticalStackLayout
        {
            Spacing = 0,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = $"{who}{note.Subject}", FontSize = 17, FontAttributes = FontAttributes.None, TextColor = Theme.Text },
                new Label { Text = $"{DateTime.Parse(note.DateString).ToString("dddd d/M/yyyy", Hebrew)} · {note.StartTime}", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted }
            }
        }, 1, 0);

        var stack = new VerticalStackLayout { Spacing = 10, Children = { header } };

        if (!string.IsNullOrWhiteSpace(note.Summary))
        {
            stack.Children.Add(new Label { Text = note.Summary, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.WordWrap, LineHeight = 1.2 });
        }

        if (!string.IsNullOrWhiteSpace(note.Homework))
        {
            stack.Children.Add(new Border
            {
                // מסגרת רגילה (לא צהובה), כמו שאר הריבועים
                BackgroundColor = Theme.Glass,
                Stroke = Theme.GlassStroke,
                Shadow = Theme.CardShadow,
                StrokeThickness = 1,
                Padding = new Thickness(12, 10),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                Content = new VerticalStackLayout
                {
                    Spacing = 4,
                    Children =
                    {
                        Theme.Meta("assignment", "שיעורי בית", Theme.Slate),
                        new Label { Text = note.Homework, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.WordWrap }
                    }
                }
            });
        }

        if (NoteWorksheets.View(note.Worksheets) is { } sheets) stack.Children.Add(sheets);

        var files = (note.Files ?? new List<LessonFile>()).Where(f => !string.IsNullOrEmpty(f.Url)).ToList();
        if (files.Count > 0)
        {
            stack.Children.Add(Theme.Meta("attach_file", files.Count == 1 ? "קובץ מצורף" : $"{files.Count} קבצים מצורפים"));
            foreach (var file in files)
            {
                var url = file.Url!;
                stack.Children.Add(Theme.FileRow(file, async () =>
                {
                    try { await Launcher.OpenAsync(new Uri(url)); }
                    catch (Exception ex) { AppLog.Error("LessonNotesPage.OpenFile", ex); }
                }));
            }
        }

        var card = Theme.Card(stack, new Thickness(16, 14));
        return card;
    }
}
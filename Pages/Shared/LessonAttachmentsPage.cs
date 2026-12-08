using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// קבצים שהתלמיד מצרף לשיעור (דף עבודה שירצה לעבור עליו, שאלה וכו').
/// תלמיד (editable): מוסיף ומסיר; כל שינוי נשמר מיד בשרת (setLessonAttachments), והמורה מקבל מייל על קבצים חדשים.
/// מורה: רק צופה ופותח.
/// </summary>
public class LessonAttachmentsPage : ContentPage
{
    private const int MaxFiles = 5;

    private readonly ScheduleEntry _lesson;
    private readonly bool _editable;
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _filesList = new() { Spacing = 8 };
    private readonly Button _attach;
    private readonly List<LessonFile> _files;
    private bool _busy;

    public LessonAttachmentsPage(ScheduleEntry lesson, bool editable, string title)
    {
        _lesson = lesson;
        _editable = editable;
        _files = lesson.Files?.ToList() ?? new List<LessonFile>();
        Title = "קבצים לשיעור";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;

        _attach = Theme.PrimaryButton("+ צירוף קובץ");
        _attach.IsVisible = editable;
        _attach.Command = new Command(async () => await Attach());

        // ראש: השיעור והמועד
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        header.Add(new Border
        {
            WidthRequest = 46, HeightRequest = 46, StrokeThickness = 0,
            BackgroundColor = Theme.PrimarySoft,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Content = Theme.Icon("attach_file", Theme.Primary, 24)
        }, 0, 0);
        header.Add(new VerticalStackLayout
        {
            Spacing = 0,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = title, FontSize = 19, FontAttributes = FontAttributes.None, TextColor = Theme.Text },
                new Label { Text = $"{DateTime.Parse(lesson.DateString).ToString("dddd d/M/yyyy", new System.Globalization.CultureInfo("he-IL"))} · {lesson.StartTimeString}", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted }
            }
        }, 1, 0);

        var stack = new VerticalStackLayout
        {
            Padding = new Thickness(16, 18, 16, 30),
            Spacing = 14,
            MaximumWidthRequest = 600,
            Children =
            {
                header,
                Theme.Banner(editable ? "lightbulb" : "info",
                    editable
                        ? "יש דף עבודה שתרצו שנעבור עליו, או שאלה שצילמתם? צרפו אותו כאן ואופק יראה אותו לפני השיעור. עד 5 קבצים, עד 15MB לקובץ."
                        : "הקבצים שהתלמיד צירף לשיעור. לחיצה פותחת את הקובץ.",
                    Theme.PrimarySoft, Theme.PrimaryText),
                Theme.Card(_filesList, new Thickness(12)),
                _attach
            }
        };

        Content = new Grid { Children = { new ScrollView { Content = stack }, _popups } };
        Render();
    }

    private void Render()
    {
        _filesList.Children.Clear();
        if (_files.Count == 0)
        {
            _filesList.Children.Add(new VerticalStackLayout
            {
                Spacing = 6,
                Padding = new Thickness(0, 16),
                Children =
                {
                    Theme.Icon("folder_open", Theme.TextFaint, 36),
                    new Label { Text = "אין קבצים עדיין", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center }
                }
            });
        }

        foreach (var file in _files.ToList())
        {
            var f = file;
            _filesList.Children.Add(Theme.FileRow(f, async () => await Open(f), _editable ? async () => await Remove(f) : null));
        }

        _attach.IsEnabled = !_busy && _files.Count < MaxFiles;
    }

    private async Task Open(LessonFile file)
    {
        if (string.IsNullOrEmpty(file.Url)) return;
        try
        {
            await Launcher.OpenAsync(new Uri(file.Url));
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonAttachments.Open", ex);
            await _popups.ShowAlert("הקובץ לא נפתח", "נסו שוב בעוד רגע.", "סגירה");
        }
    }

    /// <summary>שומר את הרשימה בשרת ומחליף אותה ברשימה שחזרה (עם הקישורים).</summary>
    private async Task<bool> Save(List<LessonFile> files)
    {
        try
        {
            List<LessonFile> saved;
            using (_popups.Busy("שומר..."))
                saved = await CloudFunctions.SetLessonAttachments(_lesson, files);
            _files.Clear();
            _files.AddRange(saved);
            _lesson.Files = saved.ToList(); // כדי שהיומן יציג את המספר העדכני גם לפני טעינה מחדש
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonAttachments.Save", ex);
            await _popups.ShowAlert("לא נשמר", ex is CloudFunctionException ? ex.Message : "משהו השתבש. נסו שוב בעוד רגע.", "סגירה");
            return false;
        }
    }

    private async Task Remove(LessonFile file)
    {
        if (_busy) return;
        if (!await _popups.ShowConfirm("הסרת קובץ", $"להסיר את \"{file.Name}\" מהשיעור?", "כן, הסר", "ביטול")) return;
        _busy = true;
        Render();
        await Save(_files.Where(f => f != file).ToList());
        _busy = false;
        Render();
    }

    private async Task Attach()
    {
        if (_busy || _files.Count >= MaxFiles) return;

        FileResult? picked;
        try
        {
            picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "בחירת קובץ לצירוף" });
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonAttachments.Pick", ex);
            await _popups.ShowAlert("בחירת הקבצים לא נפתחה", "נסו שוב בעוד רגע.", "סגירה");
            return;
        }
        if (picked == null) return;

        _busy = true;
        _attach.Text = "מעלה...";
        Render();
        try
        {
            await using var stream = await picked.OpenReadAsync();
            if (stream.CanSeek && stream.Length > CloudFunctions.MaxFileBytes)
            {
                await _popups.ShowAlert("קובץ גדול מדי", "אפשר לצרף קבצים עד 15MB.", "הבנתי");
                return;
            }
            LessonFile uploaded;
            using (_popups.Busy("מעלה את הקובץ..."))
                uploaded = await CloudFunctions.UploadStudentFile(picked.FileName, stream, picked.ContentType);
            if (await Save(_files.Append(uploaded).ToList()))
            {
                await _popups.ShowAlert("צורף", "הקובץ צורף לשיעור ואופק יקבל עליו הודעה.", "סגירה");
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonAttachments.Upload", ex);
            await _popups.ShowAlert("ההעלאה נכשלה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו להעלות את הקובץ.", "סגירה");
        }
        finally
        {
            _busy = false;
            _attach.Text = "+ צירוף קובץ";
            Render();
        }
    }
}
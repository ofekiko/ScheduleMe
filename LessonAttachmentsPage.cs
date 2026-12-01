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
        BackgroundColor = Theme.Surface;

        _attach = new Button
        {
            Text = "📎 צרף קובץ",
            BackgroundColor = Color.FromArgb("#2563EB"),
            TextColor = Colors.White,
            CornerRadius = 8,
            HeightRequest = 50,
            IsVisible = editable,
            Command = new Command(async () => await Attach())
        };

        var stack = new VerticalStackLayout
        {
            Padding = 25,
            Spacing = 10,
            Children =
            {
                new Label { Text = title, FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#111827") },
                new Label
                {
                    Text = $"{DateTime.Parse(lesson.DateString):dd/MM/yyyy} בשעה {lesson.StartTimeString}",
                    FontSize = 14, TextColor = Color.FromArgb("#6B7280")
                },
                new Label
                {
                    Text = editable
                        ? "יש דף עבודה שתרצה שנעבור עליו, או שאלה שצילמת? צרף אותו כאן ואופק יראה אותו לפני השיעור.\nעד 5 קבצים, עד 15MB לקובץ."
                        : "הקבצים שהתלמיד צירף לשיעור. לחיצה פותחת את הקובץ.",
                    FontSize = 14, TextColor = Color.FromArgb("#4B5563"), Margin = new Thickness(0, 5, 0, 5)
                },
                _filesList,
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
            _filesList.Children.Add(new Label { Text = "אין קבצים עדיין.", FontSize = 15, TextColor = Color.FromArgb("#9CA3AF") });
        }

        foreach (var file in _files.ToList())
        {
            var row = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
                ColumnSpacing = 8
            };
            row.Add(new Button
            {
                Text = $"📄 {file.Name} ({file.SizeText})",
                BackgroundColor = Color.FromArgb("#EFF6FF"),
                TextColor = Color.FromArgb("#111827"),
                CornerRadius = 8,
                FontSize = 14,
                LineBreakMode = LineBreakMode.MiddleTruncation,
                Command = new Command(async () => await Open(file))
            }, 0, 0);

            if (_editable)
            {
                row.Add(new Button
                {
                    Text = "✕",
                    BackgroundColor = Color.FromArgb("#FEE2E2"),
                    TextColor = Color.FromArgb("#DC2626"),
                    CornerRadius = 8,
                    Padding = new Thickness(14, 0),
                    Command = new Command(async () => await Remove(file))
                }, 1, 0);
            }
            _filesList.Children.Add(row);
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
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לפתוח את הקובץ.", "סגור");
        }
    }

    /// <summary>שומר את הרשימה בשרת ומחליף אותה ברשימה שחזרה (עם הקישורים).</summary>
    private async Task<bool> Save(List<LessonFile> files)
    {
        try
        {
            var saved = await CloudFunctions.SetLessonAttachments(_lesson, files);
            _files.Clear();
            _files.AddRange(saved);
            _lesson.Files = saved.ToList(); // כדי שהיומן יציג את המספר העדכני גם לפני טעינה מחדש
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonAttachments.Save", ex);
            await _popups.ShowAlert("לא נשמר", ex is CloudFunctionException ? ex.Message : "משהו השתבש. נסה שוב.", "סגור");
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
            picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "בחר קובץ לצירוף" });
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonAttachments.Pick", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לפתוח את בחירת הקבצים.", "סגור");
            return;
        }
        if (picked == null) return;

        _busy = true;
        _attach.Text = "⏳ מעלה...";
        Render();
        try
        {
            await using var stream = await picked.OpenReadAsync();
            if (stream.CanSeek && stream.Length > CloudFunctions.MaxFileBytes)
            {
                await _popups.ShowAlert("קובץ גדול מדי", "אפשר לצרף קבצים עד 15MB.", "הבנתי");
                return;
            }
            var uploaded = await CloudFunctions.UploadStudentFile(picked.FileName, stream, picked.ContentType);
            if (await Save(_files.Append(uploaded).ToList()))
            {
                await _popups.ShowAlert("צורף", "הקובץ צורף לשיעור ואופק יקבל עליו הודעה.", "מעולה");
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonAttachments.Upload", ex);
            await _popups.ShowAlert("ההעלאה נכשלה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו להעלות את הקובץ.", "סגור");
        }
        finally
        {
            _busy = false;
            _attach.Text = "📎 צרף קובץ";
            Render();
        }
    }
}

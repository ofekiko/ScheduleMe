using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// המורה כותב סיכום ושיעורי בית לשיעור שהתקיים. נשמר דרך השרת (saveLessonNote),
/// שבפעם הראשונה שולח לתלמיד/להורה התראה ומייל. אפשר לצרף עד 5 קבצים (דפי עבודה וכו').
/// כשהכל ריק (בלי טקסט ובלי קבצים) - הסיכום נמחק.
/// </summary>
public class LessonNoteEditorPage : ContentPage
{
    private readonly ScheduleEntry _lesson;
    private readonly PopupHost _popups = new();
    private readonly Editor _summary = NewEditor("מה עשינו בשיעור, מה הלך טוב, על מה צריך לעבוד...");
    private readonly Editor _homework = NewEditor("למשל: עמוד 45, תרגילים 1-6");
    private readonly Label _status = new() { FontSize = Theme.FontSmall, TextColor = Theme.TextMuted };
    private readonly Button _save;
    private readonly Button _attach;
    private readonly VerticalStackLayout _filesList = new() { Spacing = 6 };
    private readonly List<LessonFile> _files = new();
    private bool _exists;
    private bool _uploading;

    private const int MaxFiles = 5;

    public LessonNoteEditorPage(ScheduleEntry lesson)
    {
        _lesson = lesson;
        Title = "סיכום שיעור";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;

        _save = Theme.PrimaryButton("שמור");
        _save.IsEnabled = false; // עד שהסיכום הקיים נטען
        _save.Command = new Command(async () => await Save());

        _attach = Theme.SecondaryButton("+ צרף קובץ");
        _attach.IsEnabled = false;
        _attach.Command = new Command(async () => await Attach());

        // ראש: התלמיד, המקצוע והמועד
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        header.Add(new Border
        {
            WidthRequest = 46, HeightRequest = 46, StrokeThickness = 0,
            BackgroundColor = Theme.PrimarySoft,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Content = Theme.Icon("edit_note", Theme.Primary, 26)
        }, 0, 0);
        header.Add(new VerticalStackLayout
        {
            Spacing = 0,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = $"{lesson.StudentName} · {lesson.Subject}", FontSize = 19, FontAttributes = FontAttributes.None, TextColor = Theme.Text },
                new Label { Text = $"{DateTime.Parse(lesson.DateString).ToString("dddd d/M/yyyy", new System.Globalization.CultureInfo("he-IL"))} · {lesson.StartTimeString}", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted }
            }
        }, 1, 0);

        var form = new VerticalStackLayout
        {
            Padding = new Thickness(16, 18, 16, 30),
            Spacing = 14,
            MaximumWidthRequest = 600,
            Children =
            {
                header,
                _status,
                Section("notes", "סיכום השיעור", Framed(_summary)),
                Section("assignment", "שיעורי בית", Framed(_homework)),
                Section("attach_file", "קבצים מצורפים",
                    new Label { Text = "PDF, תמונה, Word וכו' - עד 15MB לקובץ, עד 5 קבצים.", FontSize = 12, TextColor = Theme.TextFaint },
                    _filesList,
                    _attach),
                _save
            }
        };

        Content = new Grid { Children = { new ScrollView { Content = form }, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private static Editor NewEditor(string placeholder) => new()
    {
        Placeholder = placeholder,
        AutoSize = EditorAutoSizeOption.TextChanges,
        MinimumHeightRequest = 110,
        MaxLength = 3000,
        FontSize = Theme.FontBody,
        TextColor = Theme.Text,
        PlaceholderColor = Theme.TextFaint,
        BackgroundColor = Colors.Transparent
    };

    /// <summary>שדה טקסט במסגרת לבנה.</summary>
    private static View Framed(View input) => new Border
    {
        BackgroundColor = Theme.Surface,
        Stroke = Theme.Line,
        StrokeThickness = 1,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Padding = new Thickness(10, 4),
        Content = input
    };

    /// <summary>כרטיס עם כותרת ואייקון.</summary>
    private static View Section(string icon, string title, params View[] children)
    {
        var stack = new VerticalStackLayout { Spacing = 8, Children = { Theme.Meta(icon, title, Theme.Text) } };
        ((Label)((HorizontalStackLayout)stack.Children[0]).Children[1]).FontAttributes = FontAttributes.None;
        ((Label)((HorizontalStackLayout)stack.Children[0]).Children[1]).FontSize = Theme.FontBody;
        foreach (var c in children) stack.Children.Add(c);
        return Theme.Card(stack, new Thickness(14, 12));
    }

    private async Task Load()
    {
        try
        {
            var note = await FirebaseService.Db.Child("LessonNotes").Child(CloudFunctions.LessonNoteKey(_lesson)).OnceSingleAsync<LessonNote>();
            _exists = note != null;
            _summary.Text = note?.Summary ?? "";
            _homework.Text = note?.Homework ?? "";
            _files.Clear();
            if (note?.Files != null) _files.AddRange(note.Files.Where(f => !string.IsNullOrEmpty(f.Path)));
            RenderFiles();
            _status.Text = _exists
                ? "התלמיד כבר רואה את הסיכום הזה. שינויים יתעדכנו אצלו בלי הודעה נוספת."
                : "אחרי השמירה התלמיד (או ההורה) יקבל התראה ומייל עם הסיכום.";
            _save.IsEnabled = true;
            _attach.IsEnabled = _files.Count < MaxFiles;
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNoteEditor.Load", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לטעון את הסיכום.", "סגור");
        }
    }

    private async Task Save()
    {
        string summary = _summary.Text?.Trim() ?? "";
        string homework = _homework.Text?.Trim() ?? "";

        if (_uploading)
        {
            await _popups.ShowAlert("רגע", "הקובץ עדיין עולה. שמור כשההעלאה תסתיים.", "הבנתי");
            return;
        }

        if (summary.Length == 0 && homework.Length == 0 && _files.Count == 0)
        {
            if (!_exists)
            {
                await _popups.ShowAlert("ריק", "כתוב סיכום או שיעורי בית, או צרף קובץ.", "הבנתי");
                return;
            }
            if (!await _popups.ShowConfirm("מחיקת הסיכום", "אין טקסט ואין קבצים. למחוק את הסיכום של השיעור הזה?", "כן, מחק", "ביטול"))
                return;
        }

        _save.IsEnabled = false;
        try
        {
            using (_popups.Busy("שומר את הסיכום..."))
                await CloudFunctions.SaveLessonNote(_lesson, summary, homework, _files);
            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNoteEditor.Save", ex);
            await _popups.ShowAlert("לא נשמר", ex is CloudFunctionException ? ex.Message : "לא הצלחנו לשמור. נסה שוב.", "סגור");
            _save.IsEnabled = true;
        }
    }

    // ---------------- קבצים ----------------

    private void RenderFiles()
    {
        _filesList.Children.Clear();
        foreach (var file in _files.ToList())
        {
            var f = file;
            _filesList.Children.Add(Theme.FileRow(f,
                string.IsNullOrEmpty(f.Url) ? null : async () => await OpenFile(f),
                () =>
                {
                    // נמחק מ-Storage רק בשמירה (אם יוצאים בלי לשמור - הקובץ נשאר)
                    _files.Remove(f);
                    RenderFiles();
                    _attach.IsEnabled = !_uploading && _files.Count < MaxFiles;
                }));
        }
    }

    private async Task OpenFile(LessonFile file)
    {
        try
        {
            await Launcher.OpenAsync(new Uri(file.Url!));
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNoteEditor.OpenFile", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לפתוח את הקובץ.", "סגור");
        }
    }

    private async Task Attach()
    {
        if (_files.Count >= MaxFiles)
        {
            await _popups.ShowAlert("יותר מדי קבצים", $"אפשר לצרף עד {MaxFiles} קבצים לסיכום.", "הבנתי");
            return;
        }

        FileResult? picked;
        try
        {
            picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "בחר קובץ לצירוף" });
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNoteEditor.Pick", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לפתוח את בחירת הקבצים.", "סגור");
            return;
        }
        if (picked == null) return;

        _uploading = true;
        _attach.IsEnabled = false;
        _attach.Text = "מעלה...";
        try
        {
            await using var stream = await picked.OpenReadAsync();
            if (stream.CanSeek && stream.Length > CloudFunctions.MaxFileBytes)
            {
                await _popups.ShowAlert("קובץ גדול מדי", "אפשר לצרף קבצים עד 15MB.", "הבנתי");
                return;
            }
            LessonFile file;
            using (_popups.Busy("מעלה את הקובץ..."))
                file = await CloudFunctions.UploadLessonFile(CloudFunctions.LessonNoteKey(_lesson), picked.FileName, stream, picked.ContentType);
            _files.Add(file);
            RenderFiles();
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNoteEditor.Upload", ex);
            await _popups.ShowAlert("ההעלאה נכשלה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו להעלות את הקובץ.", "סגור");
        }
        finally
        {
            _uploading = false;
            _attach.Text = "+ צרף קובץ";
            _attach.IsEnabled = _files.Count < MaxFiles;
        }
    }
}
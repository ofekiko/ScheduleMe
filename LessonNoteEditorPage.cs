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
    private readonly Label _status = new() { FontSize = 13, TextColor = Color.FromArgb("#6B7280") };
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
        BackgroundColor = Theme.Surface;

        _save = new Button
        {
            Text = "שמור",
            BackgroundColor = Color.FromArgb("#2563EB"),
            TextColor = Colors.White,
            CornerRadius = 8,
            HeightRequest = 50,
            Margin = new Thickness(0, 15, 0, 0),
            IsEnabled = false, // עד שהסיכום הקיים נטען
            Command = new Command(async () => await Save())
        };

        _attach = new Button
        {
            Text = "📎 צרף קובץ",
            BackgroundColor = Color.FromArgb("#EFF6FF"),
            TextColor = Color.FromArgb("#111827"),
            CornerRadius = 8,
            FontAttributes = FontAttributes.Bold,
            IsEnabled = false,
            Command = new Command(async () => await Attach())
        };

        var form = new VerticalStackLayout
        {
            Padding = 25,
            Spacing = 8,
            Children =
            {
                new Label
                {
                    Text = $"{lesson.StudentName} · {lesson.Subject}",
                    FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#111827")
                },
                new Label
                {
                    Text = $"{DateTime.Parse(lesson.DateString):dd/MM/yyyy} בשעה {lesson.StartTimeString}",
                    FontSize = 14, TextColor = Color.FromArgb("#6B7280")
                },
                _status,
                Caption("📝 סיכום השיעור"),
                _summary,
                Caption("📚 שיעורי בית"),
                _homework,
                Caption("📎 קבצים מצורפים"),
                new Label { Text = "PDF, תמונה, Word וכו' - עד 15MB לקובץ.", FontSize = 12, TextColor = Color.FromArgb("#6B7280") },
                _filesList,
                _attach,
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
        TextColor = Color.FromArgb("#111827"),
        PlaceholderColor = Color.FromArgb("#9CA3AF"),
        BackgroundColor = Color.FromArgb("#FBFAF7")
    };

    private static Label Caption(string text) => new()
    {
        Text = text, FontSize = 16, FontAttributes = FontAttributes.Bold,
        TextColor = Color.FromArgb("#111827"), Margin = new Thickness(0, 10, 0, 0)
    };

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
            var row = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
                ColumnSpacing = 8,
                Padding = new Thickness(10, 6),
                BackgroundColor = Color.FromArgb("#FBFAF7")
            };
            var name = new Label
            {
                Text = $"📄 {file.Name} ({file.SizeText})",
                FontSize = 14,
                TextColor = Color.FromArgb("#111827"),
                VerticalOptions = LayoutOptions.Center,
                LineBreakMode = LineBreakMode.MiddleTruncation
            };
            if (!string.IsNullOrEmpty(file.Url))
            {
                var open = new TapGestureRecognizer();
                open.Tapped += async (s, e) => await OpenFile(file);
                name.GestureRecognizers.Add(open);
                name.TextColor = Color.FromArgb("#111827");
            }
            var remove = new Button
            {
                Text = "✕",
                BackgroundColor = Color.FromArgb("#FEE2E2"),
                TextColor = Color.FromArgb("#DC2626"),
                CornerRadius = 8,
                Padding = new Thickness(10, 0),
                HeightRequest = 34,
                Command = new Command(() =>
                {
                    // נמחק מ-Storage רק בשמירה (אם יוצאים בלי לשמור - הקובץ נשאר)
                    _files.Remove(file);
                    RenderFiles();
                    _attach.IsEnabled = !_uploading && _files.Count < MaxFiles;
                })
            };
            row.Add(name, 0, 0);
            row.Add(remove, 1, 0);
            _filesList.Children.Add(row);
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
        _attach.Text = "⏳ מעלה...";
        try
        {
            await using var stream = await picked.OpenReadAsync();
            if (stream.CanSeek && stream.Length > CloudFunctions.MaxFileBytes)
            {
                await _popups.ShowAlert("קובץ גדול מדי", "אפשר לצרף קבצים עד 15MB.", "הבנתי");
                return;
            }
            var file = await CloudFunctions.UploadLessonFile(CloudFunctions.LessonNoteKey(_lesson), picked.FileName, stream, picked.ContentType);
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
            _attach.Text = "📎 צרף קובץ";
            _attach.IsEnabled = _files.Count < MaxFiles;
        }
    }
}

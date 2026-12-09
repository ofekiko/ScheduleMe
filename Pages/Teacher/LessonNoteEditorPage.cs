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
    private readonly Button _addSheet;
    private readonly VerticalStackLayout _sheetsList = new() { Spacing = 6 };
    /// <summary>דפי עבודה מהספרייה שמצורפים לשיעורי הבית (עד 3).</summary>
    private readonly List<NoteWorksheet> _sheets = new();
    private const int MaxSheets = 3;
    private bool _exists;
    private bool _uploading;

    private const int MaxFiles = 5;

    public LessonNoteEditorPage(ScheduleEntry lesson)
    {
        _lesson = lesson;
        Title = "סיכום שיעור";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;

        _save = Theme.PrimaryButton("שמירה");
        _save.IsEnabled = false; // עד שהסיכום הקיים נטען
        _save.Command = new Command(async () => await Save());

        _attach = Theme.SecondaryButton("+ צרף קובץ");
        _attach.IsEnabled = false;
        _attach.Command = new Command(async () => await Attach());

        _addSheet = Theme.SecondaryButton("+ צירוף דף עבודה");
        _addSheet.IsEnabled = false;
        _addSheet.Command = new Command(async () => await PickSheet());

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
                Section("assignment", "שיעורי בית", Framed(_homework),
                    new Label { Text = "אפשר לצרף דף עבודה מהספרייה. התלמיד יראה אותו בשיעורי הבית, עם התשובות.", FontSize = 12, TextColor = Theme.TextFaint },
                    _sheetsList,
                    _addSheet),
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
            _sheets.Clear();
            if (note?.Worksheets != null) _sheets.AddRange(note.Worksheets.Where(w => !string.IsNullOrEmpty(w.Id)));
            RenderSheets();
            _status.Text = _exists
                ? "התלמיד כבר רואה את הסיכום הזה. שינויים יתעדכנו אצלו בלי הודעה נוספת."
                : "אחרי השמירה התלמיד (או ההורה) יקבל התראה ומייל עם הסיכום.";
            _save.IsEnabled = true;
            _attach.IsEnabled = _files.Count < MaxFiles;
            _addSheet.IsEnabled = _sheets.Count < MaxSheets;
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNoteEditor.Load", ex);
            await _popups.ShowAlert("הסיכום לא נטען", "נסה שוב.", "סגירה");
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

        if (summary.Length == 0 && homework.Length == 0 && _files.Count == 0 && _sheets.Count == 0)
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
                await CloudFunctions.SaveLessonNote(_lesson, summary, homework, _files, _sheets.Select(w => w.Id));
            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            AppLog.Error("LessonNoteEditor.Save", ex);
            await _popups.ShowAlert("לא נשמר", ex is CloudFunctionException ? ex.Message : "לא הצלחנו לשמור. נסה שוב.", "סגירה");
            _save.IsEnabled = true;
        }
    }

    // ---------------- דפי עבודה ----------------

    private void RenderSheets()
    {
        _sheetsList.Children.Clear();
        foreach (var sheet in _sheets.ToList())
        {
            var w = sheet;
            var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10 };
            grid.Add(Theme.Icon("description", Theme.ButtonText, 20), 0, 0);
            grid.Add(new Label { Text = string.IsNullOrEmpty(w.Level) ? w.Title : $"{w.Title} · {w.Level}", FontSize = Theme.FontBody, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation }, 1, 0);
            var remove = Theme.Icon("close", Theme.TextMuted, 20);
            remove.Padding = new Thickness(6);
            remove.OnTap(() => { _sheets.Remove(w); RenderSheets(); _addSheet.IsEnabled = _sheets.Count < MaxSheets; });
            SemanticProperties.SetDescription(remove, $"הסרה של {w.Title}");
            grid.Add(remove, 2, 0);
            _sheetsList.Children.Add(Theme.Card(grid, new Thickness(12, 8)));
        }
    }

    /// <summary>בחירת דף מהספרייה: כיתה, תחום, נושא ואז הדף.</summary>
    private async Task PickSheet()
    {
        if (_sheets.Count >= MaxSheets) { await _popups.ShowAlert("יותר מדי דפים", $"אפשר לצרף עד {MaxSheets} דפי עבודה.", "הבנתי"); return; }
        List<Worksheet> all;
        try
        {
            using (_popups.Busy("טוען את הדפים..."))
                all = (await FirebaseService.Db.Child("Worksheets").Child("Items").OnceAsync<Worksheet>())
                    .Where(i => i.Object != null).Select(i => { i.Object.Id = i.Key; return i.Object; }).ToList();
        }
        catch (Exception ex) { AppLog.Error("LessonNoteEditor.Sheets", ex); await _popups.ShowAlert("הדפים לא נטענו", "נסה שוב.", "סגירה"); return; }
        if (all.Count == 0) { await _popups.ShowAlert("אין דפים", "עוד אין דפי עבודה בספרייה.", "הבנתי"); return; }

        string[] order = { "ז'", "ח'", "ט'", "י'", "י\"א", "י\"ב" };
        var grades = all.Select(w => w.Grade).Distinct().OrderBy(g => Array.IndexOf(order, g) is int i && i >= 0 ? i : 100).ThenBy(g => g).ToArray();
        string? grade = await _popups.ShowActionSheet("לאיזו כיתה?", "ביטול", null, grades.Select(g => $"כיתה {g}").ToArray());
        if (grade == null) return;
        var inGrade = all.Where(w => $"כיתה {w.Grade}" == grade).ToList();

        string FieldOf(Worksheet w) => string.IsNullOrEmpty(w.Field) ? "מתמטיקה" : w.Field;
        var fields = inGrade.Select(FieldOf).Distinct().OrderBy(f => f == "מתמטיקה" ? 0 : 1).ToArray();
        string? field = fields.Length == 1 ? fields[0] : await _popups.ShowActionSheet("איזה תחום?", "ביטול", null, fields);
        if (field == null) return;
        var inField = inGrade.Where(w => FieldOf(w) == field).ToList();

        var subjects = inField.Select(w => w.Subject).Distinct().OrderBy(s => s == "מבחנים" ? 0 : 1).ThenBy(s => s).ToArray();
        string? subject = await _popups.ShowActionSheet("איזה נושא?", "ביטול", null, subjects);
        if (subject == null) return;

        string[] levels = { "בסיסי", "בינוני", "מתקדם", "3 יחידות", "4 יחידות", "5 יחידות" };
        var options = inField.Where(w => w.Subject == subject && !_sheets.Any(s => s.Id == w.Id))
            .OrderBy(w => w.Level == null ? 0 : Array.IndexOf(levels, w.Level) + 1).ThenBy(w => w.Title).ToList();
        if (options.Count == 0) { await _popups.ShowAlert("כבר צורף", "כל הדפים בנושא הזה כבר מצורפים.", "הבנתי"); return; }
        string SheetLabel(Worksheet w) => string.IsNullOrEmpty(w.Level) ? w.Title : $"{w.Title} · {w.Level}";
        var labels = options.Select(SheetLabel).ToList();
        // שני דפים עם אותו שם ורמה: מספרים אותם כדי שיהיה אפשר להבדיל
        for (int i = 0; i < labels.Count; i++)
            if (labels.Count(l => l == labels[i]) > 1) labels[i] += $" ({i + 1})";
        string? picked = options.Count == 1 ? labels[0] : await _popups.ShowActionSheet("איזה דף?", "ביטול", null, labels.ToArray());
        if (picked == null) return;
        var chosen = options[labels.IndexOf(picked)];
        _sheets.Add(new NoteWorksheet { Id = chosen.Id, Title = chosen.Title, Level = chosen.Level, Url = chosen.Url, AnswersUrl = chosen.AnswersUrl });
        RenderSheets();
        _addSheet.IsEnabled = _sheets.Count < MaxSheets;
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
            await _popups.ShowAlert("הקובץ לא נפתח", "נסה שוב.", "סגירה");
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
            await _popups.ShowAlert("בחירת הקבצים לא נפתחה", "נסה שוב.", "סגירה");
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
            await _popups.ShowAlert("ההעלאה נכשלה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו להעלות את הקובץ.", "סגירה");
        }
        finally
        {
            _uploading = false;
            _attach.Text = "+ צרף קובץ";
            _attach.IsEnabled = _files.Count < MaxFiles;
        }
    }
}
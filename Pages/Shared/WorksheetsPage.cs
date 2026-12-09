using Firebase.Database.Query;
using Microsoft.Maui.Controls.Shapes;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "דפי עבודה" (השם ניתן לשינוי ע"י המורה): ספרייה של דפים מסודרת לפי כיתה ואז נושא.
/// תלמיד: נפתח על הכיתה שלו, רואה תיקייה לכל נושא, ולחיצה על דף פותחת אותו.
/// מורה: אותו מסך, ועוד הוספת דף, שינוי שם / העברה / מחיקה של דף, ושינוי השם של הטאב כולו.
/// הנתונים ב-/Worksheets (Title + Items), הקבצים ב-Storage תחת Worksheets/.
/// </summary>
public class WorksheetsPage : ContentPage
{
    public const string DefaultTitle = "דפי עבודה";
    private const string TitleCacheKey = "worksheets_title";

    /// <summary>סדר הכיתות (כמו בהרשמה). כיתה שלא ברשימה מופיעה אחריהן.</summary>
    private static readonly string[] GradeOrder = { "א'", "ב'", "ג'", "ד'", "ה'", "ו'", "ז'", "ח'", "ט'", "י'", "י\"א", "י\"ב" };
    private static readonly string[] Levels = { "בסיסי", "מתקדם" };

    private readonly bool _teacher;
    private readonly PopupHost _popups = new();
    private readonly ContentView _top = new();
    private readonly VerticalStackLayout _body = new() { Padding = new Thickness(16, 10, 16, 24), Spacing = 10 };
    private readonly RefreshView _refresh;

    private List<Worksheet> _items = new();
    private string _title;
    private string? _grade;
    private string? _subject;
    private bool _loaded;

    public static string CachedTitle => Preferences.Default.Get(TitleCacheKey, DefaultTitle);

    public WorksheetsPage(bool teacher)
    {
        _teacher = teacher;
        _title = CachedTitle;
        Title = _title;
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        NavigationPage.SetHasNavigationBar(this, false);

        _refresh = new RefreshView { Content = new ScrollView { Content = _body }, RefreshColor = Theme.Primary };
        _refresh.Refreshing += async (s, e) => { await Load(); _refresh.IsRefreshing = false; };

        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) } };
        layout.Add(_top, 0, 0);
        layout.Add(_refresh, 0, 1);
        if (_teacher)
        {
            var add = Theme.PrimaryButton("הוספת דף עבודה");
            add.Margin = new Thickness(16, 6, 16, 10);
            add.Clicked += async (s, e) => await AddWorksheet();
            layout.Add(add, 0, 2);
        }
        Content = new Grid { Children = { layout, _popups } };
        BuildTop();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    /// <summary>כפתור "חזור" של הטלפון בתוך נושא: חוזר לרשימת הנושאים.</summary>
    protected override bool OnBackButtonPressed()
    {
        if (_subject != null) { _subject = null; Render(); return true; }
        return base.OnBackButtonPressed();
    }

    private void BuildTop()
    {
        if (_teacher)
        {
            var edit = new Border
            {
                WidthRequest = 40, HeightRequest = 40, StrokeThickness = 0, BackgroundColor = Theme.ButtonBg,
                StrokeShape = new RoundRectangle { CornerRadius = 13 },
                Content = Theme.Icon("edit", Theme.ButtonText, 20)
            }.OnTap(async () => await RenamePage());
            _top.Content = Theme.FloatingBar(TeacherMenu.Burger(this), _title, edit);
        }
        else _top.Content = StudentMenu.TopBar(this, _title, _popups);
    }

    private void SetTitle(string title)
    {
        _title = string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim();
        Preferences.Default.Set(TitleCacheKey, _title);
        Title = _title;
        if (Parent is Page nav) nav.Title = _title; // השם בטאב
        BuildTop();
    }

    // ---------------- טעינה ----------------

    private string? _itemsSig;

    private async Task Load()
    {
        if (!_loaded && _body.Children.Count == 0)
            _body.Children.Add(new GradientSpinner { Margin = new Thickness(0, 80, 0, 0) });
        try
        {
            var titleTask = FirebaseService.Db.Child("Worksheets").Child("Title").OnceSingleAsync<string>();
            var itemsTask = FirebaseService.Db.Child("Worksheets").Child("Items").OnceAsync<Worksheet>();
            string? title = await titleTask;
            var items = await itemsTask;
            var fresh = items.Where(i => i.Object != null).Select(i => { i.Object.Id = i.Key; return i.Object; }).ToList();
            // אותם דפים כמו שמוצגים - לא בונים מחדש (חזרה לטאב בלי תקיעה)
            string sig = Newtonsoft.Json.JsonConvert.SerializeObject(fresh.Select(w => new { w.Id, w }));
            bool same = _loaded && sig == _itemsSig && (title ?? DefaultTitle) == _title;
            _itemsSig = sig;
            _items = fresh;
            if (same) return;
            if ((title ?? DefaultTitle) != _title) SetTitle(title ?? DefaultTitle);
            if (!_loaded) _grade = await DefaultGrade();
            _loaded = true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Worksheets.Load", ex);
            if (!_loaded)
            {
                _body.Children.Clear();
                _body.Children.Add(Empty("הדפים לא נטענו. משכו למטה כדי לנסות שוב."));
            }
            return;
        }
        Render();
    }

    /// <summary>תלמיד: הכיתה שלו (או של אחד הילדים) אם יש בה דפים. אחרת - הכיתה הראשונה שיש בה דפים.</summary>
    private async Task<string?> DefaultGrade()
    {
        var grades = Grades();
        if (!_teacher && FirebaseService.CurrentUid is { } uid)
        {
            try
            {
                var me = await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
                var mine = new List<string?> { me?.Grade };
                if (me?.Kids != null) mine.AddRange(me.Kids.Values.Select(k => k?.Grade));
                var match = mine.FirstOrDefault(g => g != null && grades.Contains(g));
                if (match != null) return match;
            }
            catch (Exception ex) { AppLog.Error("Worksheets.MyGrade", ex); }
        }
        return grades.FirstOrDefault();
    }

    private List<string> Grades() => SortGrades(_items.Select(i => i.Grade));

    private static List<string> SortGrades(IEnumerable<string> grades) =>
        grades.Where(g => !string.IsNullOrWhiteSpace(g)).Distinct()
            .OrderBy(g => Array.IndexOf(GradeOrder, g) is int i && i >= 0 ? i : 100).ThenBy(g => g).ToList();

    // ---------------- תצוגה ----------------

    private void Render()
    {
        _body.Children.Clear();
        var grades = Grades();
        if (grades.Count == 0)
        {
            _body.Children.Add(Empty(_teacher ? "עוד אין דפי עבודה. לחצו על \"הוספת דף עבודה\" כדי להעלות את הראשון." : "עוד אין כאן דפי עבודה."));
            return;
        }
        if (_grade == null || !grades.Contains(_grade)) { _grade = grades[0]; _subject = null; }

        if (_subject == null) RenderSubjects(grades);
        else RenderSheets();
    }

    private void RenderSubjects(List<string> grades)
    {
        // הכיתות בשורה אחת שגוללים הצידה
        var row = new HorizontalStackLayout { Spacing = 6 };
        foreach (var g in grades)
        {
            string grade = g;
            row.Children.Add(Chip(GradeLabel(grade), grade == _grade, () => { _grade = grade; _subject = null; Render(); }));
        }
        _body.Children.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = row });

        var subjects = _items.Where(i => i.Grade == _grade).GroupBy(i => i.Subject).OrderBy(g => g.Key).ToList();
        _body.Children.Add(new Label
        {
            Text = $"{GradeLabel(_grade!)} · {(subjects.Count == 1 ? "נושא אחד" : $"{subjects.Count} נושאים")}",
            FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, Margin = new Thickness(2, 4, 2, 0)
        });

        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10, RowSpacing = 10 };
        for (int i = 0; i < subjects.Count; i++)
        {
            if (i % 2 == 0) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            string subject = subjects[i].Key;
            int count = subjects[i].Count();
            var folder = Theme.Card(new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    Theme.Icon("folder", Theme.ButtonText, 26),
                    new Label { Text = subject, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.WordWrap },
                    new Label { Text = count == 1 ? "דף אחד" : $"{count} דפים", FontSize = 12, TextColor = Theme.TextMuted }
                }
            }, new Thickness(12));
            folder.OnTap(() => { _subject = subject; Render(); });
            grid.Add(folder, i % 2, i / 2);
        }
        _body.Children.Add(grid);
    }

    private void RenderSheets()
    {
        // שורת מיקום: חזרה לנושאים + שם הנושא
        var back = new HorizontalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Icon("arrow_forward", Theme.ButtonText, 20),
                new Label { Text = GradeLabel(_grade!), FontSize = Theme.FontSmall, TextColor = Theme.ButtonText, VerticalOptions = LayoutOptions.Center },
                Theme.Icon("chevron_left", Theme.TextFaint, 18),
                new Label { Text = _subject, FontSize = Theme.FontSmall, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center }
            }
        }.OnTap(() => { _subject = null; Render(); });
        _body.Children.Add(back);

        var sheets = _items.Where(i => i.Grade == _grade && i.Subject == _subject)
            .OrderBy(i => i.Level == null ? 0 : Array.IndexOf(Levels, i.Level) + 1).ThenByDescending(i => i.At).ToList();
        if (sheets.Count == 0) { _subject = null; Render(); return; }
        foreach (var w in sheets) _body.Children.Add(SheetRow(w));
    }

    private View SheetRow(Worksheet w)
    {
        var name = new HorizontalStackLayout { Spacing = 6 };
        name.Children.Add(new Label { Text = w.Title, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.TailTruncation, VerticalOptions = LayoutOptions.Center });
        if (!string.IsNullOrEmpty(w.Level))
            name.Children.Add(new Border
            {
                StrokeThickness = 0, BackgroundColor = Theme.ButtonBg, Padding = new Thickness(6, 1),
                StrokeShape = new RoundRectangle { CornerRadius = 6 }, VerticalOptions = LayoutOptions.Center,
                Content = new Label { Text = w.Level, FontSize = 11, TextColor = Theme.TextMuted }
            });

        string kind = Theme.FileIcon(w.AsFile) switch { "picture_as_pdf" => "PDF", "image" => "תמונה", _ => "מסמך" };
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8
        };
        var text = new VerticalStackLayout
        {
            Spacing = 1, VerticalOptions = LayoutOptions.Center,
            Children = { name, new Label { Text = $"{kind} · {w.AsFile.SizeText}", FontSize = 12, TextColor = Theme.TextFaint } }
        };
        // אצל המורה לחיצה על השם פותחת את הפעולות (עריכה, מחיקה), אצל התלמיד את הדף
        text.OnTap(async () => { if (_teacher) await SheetActions(w); else await Open(w); });
        grid.Add(text, 0, 0);

        var download = new Border
        {
            WidthRequest = 44, HeightRequest = 40, StrokeThickness = 1, Stroke = Theme.ChipBorder, BackgroundColor = Theme.Surface,
            StrokeShape = new RoundRectangle { CornerRadius = 10 }, VerticalOptions = LayoutOptions.Center,
            Content = Theme.Icon("download", Theme.ButtonText, 20)
        }.OnTap(async () => await Download(w));
        SemanticProperties.SetDescription(download, $"הורדה של {w.Title}");
        grid.Add(download, 1, 0);

        grid.Add(new Border
        {
            HeightRequest = 40, StrokeThickness = 0, BackgroundColor = Theme.Primary, Padding = new Thickness(16, 0),
            StrokeShape = new RoundRectangle { CornerRadius = 10 }, VerticalOptions = LayoutOptions.Center,
            Content = new Label { Text = "פתיחה", FontSize = Theme.FontSmall, TextColor = Theme.OnPrimary, VerticalOptions = LayoutOptions.Center }
        }.OnTap(async () => await Open(w)), 2, 0);

        return Theme.Card(grid, new Thickness(12, 10));
    }

    private static View Empty(string text) => new Label
    {
        Text = text, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted,
        HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(16, 60, 16, 0)
    };

    private static string GradeLabel(string grade) => GradeOrder.Contains(grade) ? $"כיתה {grade}" : grade;

    /// <summary>תווית לבחירה (כיתה / נושא / רמה). הנבחרת מלאה.</summary>
    private static Border Chip(string text, bool on, Action tap) => new Border
    {
        StrokeThickness = on ? 0 : 1, Stroke = Theme.ChipBorder,
        BackgroundColor = on ? Theme.Primary : Theme.Surface,
        StrokeShape = new RoundRectangle { CornerRadius = 12 },
        Padding = new Thickness(12, 7),
        Content = new Label { Text = text, FontSize = Theme.FontSmall, TextColor = on ? Theme.OnPrimary : Theme.ButtonText }
    }.OnTap(tap);

    private async Task Open(Worksheet w)
    {
        try { await Launcher.OpenAsync(new Uri(w.Url)); }
        catch (Exception ex) { AppLog.Error("Worksheets.Open", ex); await _popups.ShowAlert("הדף לא נפתח", "נסו שוב בעוד רגע.", "סגירה"); }
    }

    /// <summary>מוריד את הדף לתיקיית ההורדות של הטלפון (עם התראה כשההורדה מסתיימת).</summary>
    private async Task Download(Worksheet w)
    {
        try
        {
            string ext = System.IO.Path.GetExtension(w.Name ?? "");
            if (string.IsNullOrEmpty(ext)) ext = Theme.FileIcon(w.AsFile) == "picture_as_pdf" ? ".pdf" : "";
            string file = string.Join(" ", (w.Title ?? "דף עבודה").Split(System.IO.Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim() + ext;
#if ANDROID
            var dm = (Android.App.DownloadManager)Android.App.Application.Context.GetSystemService(Android.Content.Context.DownloadService)!;
            var req = new Android.App.DownloadManager.Request(Android.Net.Uri.Parse(w.Url));
            req.SetTitle(file);
            req.SetNotificationVisibility(Android.App.DownloadVisibility.VisibleNotifyCompleted);
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
                req.SetDestinationInExternalPublicDir(Android.OS.Environment.DirectoryDownloads, file);
            else
                req.SetDestinationInExternalFilesDir(Android.App.Application.Context, Android.OS.Environment.DirectoryDownloads, file);
            dm.Enqueue(req);
            PopupHost.Toast("הדף יורד לתיקיית ההורדות");
#else
            await Launcher.OpenAsync(new Uri(w.Url));
#endif
        }
        catch (Exception ex) { AppLog.Error("Worksheets.Download", ex); await _popups.ShowAlert("הדף לא ירד", "נסו שוב בעוד רגע.", "סגירה"); }
    }

    // ---------------- המורה ----------------

    private async Task RenamePage()
    {
        string? name = await _popups.ShowPrompt("השם של הדף", "השם יופיע בטאב, אצלך ואצל התלמידים.", "שמירה", "ביטול", _title);
        if (string.IsNullOrWhiteSpace(name) || name.Trim() == _title) return;
        name = name.Trim();
        if (name.Length > 30) { await _popups.ShowAlert("השם ארוך מדי", "עד 30 תווים.", "הבנתי"); return; }
        try
        {
            await FirebaseService.Db.Child("Worksheets").Child("Title").PutAsync(Newtonsoft.Json.JsonConvert.SerializeObject(name));
            SetTitle(name);
        }
        catch (Exception ex) { AppLog.Error("Worksheets.Rename", ex); await _popups.ShowAlert("השם לא נשמר", "נסו שוב.", "סגירה"); }
    }

    private async Task SheetActions(Worksheet w)
    {
        const string open = "פתיחה", rename = "שינוי פרטים", delete = "מחיקה";
        string? choice = await _popups.ShowActionSheet(w.Title, "ביטול",
            new PopupAction(open, Icon: "open_in_new"),
            new PopupAction(rename, Icon: "edit"),
            new PopupAction(delete, TextColor: Theme.Danger, Icon: "delete"));
        if (choice == open) await Open(w);
        else if (choice == rename)
        {
            if (await EditDetails(w, isNew: false))
                await SaveItem(w);
        }
        else if (choice == delete)
        {
            if (!await _popups.ShowConfirm("מחיקת דף", $"למחוק את \"{w.Title}\"? התלמידים כבר לא יראו אותו.", "מחיקה", "ביטול")) return;
            try
            {
                using (_popups.Busy("מוחק..."))
                {
                    await FirebaseService.Db.Child("Worksheets").Child("Items").Child(w.Id).DeleteAsync();
                    await CloudFunctions.DeleteStorageFile(w.Path);
                }
                _items.Remove(w);
                Render();
            }
            catch (Exception ex) { AppLog.Error("Worksheets.Delete", ex); await _popups.ShowAlert("הדף לא נמחק", "נסו שוב.", "סגירה"); }
        }
    }

    private async Task AddWorksheet()
    {
        FileResult? picked;
        try { picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "בחירת דף עבודה" }); }
        catch (Exception ex) { AppLog.Error("Worksheets.Pick", ex); return; }
        if (picked == null) return;

        var w = new Worksheet
        {
            Title = System.IO.Path.GetFileNameWithoutExtension(picked.FileName),
            Name = picked.FileName,
            ContentType = picked.ContentType,
            Grade = _grade ?? "",
            Subject = _subject ?? ""
        };
        if (!await EditDetails(w, isNew: true)) return;

        try
        {
            await using var stream = await picked.OpenReadAsync();
            if (stream.CanSeek && stream.Length > CloudFunctions.MaxFileBytes)
            {
                await _popups.ShowAlert("קובץ גדול מדי", "אפשר להעלות קבצים עד 15MB.", "הבנתי");
                return;
            }
            LessonFile file;
            using (_popups.Busy("מעלה את הדף..."))
                file = await CloudFunctions.UploadWorksheet(picked.FileName, stream, picked.ContentType);
            if (string.IsNullOrEmpty(file.Url)) throw new CloudFunctionException("upload", "ההעלאה לא הושלמה. נסו שוב.");
            w.Path = file.Path ?? "";
            w.Url = file.Url;
            w.Size = file.Size;
            w.ContentType = file.ContentType;
            w.At = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            w.Id = $"{DateTime.UtcNow:yyyyMMddHHmmss}{Guid.NewGuid():N}"[..24]; // מזהה חדש, לפי הזמן
            await SaveItem(w);
            if (!_items.Contains(w)) _items.Add(w);
            _grade = w.Grade;
            _subject = w.Subject;
            Render();
            PopupHost.Toast("הדף נוסף");
        }
        catch (Exception ex)
        {
            AppLog.Error("Worksheets.Add", ex);
            await _popups.ShowAlert("הדף לא נוסף", ex is CloudFunctionException ? ex.Message : "נסו שוב.", "סגירה");
        }
    }

    private async Task SaveItem(Worksheet w)
    {
        try
        {
            await FirebaseService.Db.Child("Worksheets").Child("Items").Child(w.Id).PutAsync(w);
            Render();
        }
        catch (Exception ex) { AppLog.Error("Worksheets.Save", ex); await _popups.ShowAlert("השינוי לא נשמר", "נסו שוב.", "סגירה"); }
    }

    /// <summary>טופס הפרטים: שם, כיתה, נושא ורמה. מחזיר false בביטול.</summary>
    private async Task<bool> EditDetails(Worksheet w, bool isNew)
    {
        string grade = w.Grade, subject = w.Subject;
        string? level = w.Level;
        var title = new Entry { Text = w.Title, FontSize = Theme.FontBody, TextColor = Theme.Text, Placeholder = "שם הדף", MaxLength = 100 };
        var form = new VerticalStackLayout { Spacing = 8 };
        var gradeRow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        var subjectRow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        var levelRow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        // נושא חדש: כותבים כאן (חלון נוסף מעל הטופס היה סוגר אותו)
        var newSubject = new Entry { FontSize = Theme.FontBody, TextColor = Theme.Text, Placeholder = "או נושא חדש", MaxLength = 40 };

        void Paint()
        {
            gradeRow.Children.Clear();
            foreach (var g in SortGrades(GradeOrder.Concat(_items.Select(i => i.Grade)).Append(grade)))
            {
                string gg = g;
                gradeRow.Children.Add(Spaced(Chip(gg, gg == grade, () => { grade = gg; Paint(); })));
            }

            subjectRow.Children.Clear();
            var subjects = _items.Where(i => i.Grade == grade).Select(i => i.Subject).Append(subject)
                .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().OrderBy(s => s).ToList();
            foreach (var s in subjects)
            {
                string ss = s;
                subjectRow.Children.Add(Spaced(Chip(ss, ss == subject, () => { subject = ss; Paint(); })));
            }

            levelRow.Children.Clear();
            foreach (var l in Levels.Cast<string?>().Append(null))
            {
                string? ll = l;
                levelRow.Children.Add(Spaced(Chip(ll ?? "בלי", ll == level, () => { level = ll; Paint(); })));
            }
        }
        Paint();

        form.Children.Add(Theme.SectionLabel("שם הדף"));
        form.Children.Add(new Border { Stroke = Theme.Line, StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 12 }, Padding = new Thickness(10, 0), Content = title });
        form.Children.Add(Theme.SectionLabel("כיתה"));
        form.Children.Add(gradeRow);
        form.Children.Add(Theme.SectionLabel("נושא"));
        form.Children.Add(subjectRow);
        form.Children.Add(new Border { Stroke = Theme.Line, StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 12 }, Padding = new Thickness(10, 0), Content = newSubject });
        form.Children.Add(Theme.SectionLabel("רמה (לא חובה)"));
        form.Children.Add(levelRow);

        while (true)
        {
            const string save = "שמירה";
            (form.Parent as Layout)?.Children.Remove(form);
            string? r = await _popups.ShowDetailsSheet(isNew ? "הוספת דף עבודה" : "פרטי הדף", form, "ביטול", new PopupAction(save));
            if (r != save) return false;
            if (!string.IsNullOrWhiteSpace(newSubject.Text)) subject = newSubject.Text.Trim();
            string t = (title.Text ?? "").Trim();
            string? missing = t.Length == 0 ? "שם הדף" : grade.Length == 0 ? "כיתה" : subject.Length == 0 ? "נושא" : null;
            if (missing == null)
            {
                w.Title = t; w.Grade = grade; w.Subject = subject.Length > 40 ? subject[..40] : subject; w.Level = level;
                return true;
            }
            await _popups.ShowAlert("חסר פרט", $"צריך לבחור {missing}.", "הבנתי");
        }
    }

    private static View Spaced(View v) { v.Margin = new Thickness(0, 0, 6, 6); return v; }
}

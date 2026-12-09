using Firebase.Database.Query;
using Microsoft.Maui.Controls.Shapes;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "דפי עבודה" (השם ניתן לשינוי ע"י המורה): תיקייה לכל כיתה, בכל כיתה מתמטיקה ומדעי המחשב,
/// ואז תיקייה לכל נושא ודפים. לחיצה על הטאב חוזרת למסך הפתיחה (בחירת כיתה).
/// מורה: אותו מסך, ועוד הוספת דף, שינוי שם / העברה / מחיקה של דף, ושינוי השם של הטאב כולו.
/// הנתונים ב-/Worksheets (Title + Items), הקבצים ב-Storage תחת Worksheets/.
/// </summary>
public class WorksheetsPage : ContentPage, ITabTap
{
    public const string DefaultTitle = "דפי עבודה";
    private const string TitleCacheKey = "worksheets_title";

    /// <summary>סדר הכיתות (כמו בהרשמה). כיתה שלא ברשימה מופיעה אחריהן.</summary>
    private static readonly string[] GradeOrder = { "א'", "ב'", "ג'", "ד'", "ה'", "ו'", "ז'", "ח'", "ט'", "י'", "י\"א", "י\"ב" };
    private static readonly string[] Levels = { "בסיסי", "מתקדם" };
    /// <summary>סדר הרמות ברשימת הדפים (כולל רמות המבחנים).</summary>
    private static readonly string[] LevelOrder = { "בסיסי", "בינוני", "מתקדם", "3 יחידות", "4 יחידות", "5 יחידות" };
    /// <summary>תיקיית המבחנים מופיעה ראשונה בכל תחום.</summary>
    private const string Exams = "מבחנים";
    private static IEnumerable<string> SortSubjects(IEnumerable<string> s) => s.OrderBy(x => x == Exams ? 0 : 1).ThenBy(x => x);
    /// <summary>התחומים. דף בלי תחום (כל הדפים הישנים) הוא מתמטיקה.</summary>
    private static readonly string[] Fields = { "מתמטיקה", "מדעי המחשב" };
    private static string FieldOf(Worksheet w) => string.IsNullOrEmpty(w.Field) ? Fields[0] : w.Field;

    private readonly bool _teacher;
    private readonly PopupHost _popups = new();
    private readonly ContentView _top = new();
    private readonly VerticalStackLayout _body = new() { Padding = new Thickness(16, 10, 16, 24), Spacing = 10 };
    private readonly RefreshView _refresh;

    private List<Worksheet> _items = new();
    private string _title;
    private string? _grade;
    private string? _field;
    private string? _subject;
    /// <summary>כיתה → הסימון על התיקייה שלה ("הכיתה שלך" / "הכיתה של עידן").</summary>
    private Dictionary<string, string> _myGrades = new();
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

    /// <summary>כפתור "חזור" של הטלפון: שלב אחד אחורה (דפים → נושאים → תחומים → כיתות).</summary>
    protected override bool OnBackButtonPressed()
    {
        if (_grade == null) return base.OnBackButtonPressed();
        Back();
        return true;
    }

    /// <summary>לחיצה על הטאב: חזרה למסך הפתיחה.</summary>
    public void OnTabTapped()
    {
        if (_grade == null && _field == null && _subject == null) return;
        _grade = _field = _subject = null;
        if (_loaded) Render();
    }

    private void Back()
    {
        if (_subject != null) _subject = null;
        else if (_field != null) _field = null;
        else _grade = null;
        Render();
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
            if (!_loaded) _myGrades = await MyGrades();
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

    /// <summary>
    /// הסימון על התיקיות במסך הפתיחה. תלמיד: "הכיתה שלך".
    /// הורה: "הכיתה של עידן" ליד הכיתה של כל ילד (שני ילדים באותה כיתה: "הכיתה של עידן ורועי").
    /// </summary>
    private async Task<Dictionary<string, string>> MyGrades()
    {
        var marks = new Dictionary<string, string>();
        if (_teacher || FirebaseService.CurrentUid is not { } uid) return marks;
        try
        {
            var me = await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
            if (me == null) return marks;
            if (me.IsParent)
            {
                foreach (var g in me.KidList.Where(k => !string.IsNullOrEmpty(k.Value.Grade)).GroupBy(k => k.Value.Grade!))
                    marks[g.Key] = "הכיתה של " + JoinNames(g.Select(k => k.Value.FullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]).ToList());
            }
            else if (!string.IsNullOrEmpty(me.Grade)) marks[me.Grade] = "הכיתה שלך";
        }
        catch (Exception ex) { AppLog.Error("Worksheets.MyGrade", ex); }
        return marks;
    }

    /// <summary>"עידן", "עידן ורועי", "עידן, רועי ונועה"</summary>
    private static string JoinNames(List<string> names) =>
        names.Count < 2 ? string.Concat(names) : $"{string.Join(", ", names.Take(names.Count - 1))} ו{names[^1]}";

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
        if (_grade != null && !grades.Contains(_grade)) _grade = _field = _subject = null;
        if (_grade == null) { RenderGrades(grades); return; }

        var inGrade = _items.Where(i => i.Grade == _grade).ToList();
        var fields = Fields.Where(f => inGrade.Any(i => FieldOf(i) == f)).ToList();
        if (_field != null && !fields.Contains(_field)) _field = _subject = null;
        if (_field == null) { RenderFields(inGrade, fields); return; }

        var inField = inGrade.Where(i => FieldOf(i) == _field).ToList();
        if (_subject != null && !inField.Any(i => i.Subject == _subject)) _subject = null;
        if (_subject == null) RenderSubjects(inField);
        else RenderSheets(inField);
    }

    /// <summary>כפתור "חזרה" בולט, ומתחתיו איפה נמצאים.</summary>
    private void AddNav(params string[] path)
    {
        var back = new Border
        {
            StrokeThickness = 1, Stroke = Theme.ChipBorder, BackgroundColor = Theme.PrimarySoft,
            StrokeShape = new RoundRectangle { CornerRadius = 20 }, Padding = new Thickness(12, 8, 16, 8),
            HorizontalOptions = LayoutOptions.Start,
            Content = new HorizontalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    Theme.Icon("arrow_forward", Theme.ButtonText, 20),
                    new Label { Text = "חזרה", FontSize = Theme.FontBody, TextColor = Theme.ButtonText, VerticalOptions = LayoutOptions.Center }
                }
            }
        }.OnTap(Back);
        SemanticProperties.SetDescription(back, "חזרה");
        _body.Children.Add(back);
        _body.Children.Add(new Label { Text = string.Join(" › ", path), FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, Margin = new Thickness(2, 0, 2, 2) });
    }

    /// <summary>תיקייה: אייקון, שם, ושורה קטנה מתחת (לא חובה). mine = סימון הכיתה של התלמיד / הילד.</summary>
    private static Border Folder(string icon, string name, string? sub, string? mine, Action tap)
    {
        var stack = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Icon(icon, Theme.ButtonText, 26),
                new Label { Text = name, FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.WordWrap }
            }
        };
        if (sub != null) stack.Children.Add(new Label { Text = sub, FontSize = 12, TextColor = Theme.TextMuted });
        if (mine != null)
            stack.Children.Add(new Border
            {
                StrokeThickness = 0, BackgroundColor = Theme.PrimarySoft, Padding = new Thickness(6, 1),
                StrokeShape = new RoundRectangle { CornerRadius = 6 }, HorizontalOptions = LayoutOptions.Start,
                Content = new Label { Text = mine, FontSize = 11, TextColor = Theme.ButtonText, LineBreakMode = LineBreakMode.WordWrap }
            });
        var card = Theme.Card(stack, new Thickness(12));
        if (mine != null) { card.Stroke = Theme.Primary; card.StrokeThickness = 2; }
        card.OnTap(tap);
        return card;
    }

/// <summary>שורה ברשימת הכיתות: תיקייה, שם, כמה דפים יש בכל תחום, וחץ.</summary>
    private Border GradeRow(string g, string counts, string? mine)
    {
        var name = new HorizontalStackLayout { Spacing = 8 };
        name.Children.Add(new Label { Text = GradeLabel(g), FontSize = Theme.FontBody, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center });
        if (mine != null)
            name.Children.Add(new Border
            {
                StrokeThickness = 0, BackgroundColor = Theme.PrimarySoft, Padding = new Thickness(6, 1),
                StrokeShape = new RoundRectangle { CornerRadius = 6 }, VerticalOptions = LayoutOptions.Center,
                Content = new Label { Text = mine, FontSize = 11, TextColor = Theme.ButtonText }
            });
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12
        };
        grid.Add(Theme.Icon("folder", Theme.ButtonText, 26), 0, 0);
        grid.Add(new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { name, new Label { Text = counts, FontSize = 12, TextColor = Theme.TextMuted } } }, 1, 0);
        grid.Add(Theme.Icon("chevron_left", Theme.TextFaint, 20), 2, 0);
        var card = Theme.Card(grid, new Thickness(14, 12));
        if (mine != null) { card.Stroke = Theme.Primary; card.StrokeThickness = 2; }
        card.OnTap(() => { _grade = g; Render(); });
        return card;
    }

    /// <summary>כרטיס תחום: אייקון גדול, שם, מספרים, והנושאים הראשונים.</summary>
    private Border FieldCard(string f, string sub, string preview)
    {
        var top = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        top.Add(Theme.Icon(f == Fields[0] ? "functions" : "code", Theme.ButtonText, 32), 0, 0);
        top.Add(new VerticalStackLayout
        {
            Spacing = 1, VerticalOptions = LayoutOptions.Center,
            Children = { new Label { Text = f, FontSize = Theme.FontBody + 1, TextColor = Theme.Text }, new Label { Text = sub, FontSize = 12, TextColor = Theme.TextMuted } }
        }, 1, 0);
        var card = Theme.Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children = { top, new Label { Text = preview, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, LineBreakMode = LineBreakMode.WordWrap } }
        }, new Thickness(16));
        card.OnTap(() => { _field = f; Render(); });
        return card;
    }

    private void AddGrid(List<View> cells, int cols)
    {
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (int c = 0; c < cols; c++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int i = 0; i < cells.Count; i++)
        {
            if (i % cols == 0) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            grid.Add(cells[i], i % cols, i / cols);
        }
        _body.Children.Add(grid);
    }

    // 1. מסך הפתיחה: תיקייה לכל כיתה
    private void RenderGrades(List<string> grades)
    {
        // הכיתה שלך (או של הילדים) ראשונה
        foreach (var g in grades.Where(_myGrades.ContainsKey).Concat(grades.Where(g => !_myGrades.ContainsKey(g))))
        {
            var counts = Fields.Select(f => (f, n: _items.Count(i => i.Grade == g && FieldOf(i) == f))).Where(x => x.n > 0)
                .Select((x, k) => k == 0 ? $"{x.f} {(x.n == 1 ? "דף אחד" : $"{x.n} דפים")}" : $"{x.f} {x.n}");
            _body.Children.Add(GradeRow(g, string.Join(" · ", counts), _myGrades.GetValueOrDefault(g)));
        }
    }

    // 2. בתוך כיתה: מתמטיקה / מדעי המחשב
    private void RenderFields(List<Worksheet> inGrade, List<string> fields)
    {
        AddNav(_title, GradeLabel(_grade!));
        foreach (var f in fields)
        {
            var own = inGrade.Where(i => FieldOf(i) == f).ToList();
            var subs = SortSubjects(own.Select(i => i.Subject).Distinct()).ToList();
            string preview = string.Join(" · ", subs.Take(4)) + (subs.Count > 4 ? $" · ועוד {subs.Count - 4}" : "");
            string sub = $"{(subs.Count == 1 ? "נושא אחד" : $"{subs.Count} נושאים")} · {(own.Count == 1 ? "דף אחד" : $"{own.Count} דפים")}";
            _body.Children.Add(FieldCard(f, sub, preview));
        }
    }

    // 3. נושאים
    private void RenderSubjects(List<Worksheet> inField)
    {
        AddNav(_title, GradeLabel(_grade!), _field!);
        AddGrid(inField.GroupBy(i => i.Subject).OrderBy(g => g.Key == Exams ? 0 : 1).ThenBy(g => g.Key).Select(g =>
        {
            int n = g.Count();
            return g.Key == Exams
                ? (View)Folder("assignment_turned_in", g.Key, n == 1 ? "מבחן אחד" : $"{n} מבחנים", null, () => { _subject = g.Key; Render(); })
                : Folder("folder", g.Key, n == 1 ? "דף אחד" : $"{n} דפים", null, () => { _subject = g.Key; Render(); });
        }).ToList(), 2);
    }

    // 4. דפים
    private void RenderSheets(List<Worksheet> inField)
    {
        AddNav(GradeLabel(_grade!), _field!, _subject!);
        var sheets = inField.Where(i => i.Subject == _subject)
            .OrderBy(i => i.Level == null ? 0 : Array.IndexOf(LevelOrder, i.Level) + 1).ThenByDescending(i => i.At).ToList();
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

        if (!string.IsNullOrEmpty(w.AnswersUrl))
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            grid.RowSpacing = 8;
            var answers = new Border
            {
                HeightRequest = 36, StrokeThickness = 1, Stroke = Theme.ChipBorder, BackgroundColor = Theme.Surface, Padding = new Thickness(12, 0),
                StrokeShape = new RoundRectangle { CornerRadius = 10 }, HorizontalOptions = LayoutOptions.Start,
                Content = new HorizontalStackLayout
                {
                    Spacing = 4,
                    Children = { Theme.Icon("check_circle", Theme.ButtonText, 18), new Label { Text = "תשובות", FontSize = Theme.FontSmall, TextColor = Theme.ButtonText, VerticalOptions = LayoutOptions.Center } }
                }
            }.OnTap(async () => await OpenUrl(w.AnswersUrl!));
            SemanticProperties.SetDescription(answers, $"התשובות של {w.Title}");
            grid.Add(answers, 0, 1);
            Grid.SetColumnSpan(answers, 3);
        }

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

    private Task Open(Worksheet w) => OpenUrl(w.Url);

    private async Task OpenUrl(string url)
    {
        try { await Launcher.OpenAsync(new Uri(url)); }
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
            Field = _field == Fields[0] ? null : _field,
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
            _field = FieldOf(w);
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
        string grade = w.Grade, subject = w.Subject, field = FieldOf(w);
        string? level = w.Level;
        var title = new Entry { Text = w.Title, FontSize = Theme.FontBody, TextColor = Theme.Text, Placeholder = "שם הדף", MaxLength = 100 };
        var form = new VerticalStackLayout { Spacing = 8 };
        var gradeRow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        var subjectRow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        var fieldRow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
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

            fieldRow.Children.Clear();
            foreach (var fl in Fields)
            {
                string ff = fl;
                fieldRow.Children.Add(Spaced(Chip(ff, ff == field, () => { field = ff; Paint(); })));
            }

            subjectRow.Children.Clear();
            var subjects = _items.Where(i => i.Grade == grade && FieldOf(i) == field).Select(i => i.Subject).Append(subject)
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
        form.Children.Add(Theme.SectionLabel("תחום"));
        form.Children.Add(fieldRow);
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
                w.Field = field == Fields[0] ? null : field; // מתמטיקה נשמר בלי תחום, כמו הדפים הישנים
                return true;
            }
            await _popups.ShowAlert("חסר פרט", $"צריך לבחור {missing}.", "הבנתי");
        }
    }

    private static View Spaced(View v) { v.Margin = new Thickness(0, 0, 6, 6); return v; }
}

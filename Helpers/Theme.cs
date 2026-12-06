using Microsoft.Maui.Controls.Shapes;

namespace OfekTutor;

/// <summary>
/// העיצוב של ScheduleMe במקום אחד: צבעים, אייקונים ורכיבים שחוזרים בכל המסכים.
/// נקי ומודרני, כחול כצבע ראשי, מצב בהיר בלבד, גודל "נוח" (טקסט ומרווחים קצת גדולים).
/// שינוי צבע כאן משנה אותו בכל האפליקציה.
/// </summary>
public static class Theme
{
    // ---------------- צבעים ----------------
    // הפלטה: כחול נקי (כמו המוקאפ הראשון), משטחים בצבע אוף-וויט במקום לבן, אדום רק לביטול / מחיקה.
    public static readonly Color Primary = Color.FromArgb("#2563EB");      // כחול: נבחר / לחוץ, כפתור ראשי, טאב פעיל
    public static readonly Color PrimaryDark = Color.FromArgb("#1D4ED8");
    public static readonly Color OnPrimary = Color.FromArgb("#FBFAF7");    // טקסט על Primary (אוף-וויט)

    public static readonly Color ButtonBg = Color.FromArgb("#EFF6FF");     // כחול בהיר מאוד: כפתורים לא לחוצים
    public static readonly Color ButtonText = Color.FromArgb("#1D4ED8");   // טקסט על כפתורים ושעות פנויות
    public static readonly Color ChipBorder = Color.FromArgb("#BFDBFE");   // מסגרת של שעה פנויה

    public static readonly Color Slate = Color.FromArgb("#6B7280");        // אייקונים וכותרות קטנות
    public static readonly Color PrimaryText = Color.FromArgb("#1E3A8A");  // טקסט בכרטיס שיעור
    public static readonly Color PrimarySoft = Color.FromArgb("#EFF6FF");  // רקע כרטיס שיעור
    public static readonly Color CardMeta = Color.FromArgb("#3B82F6");     // שורת הפרטים בכרטיס שיעור

    public static readonly Color Page = Color.FromArgb("#F3F4F1");         // רקע המסכים (אפרפר-חמים)
    public static readonly Color Surface = Color.FromArgb("#FBFAF7");      // כרטיסים, סרגלים (אוף-וויט במקום לבן)
    public static readonly Color Text = Color.FromArgb("#111827");
    public static readonly Color TextMuted = Color.FromArgb("#6B7280");
    public static readonly Color TextFaint = Color.FromArgb("#9CA3AF");
    public static readonly Color Line = Color.FromArgb("#E5E7EB");      // מסגרות וקווים מפרידים

    public static readonly Color TakenBg = Color.FromArgb("#EDEEEA");      // שעה תפוסה
    public static readonly Color TakenText = Color.FromArgb("#9CA3AF");

    public static readonly Color Danger = Color.FromArgb("#DC2626");       // רק לביטול / מחיקה
    public static readonly Color DangerSoft = Color.FromArgb("#FEE2E2");
    public static readonly Color Success = Color.FromArgb("#047857");
    public static readonly Color SuccessSoft = Color.FromArgb("#ECFDF5");
    public static readonly Color Warning = Color.FromArgb("#92400E");
    public static readonly Color WarningSoft = Color.FromArgb("#FEF3C7");
    public static readonly Color Block = Color.FromArgb("#991B1B");         // חסימה ביומן המורה
    public static readonly Color BlockSoft = Color.FromArgb("#FEF2F2");

    // ---------------- גדלים ----------------
    public const double FontBody = 16;
    public const double FontSmall = 14;
    public const double FontCaption = 13;
    public const double FontTitle = 20;
    public const double Radius = 12;

    // ---------------- אייקונים ----------------
    public const string IconFont = "MaterialIcons";

    /// <summary>אייקון (שם מ-Material Icons, למשל "calendar_today").</summary>
    public static Label Icon(string name, Color? color = null, double size = 20) => new()
    {
        Text = name,
        FontFamily = IconFont,
        FontSize = size,
        TextColor = color ?? TextMuted,
        VerticalOptions = LayoutOptions.Center,
        HorizontalOptions = LayoutOptions.Center
    };

    /// <summary>אייקון לכפתורי סרגל (ToolbarItem / Tab).</summary>
    public static FontImageSource IconSource(string name, Color? color = null, double size = 24) => new()
    {
        Glyph = name,
        FontFamily = IconFont,
        Size = size,
        Color = color ?? TextMuted
    };

    // ---------------- רכיבים ----------------

    /// <summary>כרטיס לבן עם פינות מעוגלות ומסגרת עדינה.</summary>
    public static Border Card(View content, Thickness? padding = null) => new()
    {
        BackgroundColor = Surface,
        Stroke = Line,
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = Radius },
        Padding = padding ?? new Thickness(16),
        Content = content
    };

    /// <summary>כותרת קטנה מעל קבוצה ("השיעורים שלי", "בוקר").</summary>
    public static Label SectionLabel(string text) => new()
    {
        Text = text,
        FontSize = FontCaption,
        TextColor = TextMuted,
        Margin = new Thickness(2, 10, 2, 4)
    };

    /// <summary>שורה של אייקון קטן + טקסט ("60 דקות", "אונליין").</summary>
    public static View Meta(string icon, string text, Color? color = null)
    {
        var c = color ?? TextMuted;
        return new HorizontalStackLayout
        {
            Spacing = 3,
            Children = { Icon(icon, c, 15), new Label { Text = text, FontSize = FontCaption, TextColor = c, VerticalOptions = LayoutOptions.Center } }
        };
    }

    /// <summary>
    /// כרטיס שיעור: רקע כחול בהיר עם פס כחול בצד (בצד ההתחלה - ימין בעברית).
    /// accent / soft מאפשרים צבע אחר (למשל חסימה באדום).
    /// </summary>
    public static Border LessonCard(string title, string time, IEnumerable<View> meta, Color? accent = null, Color? soft = null, Color? textColor = null)
    {
        var a = accent ?? Primary;
        var t = textColor ?? PrimaryText;
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        header.Add(new Label { Text = title, FontSize = FontBody, FontAttributes = FontAttributes.None, TextColor = t, LineBreakMode = LineBreakMode.TailTruncation }, 0, 0);
        header.Add(new Label { Text = time, FontSize = FontBody, TextColor = t }, 1, 0);

        var metaRow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, Margin = new Thickness(0, 4, 0, 0) };
        foreach (var m in meta)
        {
            m.Margin = new Thickness(0, 0, 10, 2);
            metaRow.Children.Add(m);
        }

        var body = new VerticalStackLayout { Spacing = 0, Padding = new Thickness(12, 10), Children = { header, metaRow } };
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(4)), new ColumnDefinition(GridLength.Star) } };
        grid.Add(new BoxView { Color = a }, 0, 0);
        grid.Add(body, 1, 0);

        return new Border
        {
            BackgroundColor = soft ?? PrimarySoft,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = grid
        };
    }

    /// <summary>"צ'יפ" של שעה: פנוי (Tan), תפוס (אפור), או נבחר (כחול כהה).</summary>
    public static Border TimeChip(string text, bool free, bool selected = false)
    {
        return new Border
        {
            BackgroundColor = selected ? Primary : free ? Surface : TakenBg,
            Stroke = selected ? Primary : free ? ChipBorder : TakenBg,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(11, 7),
            Margin = new Thickness(0, 0, 6, 6),
            Content = new Label
            {
                Text = text,
                FontSize = 15,
                TextColor = selected ? OnPrimary : free ? ButtonText : TakenText,
                HorizontalTextAlignment = TextAlignment.Center
            }
        };
    }

    /// <summary>כפתור ראשי (כחול מלא) - אחד בכל מסך.</summary>
    public static Button PrimaryButton(string text) => new()
    {
        Text = text,
        BackgroundColor = Primary,
        TextColor = Colors.White,
        CornerRadius = 12,
        FontSize = FontBody,
        FontAttributes = FontAttributes.None,
        HeightRequest = 50
    };

    /// <summary>כפתור משני / לא לחוץ (Tan, טקסט Coffee).</summary>
    public static Button SecondaryButton(string text) => new()
    {
        Text = text,
        BackgroundColor = Colors.Transparent,
        TextColor = ButtonText,
        BorderColor = Color.FromArgb("#93C5FD"),   // מסגרת (כמו "ביטול" / "סגור" בחלונות)
        BorderWidth = 1.5,
        CornerRadius = 12,
        FontSize = FontBody,
        HeightRequest = 50
    };

    /// <summary>הודעה צבעונית בראש מסך (רשימת המתנה, העברת שיעור וכו').</summary>
    public static Border Banner(string icon, string text, Color soft, Color fg, Action? onTap = null)
    {
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8 };
        row.Add(Icon(icon, fg, 20), 0, 0);
        row.Add(new Label { Text = text, FontSize = FontSmall, TextColor = fg, VerticalOptions = LayoutOptions.Center }, 1, 0);
        var border = new Border
        {
            BackgroundColor = soft,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(12, 10),
            Margin = new Thickness(0, 0, 0, 10),
            Content = row
        };
        if (onTap != null)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += (s, e) => onTap();
            border.GestureRecognizers.Add(tap);
        }
        return border;
    }

    /// <summary>אייקון לפי סוג הקובץ (PDF / תמונה / אחר).</summary>
    public static string FileIcon(LessonFile file)
    {
        string type = file.ContentType ?? "";
        string name = file.Name.ToLowerInvariant();
        if (type.Contains("pdf") || name.EndsWith(".pdf")) return "picture_as_pdf";
        if (type.StartsWith("image") || name.EndsWith(".jpg") || name.EndsWith(".jpeg") || name.EndsWith(".png") || name.EndsWith(".heic")) return "image";
        return "description";
    }

    /// <summary>שורת קובץ: אייקון לפי סוג, שם וגודל. לחיצה פותחת; onRemove (אם יש) מוסיף כפתור הסרה.</summary>
    public static View FileRow(LessonFile file, Action? onOpen, Action? onRemove = null)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10
        };
        grid.Add(new Border
        {
            WidthRequest = 38, HeightRequest = 38, StrokeThickness = 0,
            BackgroundColor = PrimarySoft,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = Icon(FileIcon(file), Primary, 20)
        }, 0, 0);
        grid.Add(new VerticalStackLayout
        {
            Spacing = 0,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = file.Name, FontSize = FontSmall, TextColor = Text, LineBreakMode = LineBreakMode.MiddleTruncation },
                new Label { Text = file.SizeText, FontSize = 12, TextColor = TextFaint }
            }
        }, 1, 0);
        if (onRemove != null)
        {
            var remove = new Border
            {
                WidthRequest = 34, HeightRequest = 34, StrokeThickness = 0,
                BackgroundColor = DangerSoft,
                StrokeShape = new RoundRectangle { CornerRadius = 10 },
                Content = Icon("close", Danger, 18)
            };
            remove.OnTap(onRemove);
            grid.Add(remove, 2, 0);
        }
        else if (onOpen != null)
        {
            grid.Add(Icon("open_in_new", TextFaint, 18), 2, 0);
        }

        var row = new Border
        {
            BackgroundColor = Colors.White,
            Stroke = Line,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(10, 8),
            Content = grid
        };
        if (onOpen != null) row.OnTap(onOpen);
        return row;
    }

    /// <summary>מוסיף לחיצה לכל View.</summary>
    public static T OnTap<T>(this T view, Action action) where T : View
    {
        var tap = new TapGestureRecognizer();
        tap.Tapped += (s, e) => action();
        view.GestureRecognizers.Add(tap);
        return view;
    }

    /// <summary>עין ליד שדה סיסמה: לחיצה מציגה / מסתירה את מה שהוקלד.</summary>
    public static void PasswordEye(Label eye, Entry entry)
    {
        void Sync() => eye.Text = entry.IsPassword ? "visibility" : "visibility_off";
        Sync();
        eye.OnTap(() => { entry.IsPassword = !entry.IsPassword; Sync(); });
    }
}
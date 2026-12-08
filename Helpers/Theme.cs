using Microsoft.Maui.Controls.Shapes;

namespace OfekTutor;

/// <summary>
/// העיצוב של ScheduleMe במקום אחד: צבעים, אייקונים ורכיבים שחוזרים בכל המסכים.
/// מצב בהיר - אינדיגו-סגול: רקע לבנדר בהדרגה, כרטיסי "זכוכית" לבנים, כרטיס השיעור הבא בהדרגה.
/// מצב כהה - כחול לילה: רקע כחול כהה עם הילות כחולה וסגולה, כרטיסי זכוכית כהים, כפתורים בהדרגה כחול-סגול.
/// המצב לפי הגדרת הטלפון (App מבנה את המסכים מחדש כשההגדרה משתנה). פונט Rubik, בלי מודגש.
/// כל צבע הוא זוג (בהיר, כהה); שינוי כאן משנה אותו בכל האפליקציה.
/// </summary>
public static class Theme
{
    /// <summary>האם האפליקציה בכהה: נבחר "כהה", או "אוטומטי" כשהטלפון כהה (Appearance).</summary>
    public static bool Dark => Appearance.IsDark;

    /// <summary>ערכת צבעים בהירה נוספת: 0 = בהיר רגיל (או כהה), 1 = כחול 1 (תכלת וכחול לילה), 2 = כחול 2 (אוף וייט וכחול לילה).</summary>
    public static int Blue => Dark ? 0 : 2;
    /// <summary>כחול 2 כהה ("גרפיט"): הגרסה הכהה של כחול 2 - רקע אפור קר, כרטיס בולט בכחול לילה, הדגשות בתכלת.</summary>
    public static bool Graphite => Dark;
    /// <summary>
    /// "test": בהיר (כחול 2) בלי עיצוב שאין לו תפקיד - בלי צללים, בלי הדרגות, בלי זכוכית שקופה ובלי טבעות זוהר.
    /// כרטיסים לבנים אטומים עם מסגרת דקה, פינות 12, צבע הדגשה אחד (כחול לילה). כל הצבעים של בהיר נשארים.
    /// </summary>
    public static bool Test => !Dark && Appearance.Current == Appearance.Test;
    /// <summary>מפתח הערכה הנוכחית - App בונה את המסכים מחדש כשהוא משתנה.</summary>
    public static string Key => Graphite ? "graphite" : Dark ? "dark" : Test ? "test" : "light" + Blue;
    /// <summary>בכחול 2 ובכחול 2 כהה הכרטיס הבולט כחול לילה עם טקסט לבן (בכחול 1 הוא לבן).</summary>
    public static bool HeroOnNavy => Blue >= 2 || Graphite;

    private static Color C(string hex) => Color.FromArgb(hex);
    // צבע 0-255 עם שקיפות 0-1. (Color.FromRgba עם מספרים שלמים ושקיפות עשרונית מפרש את הצבע כ-0-1, כלומר לבן)
    private static Color A(int r, int g, int b, float a) => new(r / 255f, g / 255f, b / 255f, a);

    /// <summary>צבע לכל ערכה (בהיר, כהה, כחול 1, כחול 2, כחול 2 כהה - בלי ערך משלו כמו כהה): אותו אובייקט בכל קריאה.</summary>
    private sealed class Pair(Color light, Color dark, Color? blue1 = null, Color? blue2 = null, Color? graphite = null)
    {
        public Color Value => Dark ? (Graphite ? graphite ?? dark : dark) : Blue switch { 1 => blue1 ?? light, 2 => blue2 ?? light, _ => light };
    }

    // ---------------- צבעים ----------------
    private static readonly Pair _primary = new(C("#2563EB"), C("#6366F1"), null, C("#1F2D5C"), C("#3D5291"));      // נבחר / לחוץ, כפתור ראשי, טאב פעיל
    private static readonly Pair _primaryDark = new(C("#1D4ED8"), C("#A5B4FC"), null, C("#1F2D5C"), C("#C3D0F2"));
    private static readonly Pair _violet = new(C("#8B5CF6"), C("#8B5CF6"));       // סוף ההדרגה, שיעורי אונליין
    private static readonly Pair _heroStart = new(C("#3B82F6"), C("#3B82F6"), C("#2563EB"), C("#1F2D5C"), C("#4A5FA0"));    // ההדרגה של הכפתורים והכרטיס הבולט
    private static readonly Pair _heroEnd = new(C("#8B5CF6"), C("#8B5CF6"), C("#60A5FA"), C("#3B4F8C"), C("#2C3C70"));
    private static readonly Pair _buttonBg = new(C("#EEF4FF"), A(99, 102, 241, 0.16f), null, C("#EDEDE9"), A(159, 178, 230, 0.12f));
    private static readonly Pair _buttonText = new(C("#1D4ED8"), C("#A5B4FC"), null, C("#1F2D5C"), C("#9FB2E6"));
    private static readonly Pair _chipBorder = new(C("#BFD3FE"), A(147, 197, 253, 0.28f), null, C("#DDDBD5"), C("#30343C"));
    private static readonly Pair _tabSelected = new(C("#E0EAFF"), A(96, 165, 250, 0.18f), C("#DCE7FF"), C("#EDEDE9"), C("#22252B"));
    private static readonly Pair _slate = new(C("#64748B"), C("#94A3B8"), null, C("#7C7365"), C("#969AA3"));
    private static readonly Pair _primaryText = new(C("#1E3A8A"), C("#C7D2FE"), C("#1E2A5A"), C("#1F2D5C"), C("#DCE3F7"));
    private static readonly Pair _primarySoft = new(C("#EEF4FF"), A(99, 102, 241, 0.14f), null, C("#F1F1ED"), C("#1D2025"));
    private static readonly Pair _cardMeta = new(C("#2563EB"), C("#7DD3FC"), null, C("#1F2D5C"), C("#9FB2E6"));
    private static readonly Pair _page = new(C("#F6F8FC"), C("#0B1222"), C("#EEF3FB"), C("#F6F6F3"), C("#131417"));
    private static readonly Pair _surface = new(C("#FFFFFF"), C("#151D33"), null, C("#FFFFFF"), C("#1D2025"));
    private static readonly Pair _glass = new(A(255, 255, 255, 0.75f), A(255, 255, 255, 0.07f), A(255, 255, 255, 0.88f), A(255, 255, 255, 0.9f), C("#1D2025"));
    private static readonly Pair _glassBar = new(A(255, 255, 255, 0.8f), A(15, 23, 42, 0.75f), A(255, 255, 255, 0.92f), A(255, 255, 255, 0.94f), A(26, 28, 32, 0.94f));
    private static readonly Pair _glassStroke = new(A(255, 255, 255, 0.9f), A(255, 255, 255, 0.14f), null, C("#E7E5E0"), C("#2A2E35"));
    private static readonly Pair _text = new(C("#0F172A"), C("#F1F5F9"), C("#0F1A3A"), C("#1C2541"), C("#ECEDEF"));
    private static readonly Pair _textBody = new(C("#475569"), C("#CBD5E1"), null, null, C("#C9CCD2"));
    private static readonly Pair _textMuted = new(C("#64748B"), C("#94A3B8"), null, C("#6B6A66"), C("#969AA3"));
    private static readonly Pair _textFaint = new(C("#94A3B8"), C("#64748B"), null, C("#A3A29D"), C("#62666F"));
    private static readonly Pair _disabled = new(C("#CBD5E1"), C("#334155"), null, C("#D6CCBA"), C("#3A3E46"));
    private static readonly Pair _line = new(C("#E2E8F0"), A(255, 255, 255, 0.1f), null, C("#E7E5E0"), A(255, 255, 255, 0.08f));
    private static readonly Pair _takenBg = new(C("#EEF1F6"), A(255, 255, 255, 0.05f), null, C("#EEEEEA"), C("#191B1F"));
    private static readonly Pair _takenText = new(C("#94A3B8"), C("#475569"), null, null, C("#555A63"));
    private static readonly Pair _dim = new(C("#1E293B"), C("#000000"));
    private static readonly Pair _danger = new(C("#DC2626"), C("#F87171"));
    private static readonly Pair _dangerText = new(C("#B91C1C"), C("#FCA5A5"));
    private static readonly Pair _dangerSoft = new(C("#FEE2E2"), A(248, 113, 113, 0.15f));
    private static readonly Pair _success = new(C("#047857"), C("#34D399"));
    private static readonly Pair _successSoft = new(C("#ECFDF5"), A(52, 211, 153, 0.14f));
    private static readonly Pair _warning = new(C("#92400E"), C("#FBBF24"));
    private static readonly Pair _warningSoft = new(C("#FEF3C7"), A(251, 191, 36, 0.14f));
    private static readonly Pair _block = new(C("#991B1B"), C("#FCA5A5"));
    private static readonly Pair _blockSoft = new(C("#FEF2F2"), A(248, 113, 113, 0.12f));
    private static readonly Pair _vacationBg = new(C("#F1F5F9"), A(255, 255, 255, 0.05f), null, null, A(255, 255, 255, 0.04f));

    public static Color Primary => _primary.Value;
    public static Color PrimaryDark => _primaryDark.Value;
    public static Color Violet => _violet.Value;
    public static Color HeroStart => _heroStart.Value;
    public static Color HeroEnd => _heroEnd.Value;
    public static readonly Color OnPrimary = Colors.White;   // טקסט על Primary
    public static Color ButtonBg => _buttonBg.Value;          // כפתורים לא לחוצים
    public static Color ButtonText => _buttonText.Value;      // טקסט על כפתורים ושעות פנויות
    public static Color ChipBorder => _chipBorder.Value;      // מסגרת של שעה פנויה
    public static Color TabSelected => _tabSelected.Value;    // רקע הטאב הנבחר / אריחים בסרגל העליון
    public static Color Slate => _slate.Value;                // אייקונים וכותרות קטנות
    public static Color PrimaryText => _primaryText.Value;    // טקסט בכרטיס שיעור
    public static Color PrimarySoft => _primarySoft.Value;    // רקע כרטיס שיעור
    public static Color CardMeta => _cardMeta.Value;          // שורת הפרטים בכרטיס שיעור
    public static Color Page => _page.Value;                  // רקע המסכים (ההדרגה עצמה ב-PageBrush)
    public static Color Surface => _surface.Value;            // חלונות קופצים, שדות קלט (אטום)
    public static Color Glass => _glass.Value;                // כרטיסים על הרקע ("זכוכית")
    public static Color GlassBar => _glassBar.Value;          // סרגלים
    public static Color GlassStroke => _glassStroke.Value;
    public static Color Text => _text.Value;
    public static Color TextBody => _textBody.Value;          // טקסט רגיל בחלונות (הודעות, מדיניות)
    public static Color TextMuted => _textMuted.Value;
    public static Color TextFaint => _textFaint.Value;
    public static Color Disabled => _disabled.Value;          // ימים שאי אפשר לבחור, מסגרת שדה
    public static Color Line => _line.Value;                  // מסגרות וקווים מפרידים
    public static Color TakenBg => _takenBg.Value;            // שעה תפוסה
    public static Color TakenText => _takenText.Value;
    public static Color Dim => _dim.Value;                    // הרקע המוחשך מאחורי חלון / תפריט
    public static Color Danger => _danger.Value;              // רק לביטול / מחיקה
    public static Color DangerText => _dangerText.Value;
    public static Color DangerSoft => _dangerSoft.Value;
    public static Color Success => _success.Value;
    public static Color SuccessSoft => _successSoft.Value;
    public static Color Warning => _warning.Value;
    public static Color WarningSoft => _warningSoft.Value;
    public static Color Block => _block.Value;                // חסימה ביומן המורה
    public static Color BlockSoft => _blockSoft.Value;
    public static Color VacationBg => _vacationBg.Value;
    /// <summary>טקסט משני בכרטיס הבולט (בהיר: לבן שקוף על ההדרגה; כהה: אפור-כחול על הזכוכית).</summary>
    public static Color HeroFaded => HeroOnNavy ? A(255, 255, 255, 0.75f) : Dark ? C("#94A3B8") : C("#64748B");
    /// <summary>שעת השיעור בכרטיס הבולט (כהה: תכלת, כמו במוקאפ).</summary>
    public static Color HeroTime => HeroOnNavy ? A(255, 255, 255, 0.92f) : Dark ? C("#38BDF8") : Blue == 1 ? C("#2563EB") : C("#0284C7");
    /// <summary>הכותרת בכרטיס הבולט.</summary>
    public static Color HeroText => HeroOnNavy ? Colors.White : Text;
    /// <summary>הטאב הנבחר בסרגל התחתון: הרקע והאייקון (בכחול 2 - כחול לילה מלא עם אייקון לבן).</summary>
    public static Color TabIndicator => Graphite ? C("#9FB2E6") : HeroOnNavy ? C("#1F2D5C") : TabSelected;
    public static Color TabIconSelected => Graphite ? C("#101114") : HeroOnNavy ? Colors.White : Primary;
    /// <summary>מסגרת של כפתור משני / שדה בפוקוס.</summary>
    public static Color SoftBorder => Graphite ? C("#4A5263") : Dark ? C("#475BB5") : C("#93B4FD");

    // ---------------- הדרגות וצללים ----------------
    /// <summary>
    /// רקע כל המסכים. בהיר: לבנדר-אינדיגו למעלה, ורוד-סגול עדין למטה.
    /// כהה: כחול עמוק למעלה (ההילה הכחולה), כחול לילה באמצע, סגול כהה למטה (ההילה הסגולה).
    /// </summary>
    public static LinearGradientBrush PageBrush => Test ? Flat(C("#F6F6F3")) : Graphite
        // כחול 2 כהה: גרפיט אחיד, קצת בהיר יותר למעלה
        ? new(new GradientStopCollection { new GradientStop(C("#17191D"), 0f), new GradientStop(C("#101114"), 1f) }, new Point(0, 0), new Point(0, 1))
        : Dark
        ? new(new GradientStopCollection
            {
                new GradientStop(C("#1B2C5E"), 0f),
                new GradientStop(C("#0B1222"), 0.5f),
                new GradientStop(C("#2A1650"), 1f)
            }, new Point(0, 0), new Point(1, 1))
        : Blue switch
        {
            // כחול 1: תכלת למעלה, לבן למטה
            1 => new(new GradientStopCollection
            {
                new GradientStop(C("#DCE7FB"), 0f),
                new GradientStop(C("#EEF3FB"), 0.5f),
                new GradientStop(C("#FFFFFF"), 1f)
            }, new Point(0, 0), new Point(0, 1)),
            // כחול 2: אוף וייט
            2 => new(new GradientStopCollection
            {
                new GradientStop(C("#FAFAF8"), 0f),
                new GradientStop(C("#F5F5F2"), 0.5f),
                new GradientStop(C("#F1F1EE"), 1f)
            }, new Point(0, 0), new Point(0, 1)),
            _ => new(new GradientStopCollection
            {
                new GradientStop(C("#DBEAFE"), 0f),
                new GradientStop(C("#F6F8FC"), 0.45f),
                new GradientStop(C("#EDE9FE"), 1f)
            }, new Point(1, 0), new Point(0, 1))
        };

    /// <summary>הרקע של הכרטיס הבולט: זכוכית (בהיר / כהה / כחול 1 - לבן) או כחול לילה (כחול 2).</summary>
    public static Brush HeroCardBrush => Test ? new SolidColorBrush(Navy) : Graphite
        ?new LinearGradientBrush(new GradientStopCollection { new GradientStop(C("#2C3C70"), 0f), new GradientStop(C("#1F2D5C"), 1f) }, new Point(1, 0), new Point(0, 1))
        : Blue switch
    {
        // כחול 2: הפינה העליונה בהירה יותר (הילה), כדי שהכרטיס ייראה מורם ("זכוכית")
        2 => new LinearGradientBrush(new GradientStopCollection { new GradientStop(C("#3A4E8A"), 0f), new GradientStop(C("#25366C"), 0.45f), new GradientStop(C("#1F2D5C"), 1f) }, new Point(1, 0), new Point(0, 1)),
        _ => new SolidColorBrush(Glass)
    };

    /// <summary>הדרגת הכפתורים והכרטיס הבולט: אינדיגו -> סגול (בכהה: כחול -> סגול).</summary>
    public static LinearGradientBrush HeroBrush => Test ? Flat(Navy) : new(new GradientStopCollection
    {
        new GradientStop(HeroStart, 0f),
        new GradientStop(HeroEnd, 1f)
    }, new Point(1, 0), new Point(0, 1));

    /// <summary>כחול הלילה של בהיר - צבע ההדגשה היחיד ב-test.</summary>
    public static readonly Color Navy = Color.FromArgb("#1F2D5C");
    /// <summary>"הדרגה" בצבע אחד (ל-test, במקומות שמצפים ל-LinearGradientBrush).</summary>
    private static LinearGradientBrush Flat(Color c) => new(new GradientStopCollection { new GradientStop(c, 0f), new GradientStop(c, 1f) }, new Point(0, 0), new Point(0, 1));

    // ב-test אין צללים: מסגרת דקה מפרידה בין כרטיס לרקע
    public static Shadow? CardShadow => Test ? null : Dark
        ? new() { Brush = new SolidColorBrush(Colors.Black), Opacity = 0.35f, Radius = 20, Offset = new Point(0, 8) }
        : new() { Brush = new SolidColorBrush(C("#0F172A")), Opacity = 0.07f, Radius = 16, Offset = new Point(0, 6) };
    public static Shadow? HeroShadow => Test ? null : Dark
        ? new() { Brush = new SolidColorBrush(Colors.Black), Opacity = 0.45f, Radius = 24, Offset = new Point(0, 10) }
        : HeroOnNavy
            ? new() { Brush = new SolidColorBrush(C("#1E2A5A")), Opacity = 0.25f, Radius = 20, Offset = new Point(0, 8) }
            : new() { Brush = new SolidColorBrush(C("#0F172A")), Opacity = 0.08f, Radius = 18, Offset = new Point(0, 6) };
    public static Shadow? ButtonShadow => Test ? null : new() { Brush = new SolidColorBrush(C(Dark ? "#6366F1" : "#3B82F6")), Opacity = Dark ? 0.4f : 0.3f, Radius = 14, Offset = new Point(0, 6) };
    /// <summary>פינות: ב-test גודל אחד (12) לכרטיסים, לכרטיס הבולט ולכפתורים.</summary>
    private static double CardRadius => Test ? 12 : Radius;
    // ---------------- גדלים ----------------
    public const double FontBody = 16;
    public const double FontSmall = 14;
    public const double FontCaption = 13;
    public const double FontTitle = 20;
    public const double Radius = 16;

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

    /// <summary>כרטיס "זכוכית": לבן שקוף למחצה, מסגרת לבנה דקה, פינות מעוגלות וצל רך.</summary>
    public static Border Card(View content, Thickness? padding = null) => new()
    {
        BackgroundColor = Test ? Surface : Glass,
        Stroke = GlassStroke,
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = CardRadius },
        Shadow = CardShadow,
        Padding = padding ?? new Thickness(16),
        Content = content
    };

    /// <summary>כרטיס בולט (השיעור הבא): הדרגה אינדיגו-סגול, טקסט לבן, צל סגול.</summary>
    public static Border HeroCard(View content, Thickness? padding = null) => new()
    {
        // זכוכית (לבנה בבהיר, כהה בכהה) עם מסגרת דקה; ההדרגה כחול-סגול בכפתור הראשי
        Background = HeroCardBrush,
        // כחול 2 כהה: מסגרת תכלת דקה, כדי שהכחול יבלוט על הגרפיט
        Stroke = Graphite ? A(159, 178, 230, 0.25f) : HeroOnNavy ? Colors.Transparent : GlassStroke,
        StrokeThickness = HeroOnNavy && !Graphite ? 0 : 1,
        StrokeShape = new RoundRectangle { CornerRadius = Test ? 12 : 18 },
        Shadow = HeroShadow,
        Padding = padding ?? new Thickness(18, 16),
        Content = content
    };

    /// <summary>כפתור קטן בכרטיס הבולט: לבן מלא (ראשי) או לבן שקוף עם מסגרת לבנה.</summary>
    public static Border HeroButton(string text, string icon, bool primary, Action onTap)
    {
        // ראשי: הדרגה כחול-סגול (בהיר / כהה), כחול מלא (כחול 1), אוף וייט (כחול 2). משני: אפור בהיר / זכוכית / מסגרת לבנה על הכחול
        bool outline = !primary && (Dark || HeroOnNavy);
        Color fg = primary ? (HeroOnNavy ? C("#1F2D5C") : Colors.White) : (Dark || HeroOnNavy) ? Colors.White : C("#334155");
        var b = new Border
        {
            Background = primary
                ? Blue switch { 1 => new SolidColorBrush(C("#2F6BFF")), 2 => new SolidColorBrush(C("#F8F8F6")), _ => HeroBrush }
                : new SolidColorBrush(Dark ? Color.FromRgba(255, 255, 255, 0.08) : HeroOnNavy ? Colors.Transparent : C("#F1F5F9")),
            Stroke = outline ? Color.FromRgba(255, 255, 255, Dark ? 0.16 : 0.35) : Colors.Transparent,
            StrokeThickness = outline ? 1 : 0,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(8, 9),
            Content = new HorizontalStackLayout
            {
                Spacing = 5, HorizontalOptions = LayoutOptions.Center,
                Children = { Icon(icon, fg, 17), new Label { Text = text, FontSize = FontSmall, TextColor = fg, VerticalOptions = LayoutOptions.Center } }
            }
        };
        if (Graphite && primary)
        {
            // כחול 2 כהה: ראשי בתכלת מלא עם טקסט כהה
            b.Background = new SolidColorBrush(C("#9FB2E6"));
            if (b.Content is HorizontalStackLayout row)
                foreach (var child in row.Children)
                {
                    if (child is Label l) l.TextColor = C("#101114");
                    else if (child is Image img) img.Source = IconSource(icon, C("#101114"));
                }
        }
        else if (Test)
        {
            // test: ראשי אוף וייט מלא בלי טבעת וצל; משני רק מסגרת לבנה דקה, בלי רקע שקוף
            b.StrokeShape = new RoundRectangle { CornerRadius = 8 };
            b.Background = new SolidColorBrush(primary ? C("#F8F8F6") : Colors.Transparent);
            b.Stroke = primary ? Colors.Transparent : A(255, 255, 255, 0.35f);
            b.StrokeThickness = primary ? 0 : 1;
        }
        else if (HeroOnNavy)
        {
            // כחול 2 - "זכוכית": ראשי לבן כמעט אטום עם טבעת לבנה עדינה וצל; משני לבן שקוף עם מסגרת
            if (primary)
            {
                b.Background = new SolidColorBrush(A(255, 255, 255, 0.9f));
                b.Stroke = A(255, 255, 255, 0.18f);
                b.StrokeThickness = 3;
                b.Shadow = new Shadow { Brush = new SolidColorBrush(Colors.Black), Opacity = 0.25f, Radius = 14, Offset = new Point(0, 6) };
            }
            else
            {
                b.Background = new SolidColorBrush(A(255, 255, 255, 0.12f));
                b.Stroke = A(255, 255, 255, 0.25f);
            }
        }
        return b.OnTap(onTap);
    }

    /// <summary>
    /// הסרגל העליון: ברוחב מלא, צמוד למעלה, בהדרגה רכה שמתחילה בצבע של שורת המצב (MainActivity) וקו דק מתחת.
    /// start / end - אריחים קטנים (☰, אייקון הפרופיל).
    /// </summary>
    public static Border FloatingBar(View? start, string title, View? end)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(44)), new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(44)) },
            HeightRequest = 40, Margin = new Thickness(12, 6, 12, 8)
        };
        if (start != null) grid.Add(start, 0, 0);
        grid.Add(new Label { Text = title, FontSize = 17, TextColor = PrimaryText, HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center }, 1, 0);
        if (end != null) grid.Add(end, 2, 0);
        return new Border
        {
            Background = BarBrush,
            StrokeThickness = 0,
            Padding = 0,
            Content = new VerticalStackLayout { Spacing = 0, Children = { grid, new BoxView { HeightRequest = 1, Color = BarLine } } }
        };
    }

    private static (string Top, string Bottom, string Line) BarColors => Graphite ? ("#17191D", "#16181B", "#26292F") : Dark ? ("#16234A", "#121C3B", "#26335A") : Blue switch
    {
        1 => ("#DCE7FB", "#E8EFFB", "#CCDAF3"),
        2 => ("#FAFAF8", "#F6F6F3", "#E7E5E0"),
        _ => ("#E3EDFF", "#EEF3FF", "#D3E0FA")
    };
    /// <summary>רקע הסרגל העליון (גם ביומן): מצבע שורת המצב לגוון קצת בהיר יותר.</summary>
    public static LinearGradientBrush BarBrush => Test ? Flat(C("#FAFAF8")) : new(new GradientStopCollection { new GradientStop(C(BarColors.Top), 0f), new GradientStop(C(BarColors.Bottom), 1f) }, new Point(0, 0), new Point(0, 1));
    /// <summary>הקו הדק מתחת לסרגל העליון.</summary>
    public static Color BarLine => C(BarColors.Line);

    /// <summary>אריח 36x36 בסרגל העליון: אייקון אינדיגו על רקע אינדיגו בהיר.</summary>
    public static Border BarTile(string icon) => new()
    {
        WidthRequest = 36, HeightRequest = 36,
        BackgroundColor = Test ? Colors.Transparent : TabSelected, StrokeThickness = 0,
        StrokeShape = new RoundRectangle { CornerRadius = 11 },
        HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center,
        Content = Icon(icon, Graphite ? C("#9FB2E6") : Dark ? C("#93C5FD") : Primary, 22)
    };

    /// <summary>אייקון פרופיל (אדם) בעיגול, בצד שמאל של הסרגל העליון.</summary>
    public static Border Avatar() => new()
    {
        WidthRequest = 36, HeightRequest = 36,
        BackgroundColor = Test ? Colors.Transparent : TabSelected, StrokeThickness = 0,
        StrokeShape = new Ellipse(),
        HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Center,
        Content = Icon("person", Graphite ? C("#9FB2E6") : Dark ? C("#93C5FD") : Primary, 22)
    };

    /// <summary>תגית קטנה על הכרטיס הבולט ("בעוד יומיים").</summary>
    public static Border HeroTag(string text) => new()
    {
        BackgroundColor = HeroOnNavy ? A(255, 255, 255, 0.16f) : Dark ? A(56, 189, 248, 0.16f) : Blue == 1 ? C("#DCE7FF") : C("#E0F2FE"),
        StrokeThickness = 0,
        StrokeShape = new RoundRectangle { CornerRadius = 10 },
        Padding = new Thickness(9, 3),
        HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center,
        Content = new Label { Text = text, FontSize = FontCaption, TextColor = HeroOnNavy ? C("#F8F8F6") : Dark ? C("#7DD3FC") : Blue == 1 ? C("#1E2A5A") : C("#0284C7") }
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
        BorderColor = Dark ? C("#475BB5") : C("#A5B4FC"),   // מסגרת (כמו "ביטול" / "סגור" בחלונות)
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
            BackgroundColor = Surface,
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
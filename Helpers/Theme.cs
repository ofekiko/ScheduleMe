using Microsoft.Maui.Controls.Shapes;

namespace OfekTutor;

/// <summary>
/// העיצוב של ScheduleMe במקום אחד: צבעים, אייקונים ורכיבים שחוזרים בכל המסכים.
/// שטוח בשני המצבים: בלי צללים, בלי הדרגות, בלי זכוכית שקופה ובלי טבעות זוהר.
/// כרטיסים אטומים עם מסגרת דקה, פינות 12 לכרטיסים ו-8 לכפתורים, צבע הדגשה אחד לכל מצב.
/// בהיר - אוף וייט וכחול לילה (#1F2D5C). כהה (גרפיט) - אפור קר, כרטיס בולט בכחול לילה, הדגשות בתכלת (#9FB2E6).
/// המצב לפי הבחירה ב"מראה". כל צבע שיוצא מכאן זוכר את בן הזוג שלו במצב השני (בהיר ↔ כהה),
/// וכשהמצב משתנה ThemeSwap מחליף כל צבע על המסך בבן הזוג שלו - במקום, בלי לבנות את המסכים מחדש. פונט Rubik, בלי מודגש.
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
    /// <summary>מפתח הערכה הנוכחית - App בונה את המסכים מחדש כשהוא משתנה.</summary>
    public static string Key => Graphite ? "graphite" : Dark ? "dark" : "light" + Blue;
    /// <summary>בכחול 2 ובכחול 2 כהה הכרטיס הבולט כחול לילה עם טקסט לבן (בכחול 1 הוא לבן).</summary>
    public static bool HeroOnNavy => Blue >= 2 || Graphite;

    private static Color C(string hex) => Color.FromArgb(hex);
    // צבע 0-255 עם שקיפות 0-1. (Color.FromRgba עם מספרים שלמים ושקיפות עשרונית מפרש את הצבע כ-0-1, כלומר לבן)
    private static Color A(int r, int g, int b, float a) => new(r / 255f, g / 255f, b / 255f, a);

    // ---------------- בני זוג (בהיר ↔ כהה) ----------------
    // לכל צבע / צל שיוצא מכאן נרשם בן הזוג שלו במצב השני (לפי האובייקט עצמו, לא לפי הערך:
    // אותו כחול לילה בבהיר הופך בכהה לצבעים שונים במקומות שונים).
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> _twins = new();
    // צל "אין צל" (בכהה לכרטיסים אין צל): ThemeSwap מוריד אותו מהרכיב וזוכר אותו
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Shadow, object> _noShadow = new();

    // הצד הכהה של כל זוג (כדי לדעת אם ערך כבר במצב הנוכחי)
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> _darkSide = new();

    private static bool Link(object light, object dark)
    {
        if (ReferenceEquals(light, dark)) return false;
        _twins.AddOrUpdate(light, dark);
        _twins.AddOrUpdate(dark, light);
        _darkSide.AddOrUpdate(dark, true);
        return true;
    }

    /// <summary>
    /// הערך שצריך להיות במקום value במצב הנוכחי: בן הזוג שלו, אם value שייך למצב השני.
    /// false אם value לא תלוי במצב או שהוא כבר במצב הנוכחי (כך החלפה כפולה לא הופכת אותו בחזרה).
    /// </summary>
    public static bool TryTwin(object value, out object twin)
    {
        twin = null!;
        if (!_twins.TryGetValue(value, out var other)) return false;
        bool valueDark = _darkSide.TryGetValue(value, out _);
        if (valueDark == Dark) return false;
        twin = other;
        return true;
    }
    // עובי מסגרת שתלוי במצב (בבהיר בלי מסגרת - הצל מפריד; בכהה מסגרת דקה). ThemeSwap מעדכן אותו במעבר.
    // באנדרואיד המסגרת תופסת מקום בתוך הכרטיס, אז מה שהמסגרת מוסיפה יורד מהריפוד - הגודל זהה בשני המצבים ושום דבר לא זז
    private sealed class EdgeInfo { public double Light, Dark; public Thickness Pad; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Border, EdgeInfo> _edges = new();
    /// <summary>קובע עובי מסגרת לכל מצב, וזוכר אותו למעבר בין המצבים.</summary>
    public static T Edge<T>(T border, double light, double dark) where T : Border
    {
        if (_edges.TryGetValue(border, out var e)) { e.Light = light; e.Dark = dark; }
        else _edges.Add(border, e = new EdgeInfo { Light = light, Dark = dark, Pad = border.Padding });
        ApplyEdge(border, e);
        return border;
    }
    /// <summary>מעדכן עובי וריפוד לפי המצב הנוכחי, אם נקבע ב-Edge.</summary>
    public static bool TryApplyEdge(Border border)
    {
        if (!_edges.TryGetValue(border, out var e)) return false;
        ApplyEdge(border, e);
        return true;
    }
    private static void ApplyEdge(Border b, EdgeInfo e)
    {
        double thick = Dark ? e.Dark : e.Light;
        double less = thick - Math.Min(e.Light, e.Dark);   // בבהיר (בלי מסגרת) הריפוד כמו שהוא
        b.StrokeThickness = thick;
        b.Padding = new Thickness(Math.Max(0, e.Pad.Left - less), Math.Max(0, e.Pad.Top - less), Math.Max(0, e.Pad.Right - less), Math.Max(0, e.Pad.Bottom - less));
    }

    /// <summary>האם זה הצל הריק (כרטיס בכהה).</summary>
    public static bool IsNoShadow(Shadow shadow) => _noShadow.TryGetValue(shadow, out _);

    private static Color Copy(Color c) => new(c.Red, c.Green, c.Blue, c.Alpha);

    /// <summary>צבע שתלוי במצב: מחזיר את הצבע של המצב הנוכחי, וזוכר את בן הזוג שלו.</summary>
    public static Color Pick(Color light, Color dark)
    {
        var l = Copy(light); var d = Copy(dark);
        Link(l, d);
        return Dark ? d : l;
    }
    public static Color Pick(string light, string dark) => Pick(C(light), C(dark));

    /// <summary>אותו צבע בשקיפות אחרת - ובן הזוג שלו באותה שקיפות (במקום WithAlpha, שמאבד את בן הזוג).</summary>
    public static Color Fade(Color c, float alpha)
    {
        var f = c.WithAlpha(alpha);
        if (_twins.TryGetValue(c, out var other) && other is Color oc)
        {
            var g = oc.WithAlpha(alpha);
            if (_darkSide.TryGetValue(c, out _)) Link(g, f); else Link(f, g);
        }
        return f;
    }

    private static Shadow NoShadow()
    {
        var s = new Shadow { Brush = new SolidColorBrush(Colors.Transparent), Opacity = 0, Radius = 0 };
        _noShadow.AddOrUpdate(s, true);
        return s;
    }

    /// <summary>צל שתלוי במצב (null = בלי צל).</summary>
    private static Shadow? PickShadow(Shadow? light, Shadow? dark)
    {
        var l = light ?? NoShadow(); var d = dark ?? NoShadow();
        Link(l, d);
        var s = Dark ? d : l;
        // הצל הריק חוזר כאובייקט כדי שהרכיב יזכור את הצל של המצב השני; ThemeSwap מוריד אותו מהרכיב כשהוא נכנס למסך
        return s;
    }

    /// <summary>צבע לכל ערכה (בהיר, כהה, כחול 1, כחול 2, כחול 2 כהה - בלי ערך משלו כמו כהה): אותו אובייקט בכל קריאה.</summary>
    private sealed class Pair(Color light, Color dark, Color? blue1 = null, Color? blue2 = null, Color? graphite = null)
    {
        private readonly bool _linked = Link(blue2 ?? light, graphite ?? dark);
        /// <summary>הצבע בבהיר / בכהה, בלי קשר למצב הנוכחי.</summary>
        public Color L => blue2 ?? light;
        public Color D => graphite ?? dark;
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
    public static Color TabIndicator => Pick("#1F2D5C", "#3D5291");
    public static Color TabIconSelected => Graphite ? Colors.White : HeroOnNavy ? Colors.White : Primary;
    /// <summary>מסגרת של כפתור משני / שדה בפוקוס.</summary>
    /// <summary>מסגרת של שעה פנויה: בכהה מסגרת דקה, בבהיר שקופה (הצל מפריד).</summary>
    public static Color ChipEdge => Pick(Colors.Transparent, _chipBorder.D);
    public static Color SoftBorder => Pick("#93B4FD", "#4A5263");

    // ---------------- רקעים ----------------
    /// <summary>כחול הלילה של בהיר - צבע ההדגשה של בהיר.</summary>
    public static readonly Color Navy = Color.FromArgb("#1F2D5C");
    /// <summary>התכלת של כהה - צבע ההדגשה של כהה (טאב נבחר, כפתור ראשי בכרטיס הבולט, אייקונים בסרגל).</summary>
    public static readonly Color DarkAccent = Color.FromArgb("#9FB2E6");
    /// <summary>צבע ההדגשה של המצב הנוכחי (אייקונים, ספינר).</summary>
    public static Color Accent => Pick(Navy, DarkAccent);
    /// <summary>"הדרגה" בצבע אחד, במקומות שמצפים ל-LinearGradientBrush.</summary>
    private static LinearGradientBrush Flat(Color c) => new(new GradientStopCollection { new GradientStop(c, 0f), new GradientStop(c, 1f) }, new Point(0, 0), new Point(0, 1));
    /// <summary>הדרגה עדינה מלמעלה למטה (הכפתור הראשי והכרטיס הבולט).</summary>
    private static LinearGradientBrush Vertical(Color top, Color bottom) => new(new GradientStopCollection { new GradientStop(top, 0f), new GradientStop(bottom, 1f) }, new Point(0, 0), new Point(0, 1));

    /// <summary>רקע כל המסכים: אוף וייט (בהיר) או גרפיט (כהה).</summary>
    public static LinearGradientBrush PageBrush => Flat(Pick("#F6F6F3", "#131417"));

    /// <summary>הרקע של הכרטיס הבולט: כחול לילה עם הדרגה עדינה (בכהה קצת בהיר יותר, כדי שיבלוט על הגרפיט).</summary>
    public static Brush HeroCardBrush => Vertical(Pick("#26376F", "#304274"), Pick("#1F2D5C", "#24335F"));

    /// <summary>הכפתור / הבחירה הראשית: כחול לילה (בהיר) או כחול (כהה), מלא, טקסט לבן.</summary>
    public static Brush HeroBrush => new SolidColorBrush(Pick(Navy, C("#3D5291")));

    // ---------------- צללים ("עומק רך") ----------------
    // צל רך וקצר מתחת לכרטיסים ולשעות, וצל צמוד וקטן מתחת לבחירה ולכפתור הראשי. בכהה הצל שחור וחזק יותר.
    private static Shadow MakeShadow(Color color, float opacity, float radius, float y) =>
        new() { Brush = new SolidColorBrush(color), Opacity = opacity, Radius = radius, Offset = new Point(0, y) };
    /// <summary>כרטיסים, שעות פנויות, ימים בסרגל.</summary>
    // בכהה בלי צל: שחור על גרפיט כמעט לא נראה, ובאנדרואיד כל צל הוא שכבה נוספת שמציירים - עשרות משבצות עם צל תקעו את ההחלקה בין ימים
    public static Shadow? CardShadow => PickShadow(MakeShadow(C("#141E3C"), 0.08f, 10, 3), null);
    /// <summary>הכרטיס הבולט.</summary>
    // בכהה: צל כהה ועדין (הזוהר הכחול בלט מדי)
    public static Shadow HeroShadow => PickShadow(MakeShadow(Navy, 0.30f, 20, 8), MakeShadow(C("#000000"), 0.35f, 14, 6))!;
    /// <summary>הכפתור הראשי, השעה והיום הנבחרים.</summary>
    public static Shadow ButtonShadow => PickShadow(MakeShadow(Navy, 0.25f, 4, 2), MakeShadow(Colors.Black, 0.40f, 4, 2))!;
    /// <summary>מתחת לסרגל העליון.</summary>
    public static Shadow BarShadow => PickShadow(MakeShadow(C("#141E3C"), 0.07f, 10, 2), MakeShadow(Colors.Black, 0.40f, 12, 2))!;
    /// <summary>פינות: 14 לכרטיסים ולכרטיס הבולט, 12 לכפתורים ולשעות.</summary>
    private const double CardRadius = 14;
    private const double ButtonRadius = 12;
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

    /// <summary>כרטיס: משטח אטום עם צל רך (בכהה גם מסגרת דקה, כדי שיבלוט על הגרפיט).</summary>
    public static Border Card(View content, Thickness? padding = null) => Edge(new Border
    {
        BackgroundColor = Surface,
        Stroke = Pick(Colors.Transparent, _glassStroke.D),
        Shadow = CardShadow,
        StrokeShape = new RoundRectangle { CornerRadius = CardRadius },
        Padding = padding ?? new Thickness(16),
        Content = content
    }, 0, 1);

    /// <summary>כרטיס בולט (השיעור הבא): כחול לילה, טקסט לבן, זוהר כחול מתחת. בכהה - מסגרת תכלת דקה.</summary>
    public static Border HeroCard(View content, Thickness? padding = null) => Edge(new Border
    {
        Background = HeroCardBrush,
        Shadow = HeroShadow,
        Stroke = Pick(Colors.Transparent, A(159, 178, 230, 0.14f)),
        StrokeShape = new RoundRectangle { CornerRadius = CardRadius },
        Padding = padding ?? new Thickness(18, 16),
        Content = content
    }, 0, 1);

    /// <summary>כפתור קטן בכרטיס הבולט: ראשי מלא (אוף וייט בבהיר, תכלת בכהה), משני רק מסגרת לבנה דקה.</summary>
    public static Border HeroButton(string text, string icon, bool primary, Action onTap)
    {
        Color fg = primary ? Navy : Colors.White;
        return new Border
        {
            Background = new SolidColorBrush(primary ? C("#F8F8F6") : Colors.Transparent),
            Stroke = primary ? Colors.Transparent : Pick(A(255, 255, 255, 0.35f), A(255, 255, 255, 0.25f)),
            StrokeThickness = primary ? 0 : 1,
            StrokeShape = new RoundRectangle { CornerRadius = ButtonRadius },
            Padding = new Thickness(8, 9),
            Content = new HorizontalStackLayout
            {
                Spacing = 5, HorizontalOptions = LayoutOptions.Center,
                Children = { Icon(icon, fg, 17), new Label { Text = text, FontSize = FontSmall, TextColor = fg, VerticalOptions = LayoutOptions.Center } }
            }
        }.OnTap(onTap);
    }

    /// <summary>
    /// הסרגל העליון: ברוחב מלא, צמוד למעלה, בצבע של שורת המצב (MainActivity) וקו דק מתחת.
    /// start / end - כפתור התפריט ואייקון הפרופיל.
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
            Shadow = BarShadow,
            // רווח של פיקסל בתחתית (BoxView שקוף נצבע שחור באנדרואיד)
            Content = new VerticalStackLayout { Spacing = 0, Children = { grid, new ContentView { HeightRequest = 1 } } }
        };
    }

    /// <summary>רקע הסרגל העליון (גם ביומן): בצבע של שורת המצב.</summary>
    public static LinearGradientBrush BarBrush => Flat(Pick("#FAFAF8", "#17191D"));
    /// <summary>הקו מתחת לסרגל העליון: שקוף, הצל (BarShadow) מפריד במקומו.</summary>
    public static Color BarLine => Colors.Transparent;

    /// <summary>כפתור 36x36 בסרגל העליון: אייקון בצבע ההדגשה, בלי ריבוע מאחוריו.</summary>
    public static Border BarTile(string icon) => new()
    {
        WidthRequest = 36, HeightRequest = 36,
        BackgroundColor = Colors.Transparent, StrokeThickness = 0,
        StrokeShape = new RoundRectangle { CornerRadius = ButtonRadius },
        HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center,
        Content = Icon(icon, Accent, 22)
    };

    /// <summary>אייקון פרופיל (אדם) בצד שמאל של הסרגל העליון.</summary>
    public static Border Avatar() => new()
    {
        WidthRequest = 36, HeightRequest = 36,
        BackgroundColor = Colors.Transparent, StrokeThickness = 0,
        StrokeShape = new Ellipse(),
        HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Center,
        Content = Icon("person", Accent, 22)
    };

    /// <summary>תגית קטנה על הכרטיס הבולט ("בעוד יומיים").</summary>
    public static Border HeroTag(string text) => new()
    {
        BackgroundColor = HeroOnNavy ? A(255, 255, 255, 0.16f) : Dark ? A(56, 189, 248, 0.16f) : Blue == 1 ? C("#DCE7FF") : C("#E0F2FE"),
        StrokeThickness = 0,
        StrokeShape = new RoundRectangle { CornerRadius = ButtonRadius },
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
            BackgroundColor = soft ?? Surface,   // לבן כמו שאר הכרטיסים (בכהה זהה לקודם)
            StrokeThickness = 0,
            Shadow = CardShadow,
            StrokeShape = new RoundRectangle { CornerRadius = CardRadius },
            Content = grid
        };
    }

    /// <summary>"צ'יפ" של שעה: פנוי (Tan), תפוס (אפור), או נבחר (כחול כהה).</summary>
    public static Border TimeChip(string text, bool free, bool selected = false)
    {
        return Edge(new Border
        {
            BackgroundColor = selected ? Primary : free ? Surface : TakenBg,
            Stroke = selected ? Primary : free ? ChipEdge : TakenBg,
            Shadow = selected ? ButtonShadow : free ? CardShadow : null,
            StrokeShape = new RoundRectangle { CornerRadius = ButtonRadius },
            Padding = new Thickness(11, 7),
            Margin = new Thickness(0, 0, 6, 6),
            Content = new Label
            {
                Text = text,
                FontSize = 15,
                TextColor = selected ? OnPrimary : free ? ButtonText : TakenText,
                HorizontalTextAlignment = TextAlignment.Center
            }
        }, free && !selected ? 0 : 1, 1);   // שעה פנויה בבהיר: בלי מסגרת, הצל מפריד
    }

    /// <summary>כפתור ראשי (כחול מלא) - אחד בכל מסך.</summary>
    public static Button PrimaryButton(string text) => new()
    {
        Text = text,
        BackgroundColor = Primary,
        Background = HeroBrush,
        Shadow = ButtonShadow,
        TextColor = Colors.White,
        CornerRadius = (int)ButtonRadius,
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
        BorderColor = Pick(Navy, C("#4A5263")),   // מסגרת (כמו "ביטול" / "סגירה" בחלונות)
        BorderWidth = 1.5,
        CornerRadius = (int)ButtonRadius,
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
            StrokeShape = new RoundRectangle { CornerRadius = ButtonRadius },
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
            StrokeShape = new RoundRectangle { CornerRadius = ButtonRadius },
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
                StrokeShape = new RoundRectangle { CornerRadius = ButtonRadius },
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
            StrokeShape = new RoundRectangle { CornerRadius = CardRadius },
            Padding = new Thickness(10, 8),
            Content = grid
        };
        if (onOpen != null) row.OnTap(onOpen);
        return row;
    }

    /// <summary>
    /// קבצים כתוויות קטנות (אייקון ושם מקוצר), שתיים בשורה וממורכזות. לחיצה על תווית פותחת את הקובץ.
    /// (לא FlexLayout - בתוך גיליון הוא תופס גובה מיותר)
    /// </summary>
    public static View FileChips(IEnumerable<LessonFile> files, Action<LessonFile> onOpen)
    {
        var list = files.ToList();
        var stack = new VerticalStackLayout { Spacing = 6 };
        for (int i = 0; i < list.Count; i += 2)
        {
            var row = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center };
            foreach (var f in list.Skip(i).Take(2))
            {
                var chip = new Border
                {
                    BackgroundColor = PrimarySoft,
                    StrokeThickness = 0,
                    StrokeShape = new RoundRectangle { CornerRadius = 10 },
                    Padding = new Thickness(8, 6, 10, 6),
                    Content = new HorizontalStackLayout
                    {
                        Spacing = 6,
                        Children =
                        {
                            Icon(FileIcon(f), Primary, 18),
                            new Label
                            {
                                Text = f.Name, FontSize = FontCaption, TextColor = PrimaryText,
                                MaximumWidthRequest = list.Count == 1 ? 240 : 120,
                                LineBreakMode = LineBreakMode.MiddleTruncation, MaxLines = 1,
                                VerticalOptions = LayoutOptions.Center
                            }
                        }
                    }
                };
                chip.OnTap(() => onOpen(f));
                row.Children.Add(chip);
            }
            stack.Children.Add(row);
        }
        return stack;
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
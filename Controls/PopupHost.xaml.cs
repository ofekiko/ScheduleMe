namespace OfekTutor.Controls;

/// <summary>
/// אפשרות בגיליון הפעולות. Background = צבע ההדגשה של השורה (אייקון וטקסט), למשל ירוק ל-WhatsApp.
/// Icon = שם אייקון מ-Material Icons (אם אין - נבחר לפי האימוג'י שבתחילת הטקסט).
/// </summary>
/// Tile = כפתור במסגרת (אייקון מעל טקסט), כמה כאלה עומדים זה לצד זה בשורה אחת (למשל ניווט / התקשר / WhatsApp).
/// <summary>תוצאת חלון "הערות וקבצים": ההערה, הקבצים הקיימים שנשארו, וקבצים חדשים שעוד לא הועלו.</summary>
public record NoteFilesResult(string Note, List<LessonFile> Kept, List<FileResult> Added);

public record PopupAction(string Text, Color? Background = null, Color? TextColor = null, string? Icon = null, bool Tile = false);

/// <summary>
/// מנוע החלונות הקופצים המשותף. כל המתודות מחזירות Task שמסתיים כשהמשתמש בוחר.
/// לחיצה על הרקע סוגרת את החלון ומחזירה את ערך ה"ביטול" (false / null).
/// </summary>
public partial class PopupHost : ContentView
{
    private static Color RowText => Theme.Primary;
    private static Color RowIcon => Theme.TextMuted;
    private static Color DestructiveText => Theme.Danger;
    private static Color DestructiveBackground => Theme.DangerSoft;

    /// <summary>
    /// אימוג'י בתחילת טקסט של אפשרות -> אייקון קו נקי. הטקסט שמוחזר לקוד נשאר המקורי (עם האימוג'י),
    /// כך שכל ההשוואות בקוד (action == "...") ממשיכות לעבוד.
    /// </summary>
    private static readonly (string Emoji, string Icon)[] EmojiIcons =
    {
        ("❌", "close"), ("🔀", "swap_horiz"), ("📝", "edit_note"), ("💻", "videocam"), ("📎", "attach_file"),
        ("ℹ️", "info"), ("ℹ", "info"), ("💰", "payments"), ("🧭", "navigation"), ("📞", "call"), ("💬", "chat"),
        ("🔁", "repeat"), ("⛔", "block"), ("🛑", "stop_circle"), ("🏠", "home"), ("✅", "check_circle"),
        ("↩️", "undo"), ("↩", "undo"), ("🧾", "receipt_long"), ("🔔", "notifications"), ("👤", "person"),
        ("📅", "event"), ("🕰️", "history"), ("🕰", "history"), ("🔒", "lock"), ("🚪", "logout"),
        ("📋", "content_copy"), ("⚙️", "settings"), ("⚙", "settings"), ("📚", "menu_book"), ("🗑️", "delete"),
        ("🗑", "delete"), ("📄", "description"), ("🗂️", "folder"), ("📊", "bar_chart"),
        ("✏️", "edit"), ("✏", "edit"), ("💲", "sell"), ("⏳", "schedule")
    };

    /// <summary>מפריד אימוג'י מתחילת הטקסט: (אייקון, טקסט בלי האימוג'י).</summary>
    public static (string? Icon, string Text) SplitEmoji(string text)
    {
        foreach (var (emoji, icon) in EmojiIcons)
        {
            if (text.StartsWith(emoji, StringComparison.Ordinal))
                return (icon, text[emoji.Length..].TrimStart('️').TrimStart());
        }
        return (null, text);
    }

    // הפעולה שסוגרת את החלון הפתוח עם ערך ה"ביטול" שלו
    private Action? _cancelCurrent;

    private static readonly List<WeakReference<PopupHost>> AllHosts = new();

    public PopupHost()
    {
        InitializeComponent();
        // ב-.NET 10 אנדרואיד מוסיף ריווח בגובה סרגל הניווט של המערכת - אצלנו סרגל הטאבים כבר מפריד,
        // אז בלי זה נשאר שטח ריק מתחת לגיליון / פס שאפשר ללחוץ דרכו
        // (כל השכבות של הגיליון - אחרת אחת מהן מוסיפה את הריווח)
        SafeAreaEdges = SafeAreaEdges.None;
        RootGrid.SafeAreaEdges = SafeAreaEdges.None;
        ActionSheetPopup.SafeAreaEdges = SafeAreaEdges.None;
        ActionSheetStack.SafeAreaEdges = SafeAreaEdges.None;
        ActionSheetGrab.SafeAreaEdges = SafeAreaEdges.None;
        ActionSheetScroll.SafeAreaEdges = SafeAreaEdges.None;
        ActionSheetButtonsContainer.SafeAreaEdges = SafeAreaEdges.None;

        // גרירה של הגיליון למטה סוגרת אותו. באנדרואיד - מכל מקום על הגיליון (SheetBorder),
        // בשאר הפלטפורמות - מהחלק העליון בלבד
#if ANDROID
        ActionSheetPopup.Dragging += dy => ActionSheetPopup.TranslationY = dy;
        ActionSheetPopup.Released += dy => _ = ReleaseSheet(dy);
#else
        var pan = new PanGestureRecognizer();
        pan.PanUpdated += OnSheetPanned;
        ActionSheetGrab.GestureRecognizers.Add(pan);
#endif
        lock (AllHosts) AllHosts.Add(new WeakReference<PopupHost>(this));
    }

    /// <summary>סוגר את החלון הפתוח (אם יש) כאילו המשתמש ביטל.</summary>
    public void Dismiss()
    {
        if (IsVisible || _cancelCurrent != null) Close(null);
    }

    /// <summary>הודעה קצרה בתחתית המסך שנעלמת לבד (כמו באתר), לאישור פעולה בלי חלון שצריך לסגור.</summary>
    public static void Toast(string text)
    {
#if ANDROID
        MainThread.BeginInvokeOnMainThread(() =>
            Android.Widget.Toast.MakeText(Android.App.Application.Context, text, Android.Widget.ToastLength.Short)?.Show());
#endif
    }

    /// <summary>כפתור "חזור" של הטלפון: סוגר חלון פתוח (לא מסך "רגע..." של פעולה שרצה). true אם נסגר חלון.</summary>
    public static bool DismissOpen()
    {
        List<PopupHost> hosts = new();
        lock (AllHosts)
        {
            AllHosts.RemoveAll(w => !w.TryGetTarget(out _));
            foreach (var w in AllHosts) if (w.TryGetTarget(out var h) && h._cancelCurrent != null) hosts.Add(h);
        }
        foreach (var h in hosts) h.Close(null);
        return hosts.Count > 0;
    }

    /// <summary>סוגר את כל החלונות הפתוחים בכל המסכים (למשל במעבר טאב).</summary>
    public static void DismissAll()
    {
        List<PopupHost> hosts = new();
        lock (AllHosts)
        {
            AllHosts.RemoveAll(w => !w.TryGetTarget(out _));
            foreach (var w in AllHosts) if (w.TryGetTarget(out var h)) hosts.Add(h);
        }
        foreach (var h in hosts) h.Dismiss();
    }

    // ---------------- Alert ----------------

    public Task ShowAlert(string title, string message, string ok = "אישור")
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        AlertTitleLabel.Text = title;
        AlertMessageLabel.Text = message;
        AlertOkButton.Text = ok;
        Open(AlertPopup, () => tcs.TrySetResult(true));
        _alertTcs = tcs;
        return tcs.Task;
    }

    private TaskCompletionSource<bool>? _alertTcs;
    private void AlertOk_Clicked(object? sender, EventArgs e) => Close(() => _alertTcs?.TrySetResult(true));

    // ---------------- Confirm ----------------

    public Task<bool> ShowConfirm(string title, string message, string accept = "כן", string cancel = "לא")
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ConfirmTitleLabel.Text = title;
        ConfirmMessageLabel.Text = message;
        ConfirmOkButton.Text = accept;
        ConfirmCancelButton.Text = cancel;
        // פעולה שאי אפשר לבטל (מחיקה / ביטול שיעור) - כפתור אדום
        bool destructive = accept.Contains("מחק") || accept.Contains("בטל") || accept.Contains("הסר") || accept.Contains("הפסק");
        ConfirmOkButton.BackgroundColor = destructive ? DestructiveText : Theme.Primary;
        Open(ConfirmPopup, () => tcs.TrySetResult(false));
        _confirmTcs = tcs;
        return tcs.Task;
    }

    private TaskCompletionSource<bool>? _confirmTcs;
    private void ConfirmOk_Clicked(object? sender, EventArgs e) => Close(() => _confirmTcs?.TrySetResult(true));
    private void ConfirmCancel_Clicked(object? sender, EventArgs e) => Close(() => _confirmTcs?.TrySetResult(false));

    // ---------------- Prompt ----------------

    /// <returns>הטקסט שהוקלד, או null אם המשתמש ביטל.</returns>
    public Task<string?> ShowPrompt(string title, string message, string accept = "אישור", string cancel = "ביטול",
                                    string? initialValue = "", Keyboard? keyboard = null)
    {
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        PromptTitleLabel.Text = title;
        PromptMessageLabel.Text = message;
        PromptMessageLabel.IsVisible = !string.IsNullOrWhiteSpace(message);
        PromptOkButton.Text = accept;
        PromptCancelButton.Text = cancel;
        PromptEntry.Text = initialValue ?? "";
        PromptEntry.Keyboard = keyboard ?? Keyboard.Default;
        Open(PromptPopup, () => tcs.TrySetResult(null));
        _promptTcs = tcs;
        return tcs.Task;
    }

    private TaskCompletionSource<string?>? _promptTcs;
    private void PromptOk_Clicked(object? sender, EventArgs e) => Close(() => _promptTcs?.TrySetResult(PromptEntry.Text));
    private void PromptCancel_Clicked(object? sender, EventArgs e) => Close(() => _promptTcs?.TrySetResult(null));

    // ---------------- Action Sheet (גיליון מלמטה) ----------------

    /// <returns>הטקסט של האפשרות שנבחרה, או null אם המשתמש ביטל.</returns>
    public Task<string?> ShowActionSheet(string title, string cancel, string? destruction, params string[] buttons)
    {
        var actions = new List<PopupAction>();
        actions.AddRange((buttons ?? Array.Empty<string>()).Select(b => new PopupAction(b)));
        // פעולה הרסנית (מחיקה וכו') בסוף, באדום
        if (!string.IsNullOrEmpty(destruction))
            actions.Add(new PopupAction(destruction, DestructiveBackground, DestructiveText, "delete"));
        return ShowActionSheet(title, cancel, actions.ToArray());
    }

    /// <returns>הטקסט של האפשרות שנבחרה, או null אם המשתמש ביטל.</returns>
    public Task<string?> ShowActionSheet(string title, string cancel, params PopupAction[] actions)
    {
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        // שורה ראשונה = כותרת, השאר = שורת משנה באפור ("קביעת שיעור לשעה 10:15\nבחר משך שיעור:")
        var lines = (title ?? "").Split('\n', 2);
        ActionSheetTitleLabel.Text = lines[0].Trim().TrimEnd(':'); // בלי נקודתיים בסוף ("בחר מקצוע:")
        ActionSheetTitleLabel.IsVisible = !string.IsNullOrWhiteSpace(lines[0]);
        ActionSheetSubtitleLabel.Text = lines.Length > 1 ? lines[1].Trim().TrimEnd(':') : "";
        ActionSheetSubtitleLabel.IsVisible = lines.Length > 1 && !string.IsNullOrWhiteSpace(lines[1]);
        ActionSheetCancelButton.Text = cancel;
        ActionSheetCancelButton.IsVisible = true; // ShowPanel מסתיר אותו
        ActionSheetButtonsContainer.Children.Clear();

        // בחירה קצרה (משך שיעור, מקצוע, ילד) - צ'יפים זה לצד זה במקום רשימה
        if (IsChipChoice(actions))
        {
            var chips = new Grid { ColumnSpacing = 8, Margin = new Thickness(40, 0) }; // אותו רוחב כמו "ביטול"
            for (int i = 0; i < actions.Length; i++)
            {
                chips.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                string chosen = actions[i].Text;
                chips.Add(BuildChip(chosen, () => Close(() => tcs.TrySetResult(chosen))), i, 0);
            }
            ActionSheetButtonsContainer.Children.Add(chips);
            Open(ActionSheetPopup, () => tcs.TrySetResult(null));
            _actionSheetTcs = tcs;
            return tcs.Task;
        }

        // כפתורי מסגרת (Tile) - בשורה אחת, זה לצד זה
        var tiles = actions.Where(a => a.Tile).ToList();
        if (tiles.Count > 0)
        {
            var row = new Grid { ColumnSpacing = 10, Margin = new Thickness(0, 4, 0, 6) };
            for (int i = 0; i < tiles.Count; i++)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                string chosen = tiles[i].Text;
                row.Add(BuildTile(tiles[i], () => Close(() => tcs.TrySetResult(chosen))), i, 0);
            }
            ActionSheetButtonsContainer.Children.Add(row);
        }

        foreach (var action in actions.Where(a => !a.Tile))
        {
            string chosen = action.Text;
            ActionSheetButtonsContainer.Children.Add(BuildRow(action, () => Close(() => tcs.TrySetResult(chosen))));
        }

        FitScrollToScreen();
        Open(ActionSheetPopup, () => tcs.TrySetResult(null));
        _actionSheetTcs = tcs;
        return tcs.Task;
    }

    /// <summary>
    /// גיליון עם תוכן חופשי בלבד (בלי כותרת ובלי "ביטול") שנשאר פתוח עד ClosePanel -
    /// למשל מדריך עם כמה שלבים שמתחלפים בתוך אותו חלון. מסתיים כשנסגר (גם בגרירה / לחיצה על הרקע).
    /// </summary>
    public Task<string?> ShowPanel(View content)
    {
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        ActionSheetTitleLabel.IsVisible = false;
        ActionSheetSubtitleLabel.IsVisible = false;
        ActionSheetCancelButton.IsVisible = false;
        ActionSheetButtonsContainer.Children.Clear();
        ActionSheetButtonsContainer.Children.Add(content);
        FitScrollToScreen();
        Open(ActionSheetPopup, () => tcs.TrySetResult(null));
        _actionSheetTcs = tcs;
        return tcs.Task;
    }

    /// <summary>סוגר את הגיליון של ShowPanel ומחזיר את result.</summary>
    public void ClosePanel(string? result) => Close(() => _actionSheetTcs?.TrySetResult(result));

    /// <summary>
    /// רשימה ארוכה (למשל בחירת תלמיד) גוללת בתוך הגיליון, כך ש"ביטול" תמיד נשאר על המסך
    /// ולא נחבא מאחורי סרגל הלשוניות למטה. משאירים מקום לכותרת, ל"ביטול" ולמרווח למעלה.
    /// </summary>
    private void FitScrollToScreen()
    {
        double h = Height > 0 ? Height : (Window?.Height ?? 800);
        double reserved = 210 + (ActionSheetSubtitleLabel.IsVisible ? 24 : 0);
        ActionSheetScroll.MaximumHeightRequest = Math.Clamp(h - reserved, 160, 600);
    }

    /// <summary>1-4 אפשרויות קצרות בלי אייקונים ובלי פעולה הרסנית -> צ'יפים בשורה אחת.</summary>
    private static bool IsChipChoice(PopupAction[] actions) =>
        actions.Length is >= 1 and <= 4 &&
        actions.All(a => !a.Tile && a.Icon == null && a.Background == null && a.TextColor == null &&
                         SplitEmoji(a.Text).Icon == null && a.Text.Length <= 12);

    /// <summary>צ'יפ: מסגרת כחולה בהירה, רקע כחול בהיר מאוד, טקסט במרכז.</summary>
    private static View BuildChip(string text, Action onTap)
    {
        var chip = new Border
        {
            Stroke = Theme.ChipBorder,
            StrokeThickness = 1,
            BackgroundColor = Theme.ButtonBg,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(6, 13),
            Content = new Label
            {
                Text = text, FontSize = 16, TextColor = Theme.ButtonText,
                HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.TailTruncation
            }
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (s, e) =>
        {
            chip.BackgroundColor = Theme.TabSelected;
            await Task.Delay(60);
            onTap();
        };
        chip.GestureRecognizers.Add(tap);
        return chip;
    }

    /// <summary>
    /// שורה בגיליון: אייקון בצד (על רקע החלון) ולידו כפתור צבעוני רך עם הטקסט במרכז. כל השורה לחיצה.
    /// כחול = רגיל, אדום = פעולה הרסנית, צבע אחר אם הועבר (למשל ירוק ל-WhatsApp).
    /// </summary>
    private static View BuildRow(PopupAction action, Action onTap)
    {
        var (emojiIcon, text) = SplitEmoji(action.Text);
        string? icon = action.Icon ?? emojiIcon;

        bool destructive = action.TextColor == DestructiveText;
        // טקסט לבן = הפעולה הראשית (למשל "המשך" בקביעת שיעור): כפתור מלא בכחול לילה, כמו שאר הכפתורים הראשיים
        bool solid = !destructive && action.Background != null && action.TextColor == Colors.White;
        Color iconColor, textColor, bg;
        if (solid) { bg = Theme.Pick(Theme.Navy, Color.FromArgb("#3D5291")); iconColor = Theme.Accent; textColor = Theme.OnPrimary; }
        else if (destructive) { iconColor = DestructiveText; textColor = Theme.DangerText; bg = Theme.BlockSoft; }
        else if (action.Background != null) { iconColor = textColor = action.Background; bg = Theme.Fade(action.Background, 0.10f); }
        else { iconColor = Theme.Pick(Color.FromArgb("#1F2D5C"), Color.FromArgb("#93C5FD")); textColor = Theme.PrimaryText; bg = Theme.Surface; }
        // כפתור רגיל: לבן עם מסגרת דקה (כמו "סגירה"), לא אפור
        bool plain = !solid && !destructive && action.Background == null;

        // הכפתור הצבעוני: רק הטקסט, במרכז
        var button = new Border
        {
            StrokeThickness = plain ? 1 : 0,
            Stroke = plain ? Theme.Pick("#E7E5E0", "#3A3E46") : Colors.Transparent,
            BackgroundColor = bg,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Padding = new Thickness(12, 14),
            Shadow = solid ? Theme.ButtonShadow : null,
            Content = new Label
            {
                Text = text,
                FontSize = 16,
                TextColor = textColor,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.WordWrap
            }
        };

        // האייקון מחוץ לכפתור, בצד, על הרקע של החלון
        var row = new Grid
        {
            // עמודה ריקה משמאל ברוחב של עמודת האייקון - הכפתור בדיוק באמצע
            ColumnDefinitions = { new ColumnDefinition(new GridLength(30)), new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(30)) },
            ColumnSpacing = 10
        };
        if (icon != null) row.Add(Theme.Icon(icon, iconColor, 22), 0, 0);
        row.Add(button, 1, 0);

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (s, e) =>
        {
            button.Opacity = 0.6; // משוב קצר על הלחיצה
            await Task.Delay(70);
            button.Opacity = 1;
            onTap();
        };
        row.GestureRecognizers.Add(tap);
        return row;
    }

    /// <summary>כפתור מסגרת: מסגרת בצבע ההדגשה, רקע בהיר מאוד באותו צבע, אייקון מעל טקסט.</summary>
    private static View BuildTile(PopupAction action, Action onTap)
    {
        var (emojiIcon, text) = SplitEmoji(action.Text);
        string? icon = action.Icon ?? emojiIcon;
        Color accent = action.Background ?? RowText;

        var tile = new Border
        {
            Stroke = accent,
            StrokeThickness = 1,
            BackgroundColor = Theme.Fade(accent, 0.07f),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Padding = new Thickness(6, 10),
            Content = new VerticalStackLayout
            {
                Spacing = 3,
                HorizontalOptions = LayoutOptions.Center,
                Children =
                {
                    icon != null ? Theme.Icon(icon, accent, 24) : new BoxView { HeightRequest = 0 },
                    new Label { Text = text, FontSize = 14, FontAttributes = FontAttributes.None, TextColor = accent, HorizontalTextAlignment = TextAlignment.Center }
                }
            }
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (s, e) =>
        {
            tile.BackgroundColor = Theme.Fade(accent, 0.18f);
            await Task.Delay(60);
            onTap();
        };
        tile.GestureRecognizers.Add(tap);
        return tile;
    }

    /// <summary>
    /// כמו ShowActionSheet, עם תוכן מעוצב מעל האפשרויות (למשל כרטיס פרטי שיעור ואז "נווט" / "התקשר").
    /// </summary>
    public Task<string?> ShowDetailsSheet(string title, View content, string cancel, params PopupAction[] actions)
    {
        var task = ShowActionSheet(title, cancel, actions);
        content.Margin = new Thickness(0, 0, 0, 10);
        ActionSheetButtonsContainer.Children.Insert(0, content);
        return task;
    }

    /// <summary>
    /// כמו ShowActionSheet, עם טקסט מעל האפשרויות (למשל פרטי שיעור ואז "נווט" / "התקשר").
    /// </summary>
    /// <returns>הטקסט של האפשרות שנבחרה, או null אם המשתמש ביטל.</returns>
    public Task<string?> ShowDetailsSheet(string title, string message, string cancel, params PopupAction[] actions)
    {
        var task = ShowActionSheet(title, cancel, actions);
        ActionSheetButtonsContainer.Children.Insert(0, new Label
        {
            Text = message,
            FontSize = 15,
            TextColor = Theme.TextBody,
            LineBreakMode = LineBreakMode.WordWrap,
            Margin = new Thickness(4, 0, 4, 10)
        });
        return task;
    }

    // ---------------- הערות וקבצים (חלון אחד) ----------------

    private const string NoteFilesAccept = "\u0001accept";
    /// <summary>הגודל של כל קובץ שנבחר, כדי שאפשר יהיה לפתוח את החלון שוב עם אותם קבצים (חזרה מהסיכום).</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FileResult, object> PickedSizes = new();

    /// <summary>
    /// גיליון אחד עם תיבת טקסט להערה וכפתור לצירוף קבצים (עד 5, עד 15MB לקובץ).
    /// קבצים חדשים לא עולים כאן - הם חוזרים ב-Added והקורא מעלה אותם (למשל אחרי שהשיעור נקבע).
    /// </summary>
    /// <returns>מה שנבחר, או null אם המשתמש ביטל.</returns>
    public async Task<NoteFilesResult?> ShowNoteAndFiles(string title, string? subtitle, string? note,
                                                         IEnumerable<LessonFile>? files, string accept, string cancel = "ביטול",
                                                         IEnumerable<FileResult>? added = null)
    {
        const int maxFiles = 5;
        var kept = files?.ToList() ?? new List<LessonFile>();
        var newFiles = (added ?? Enumerable.Empty<FileResult>())
            .Select(f => (File: f, Size: PickedSizes.TryGetValue(f, out var s) ? (long)s : 0L)).ToList();

        var editor = new Editor
        {
            Text = note ?? "",
            Placeholder = "למשל: נתמקד במשוואות",
            PlaceholderColor = Theme.TextFaint,
            TextColor = Theme.Text,
            FontSize = 16,
            MaxLength = 2000,
            AutoSize = EditorAutoSizeOption.TextChanges,
            MinimumHeightRequest = 90,
            BackgroundColor = Colors.Transparent
        };
        var editorFrame = new Border
        {
            Stroke = Theme.Disabled, StrokeThickness = 1, BackgroundColor = Theme.Surface,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(10, 2), Content = editor
        };
        editor.Focused += (s, e) => editorFrame.Stroke = Theme.Primary;
        editor.Unfocused += (s, e) => editorFrame.Stroke = Theme.Disabled;

        var list = new VerticalStackLayout { Spacing = 8 };
        var error = new Label { FontSize = 14, TextColor = DestructiveText, HorizontalTextAlignment = TextAlignment.Center, IsVisible = false };
        var attach = new Button { Text = "צירוף קובץ", ImageSource = Theme.IconSource("attach_file", Theme.ButtonText, 20), ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Left, 8), Style = (Style)Resources["SecondaryButton"] };
        var ok = new Button { Text = accept, Style = (Style)Resources["PrimaryButton"], Margin = new Thickness(0, 6, 0, 0) };

        void Render()
        {
            list.Children.Clear();
            foreach (var f in kept.ToList())
                list.Children.Add(Theme.FileRow(f, null, () => { kept.Remove(f); Render(); }));
            foreach (var a in newFiles.ToList())
                list.Children.Add(Theme.FileRow(new LessonFile { Name = a.File.FileName, Size = a.Size }, null, () => { newFiles.Remove(a); Render(); }));
            list.IsVisible = list.Children.Count > 0;
            int count = kept.Count + newFiles.Count;
            attach.IsEnabled = count < maxFiles;
            attach.Text = count < maxFiles ? "צירוף קובץ" : $"אפשר לצרף עד {maxFiles} קבצים";
        }

        attach.Clicked += async (s, e) =>
        {
            editor.Unfocus();
            IEnumerable<FileResult?>? picked;
            try { picked = await FilePicker.Default.PickMultipleAsync(new PickOptions { PickerTitle = "בחירת קבצים לצירוף" }); }
            catch (Exception ex) { AppLog.Error("NoteAndFiles.Pick", ex); return; }
            if (picked == null) return;
            var tooBig = new List<string>();
            foreach (var p in picked)
            {
                if (p == null || kept.Count + newFiles.Count >= maxFiles) continue;
                long size = 0;
                try { await using var st = await p.OpenReadAsync(); if (st.CanSeek) size = st.Length; }
                catch (Exception ex) { AppLog.Error("NoteAndFiles.Size", ex); }
                if (size > CloudFunctions.MaxFileBytes) { tooBig.Add(p.FileName); continue; }
                PickedSizes.AddOrUpdate(p, size);
                newFiles.Add((p, size));
            }
            Render();
            error.Text = tooBig.Count > 0 ? $"אפשר לצרף קבצים עד 15MB. לא צורף: {string.Join(", ", tooBig)}" : "";
            error.IsVisible = tooBig.Count > 0;
        };

        var sheetTask = ShowActionSheet(subtitle == null ? title : $"{title}\n{subtitle}", cancel);
        var content = new VerticalStackLayout { Spacing = 10, Children = { editorFrame, list, error, attach, ok } };
        ActionSheetButtonsContainer.Children.Add(content);
        ok.Clicked += (s, e) => Close(() => _actionSheetTcs?.TrySetResult(NoteFilesAccept));
        Render();

        string? r = await sheetTask;
        if (r != NoteFilesAccept) return null;
        return new NoteFilesResult((editor.Text ?? "").Trim(), kept, newFiles.Select(a => a.File).ToList());
    }

    /// <summary>
    /// גיליון עם תיבת טקסט של כמה שורות (למשל משוב). מחזיר את הטקסט (בלי רווחים בקצוות), או null אם בוטל.
    /// "שליחה" לא סוגר כשהתיבה ריקה - מופיעה הודעה מתחת.
    /// </summary>
    public async Task<string?> ShowTextSheet(string title, string? subtitle, string placeholder, string accept, string cancel = "ביטול", int maxLength = 2000)
    {
        var editor = new Editor
        {
            Placeholder = placeholder, PlaceholderColor = Theme.TextFaint, TextColor = Theme.Text,
            FontSize = 16, MaxLength = maxLength, AutoSize = EditorAutoSizeOption.TextChanges,
            MinimumHeightRequest = 110, BackgroundColor = Colors.Transparent
        };
        var frame = new Border
        {
            Stroke = Theme.Disabled, StrokeThickness = 1, BackgroundColor = Theme.Surface,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(10, 2), Content = editor
        };
        editor.Focused += (s, e) => frame.Stroke = Theme.Primary;
        editor.Unfocused += (s, e) => frame.Stroke = Theme.Disabled;
        var error = new Label { FontSize = 14, TextColor = DestructiveText, HorizontalTextAlignment = TextAlignment.Center, IsVisible = false };
        editor.TextChanged += (s, e) => error.IsVisible = false;
        // באותו רוחב ובאותן פינות כמו "ביטול" מתחתיו
        var ok = new Button { Text = accept, Style = (Style)Resources["PrimaryButton"], CornerRadius = 14, Margin = new Thickness(40, 6, 40, 0) };

        var sheetTask = ShowActionSheet(subtitle == null ? title : $"{title}\n{subtitle}", cancel);
        ActionSheetButtonsContainer.Children.Add(new VerticalStackLayout { Spacing = 10, Children = { frame, error, ok } });
        ok.Clicked += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(editor.Text))
            {
                error.Text = "כתבו משהו לפני השליחה.";
                error.IsVisible = true;
                return;
            }
            Close(() => _actionSheetTcs?.TrySetResult(NoteFilesAccept));
        };

        string? r = await sheetTask;
        return r == NoteFilesAccept ? (editor.Text ?? "").Trim() : null;
    }

    private TaskCompletionSource<string?>? _actionSheetTcs;
    private void ActionSheetCancel_Clicked(object? sender, EventArgs e) => Close(() => _actionSheetTcs?.TrySetResult(null));

    // ---------------- גרירה של הגיליון ----------------

    private double _dragY;

    private async void OnSheetPanned(object? sender, PanUpdatedEventArgs e)
    {
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                _dragY = 0;
                break;
            case GestureStatus.Running:
                // רק למטה (למעלה לא זז)
                _dragY = Math.Max(0, e.TotalY);
                ActionSheetPopup.TranslationY = _dragY;
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                await ReleaseSheet(_dragY);
                _dragY = 0;
                break;
        }
    }

    /// <summary>סוף גרירה: מספיק רחוק - הגיליון נסגר, אחרת חוזר למקום.</summary>
    private async Task ReleaseSheet(double dy)
    {
        if (dy > Math.Max(90, ActionSheetPopup.Height * 0.25))
        {
            await ActionSheetPopup.TranslateTo(0, ActionSheetPopup.Height + 40, 150, Easing.CubicIn);
            Close(null);
            ActionSheetPopup.TranslationY = 0;
        }
        else
        {
            await ActionSheetPopup.TranslateTo(0, 0, 150, Easing.CubicOut);
        }
    }

    // ---------------- פתיחה / סגירה ----------------

    private void Overlay_Tapped(object? sender, TappedEventArgs e) => Close(null);

    private void Open(View popup, Action cancel)
    {
        // אם חלון אחר עדיין פתוח, סוגרים אותו כאילו בוטל כדי שאף await לא ייתקע
        var previous = _cancelCurrent;
        HideAll();
        previous?.Invoke();

        _cancelCurrent = cancel;
        // חלון (למשל הודעת שגיאה) מעל מסך הטעינה: מסתירים את הטעינה בזמן שהוא פתוח
        BusyLayer.IsVisible = false;
        Overlay.IsVisible = true;
        popup.IsVisible = true;
        IsVisible = true;

        // הגיליון עולה מלמטה; חלון במרכז מופיע בהדרגה
        if (popup == ActionSheetPopup)
        {
            popup.TranslationY = 400;
            _ = popup.TranslateTo(0, 0, 200, Easing.CubicOut);
        }
        else
        {
            popup.Opacity = 0;
            popup.Scale = 0.96;
            _ = popup.FadeTo(1, 140);
            _ = popup.ScaleTo(1, 140, Easing.CubicOut);
        }
    }

    private void Close(Action? complete)
    {
        var cancel = _cancelCurrent;
        _cancelCurrent = null;
        HideAll();
        IsVisible = false;
        if (_busyCount > 0) ShowBusyLayer(); // הודעה שקפצה באמצע פעולה נסגרה - הפעולה עוד רצה

        if (complete != null) complete();
        else cancel?.Invoke();
    }

    // ---------------- מסך טעינה ----------------

    private int _busyCount;

    /// <summary>
    /// מסך טעינה שחוסם את המסך עד שהפעולה מסתיימת:
    /// using (Popups.Busy("קובע את השיעור...")) { await ...; }
    /// תמיד כתוב רק "טוען..." - הטקסט שמועבר הוא רק תיעוד בקוד של מה שקורה.
    /// </summary>
    public IDisposable Busy(string? what = null)
    {
        _busyCount++;
        BusyLabel.Text = "טוען...";
        if (_cancelCurrent == null) ShowBusyLayer();
        return new BusyToken(this);
    }

    private void ShowBusyLayer()
    {
        Overlay.IsVisible = false; // למסך הטעינה רקע משלו, ולחיצה עליו לא סוגרת כלום
        BusyLayer.IsVisible = true;
        IsVisible = true;
    }

    private void EndBusy()
    {
        if (_busyCount == 0 || --_busyCount > 0) return;
        BusyLayer.IsVisible = false;
        Overlay.IsVisible = true;
        if (_cancelCurrent == null) IsVisible = false; // אין חלון פתוח
    }

    private sealed class BusyToken : IDisposable
    {
        private PopupHost? _host;
        public BusyToken(PopupHost host) => _host = host;
        public void Dispose()
        {
            var host = _host;
            _host = null;
            if (host == null) return;
            if (MainThread.IsMainThread) host.EndBusy();
            else MainThread.BeginInvokeOnMainThread(host.EndBusy);
        }
    }

    private void HideAll()
    {
        AlertPopup.IsVisible = false;
        ConfirmPopup.IsVisible = false;
        PromptPopup.IsVisible = false;
        ActionSheetPopup.IsVisible = false;
    }
}

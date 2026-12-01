namespace OfekTutor.Controls;

/// <summary>
/// כפתור באפשרויות של Action Sheet, עם צבעים אופציונליים.
/// </summary>
public record PopupAction(string Text, Color? Background = null, Color? TextColor = null);

/// <summary>
/// מנוע החלונות הקופצים המשותף. כל המתודות מחזירות Task שמסתיים כשהמשתמש בוחר.
/// לחיצה על הרקע סוגרת את החלון ומחזירה את ערך ה"ביטול" (false / null).
/// </summary>
public partial class PopupHost : ContentView
{
    private static readonly Color DefaultButtonBackground = Color.FromArgb("#F3F4F6");
    private static readonly Color DefaultButtonText = Color.FromArgb("#333333");
    private static readonly Color DestructiveBackground = Color.FromArgb("#FEE2E2");
    private static readonly Color DestructiveText = Color.FromArgb("#EF4444");

    // הפעולה שסוגרת את החלון הפתוח עם ערך ה"ביטול" שלו
    private Action? _cancelCurrent;

    public PopupHost()
    {
        InitializeComponent();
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

    // ---------------- Action Sheet ----------------

    /// <returns>הטקסט של הכפתור שנבחר, או null אם המשתמש ביטל.</returns>
    public Task<string?> ShowActionSheet(string title, string cancel, string? destruction, params string[] buttons)
    {
        var actions = new List<PopupAction>();
        if (!string.IsNullOrEmpty(destruction))
            actions.Add(new PopupAction(destruction, DestructiveBackground, DestructiveText));
        actions.AddRange((buttons ?? Array.Empty<string>()).Select(b => new PopupAction(b)));
        return ShowActionSheet(title, cancel, actions.ToArray());
    }

    /// <returns>הטקסט של הכפתור שנבחר, או null אם המשתמש ביטל.</returns>
    public Task<string?> ShowActionSheet(string title, string cancel, params PopupAction[] actions)
    {
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        ActionSheetTitleLabel.Text = title;
        ActionSheetCancelButton.Text = cancel;
        ActionSheetButtonsContainer.Children.Clear();

        foreach (var action in actions)
        {
            var btn = new Button
            {
                Text = action.Text,
                BackgroundColor = action.Background ?? DefaultButtonBackground,
                TextColor = action.TextColor ?? DefaultButtonText,
                CornerRadius = 10,
                FontAttributes = FontAttributes.Bold
            };
            string chosen = action.Text;
            btn.Clicked += (s, e) => Close(() => tcs.TrySetResult(chosen));
            ActionSheetButtonsContainer.Children.Add(btn);
        }

        Open(ActionSheetPopup, () => tcs.TrySetResult(null));
        _actionSheetTcs = tcs;
        return tcs.Task;
    }

    /// <summary>
    /// כמו ShowActionSheet, עם טקסט מעל הכפתורים (למשל פרטי שיעור ואז "נווט" / "התקשר").
    /// </summary>
    /// <returns>הטקסט של הכפתור שנבחר, או null אם המשתמש ביטל.</returns>
    public Task<string?> ShowDetailsSheet(string title, string message, string cancel, params PopupAction[] actions)
    {
        var task = ShowActionSheet(title, cancel, actions);
        ActionSheetButtonsContainer.Children.Insert(0, new Label
        {
            Text = message,
            FontSize = 15,
            TextColor = Color.FromArgb("#4B5563"),
            LineBreakMode = LineBreakMode.WordWrap,
            Margin = new Thickness(0, 0, 0, 5)
        });
        return task;
    }

    private TaskCompletionSource<string?>? _actionSheetTcs;
    private void ActionSheetCancel_Clicked(object? sender, EventArgs e) => Close(() => _actionSheetTcs?.TrySetResult(null));

    // ---------------- פתיחה / סגירה ----------------

    private void Overlay_Tapped(object? sender, TappedEventArgs e) => Close(null);

    private void Open(View popup, Action cancel)
    {
        // אם חלון אחר עדיין פתוח, סוגרים אותו כאילו בוטל כדי שאף await לא ייתקע
        var previous = _cancelCurrent;
        HideAll();
        previous?.Invoke();

        _cancelCurrent = cancel;
        popup.IsVisible = true;
        IsVisible = true;
    }

    private void Close(Action? complete)
    {
        var cancel = _cancelCurrent;
        _cancelCurrent = null;
        HideAll();
        IsVisible = false;

        if (complete != null) complete();
        else cancel?.Invoke();
    }

    private void HideAll()
    {
        AlertPopup.IsVisible = false;
        ConfirmPopup.IsVisible = false;
        PromptPopup.IsVisible = false;
        ActionSheetPopup.IsVisible = false;
    }
}

using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>הודעה אחת ב"הודעות": הודעה של אופק לכולם (Broadcast) או התראה אישית (/Inbox).</summary>
public class MessageItem
{
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public long At { get; set; }
    public bool FromTeacher { get; set; }
    /// <summary>המפתח ב-/Broadcasts או ב-/Inbox/{uid} (למחיקה).</summary>
    public string Key { get; set; } = "";
}

/// <summary>
/// כמה הודעות לא נקראו (הנקודה האדומה על ☰ והמספר בתפריט). נטען במסך הבית ובחזרה לאפליקציה.
/// "נקרא" = ישן מ-/Students/{uid}/MessagesSeenAt (מתעדכן כשפותחים את "הודעות").
/// </summary>
public static class MessagesState
{
    public static int Unread { get; private set; }
    public static string StudentName { get; set; } = "";
    public static event Action? Changed;

    private class Raw { public string? Title { get; set; } public string? Body { get; set; } public string? Text { get; set; } public long At { get; set; } }

    /// <summary>כל ההודעות, מהחדשה לישנה.</summary>
    public static async Task<List<MessageItem>> LoadAll()
    {
        string? uid = FirebaseService.CurrentUid;
        if (uid == null) return new();
        var broadcasts = FirebaseService.Db.Child("Broadcasts").OnceAsync<Raw>();
        var inbox = FirebaseService.Db.Child("Inbox").Child(uid).OnceAsync<Raw>();
        var hidden = HiddenBroadcasts(uid);
        await Task.WhenAll(broadcasts, inbox, hidden);
        return broadcasts.Result.Where(b => b.Object != null && !hidden.Result.Contains(b.Key))
                .Select(b => new MessageItem { Key = b.Key, Title = "הודעה מאופק", Body = b.Object.Text ?? "", At = b.Object.At, FromTeacher = true })
            .Concat(inbox.Result.Where(i => i.Object != null).Select(i => new MessageItem { Key = i.Key, Title = i.Object.Title ?? "", Body = i.Object.Body ?? "", At = i.Object.At }))
            .OrderByDescending(m => m.At).ToList();
    }

    /// <summary>הודעות של אופק שהתלמיד מחק אצלו (/Students/{uid}/HiddenBroadcasts).</summary>
    private static async Task<HashSet<string>> HiddenBroadcasts(string uid)
    {
        try
        {
            var all = await FirebaseService.Db.Child("Students").Child(uid).Child("HiddenBroadcasts").OnceAsync<bool>();
            return all.Select(h => h.Key).ToHashSet();
        }
        catch { return new(); }
    }

    /// <summary>ה-X על הודעה: התראה אישית נמחקת מ-/Inbox; הודעה של אופק לכולם רק מוסתרת אצל התלמיד הזה.</summary>
    public static async Task Delete(MessageItem m)
    {
        string? uid = FirebaseService.CurrentUid;
        if (uid == null || string.IsNullOrEmpty(m.Key)) return;
        if (m.FromTeacher)
            await FirebaseService.Db.Child("Students").Child(uid).Child("HiddenBroadcasts").Child(m.Key).PutAsync(true);
        else
            await FirebaseService.Db.Child("Inbox").Child(uid).Child(m.Key).DeleteAsync();
    }

    private static async Task<long> SeenAt(string uid)
    {
        try { return await FirebaseService.Db.Child("Students").Child(uid).Child("MessagesSeenAt").OnceSingleAsync<long>(); }
        catch { return 0; }
    }

    public static async Task Refresh()
    {
        try
        {
            string? uid = FirebaseService.CurrentUid;
            if (uid == null) return;
            var all = LoadAll();
            var seen = SeenAt(uid);
            await Task.WhenAll(all, seen);
            Set(all.Result.Count(m => m.At > seen.Result));
        }
        catch (Exception ex) { AppLog.Error("MessagesState.Refresh", ex); }
    }

    public static async Task MarkSeen()
    {
        Set(0);
        try
        {
            string? uid = FirebaseService.CurrentUid;
            if (uid == null) return;
            await FirebaseService.Db.Child("Students").Child(uid).Child("MessagesSeenAt").PutAsync(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        }
        catch (Exception ex) { AppLog.Error("MessagesState.MarkSeen", ex); }
    }

    public static void Reset() { StudentName = ""; Set(0); }

    private static void Set(int value)
    {
        Unread = value;
        MainThread.BeginInvokeOnMainThread(() => Changed?.Invoke());
    }
}

/// <summary>
/// "הודעות" (מתפריט הצד): הודעות של אופק לכל התלמידים (בכחול, למעלה לפי התאריך) והתראות אישיות -
/// תזכורות, שיעור שבוטל, מקום שהתפנה. מהחדש לישן, חודש אחורה.
/// X על הודעה מוחק אותה. "בחירה" בסרגל העליון: מסמנים הודעות (או "בחירת הכל") ולוחצים "מחיקה" - בלי חלון אישור.
/// </summary>
public class MessagesPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _list = new() { Padding = new Thickness(16, 14, 16, 24), Spacing = 10 };
    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");
    private List<MessageItem> _items = new();
    private readonly ToolbarItem _selectItem;
    private bool _selecting;
    private readonly HashSet<MessageItem> _chosen = new();
    private readonly Dictionary<MessageItem, (Border Card, Border Check, View Close, Brush BaseStroke, double BaseThickness)> _cards = new();
    private readonly Grid _bar;
    private readonly Label _allText = new() { FontSize = 15, TextColor = Theme.PrimaryText, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    private readonly Label _delText = new() { FontSize = 15, TextColor = Colors.White, VerticalOptions = LayoutOptions.Center };
    private readonly Border _delButton;

    public MessagesPage()
    {
        Title = "הודעות";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        var refresh = new RefreshView { Content = new ScrollView { Content = _list }, RefreshColor = Theme.Primary };
        refresh.Refreshing += async (s, e) => { await Load(); refresh.IsRefreshing = false; };
        _selectItem = new ToolbarItem { Text = "בחירה", Order = ToolbarItemOrder.Primary, Command = new Command(() => SetSelecting(!_selecting)) };

        // הסרגל התחתון במצב בחירה: "בחירת הכל" ו"מחיקה (N)" באדום
        var allButton = new Border
        {
            BackgroundColor = Theme.Surface, Stroke = Theme.ChipBorder, StrokeThickness = 1.5, HeightRequest = 48,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 }, Content = _allText
        }.OnTap(() => { if (_chosen.Count == _items.Count) _chosen.Clear(); else foreach (var m in _items) _chosen.Add(m); Paint(); });
        _delButton = new Border
        {
            BackgroundColor = Theme.Danger, StrokeThickness = 0, HeightRequest = 48,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Content = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, Children = { Theme.Icon("delete", Colors.White, 20), _delText } }
        };
        _delButton.OnTap(() => _ = DeleteChosen());
        _bar = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10,
            Padding = new Thickness(16, 10, 16, 16), BackgroundColor = Theme.Page, IsVisible = false
        };
        _bar.Add(allButton, 0, 0);
        _bar.Add(_delButton, 1, 0);

        var root = new Grid { RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) } };
        root.Add(refresh, 0, 0);
        root.Add(_bar, 0, 1);
        root.Add(_popups, 0, 0);
        Grid.SetRowSpan(_popups, 2);
        Content = root;
    }

    private void SetSelecting(bool on)
    {
        _selecting = on;
        _chosen.Clear();
        Paint();
    }

    /// <summary>מצייר מחדש את מצב הבחירה: עיגולי סימון, הסרגל התחתון וטקסט הכפתורים.</summary>
    private void Paint()
    {
        _selectItem.Text = _selecting ? "ביטול" : "בחירה";
        _bar.IsVisible = _selecting;
        foreach (var (m, v) in _cards)
        {
            bool on = _chosen.Contains(m);
            v.Check.IsVisible = _selecting;
            v.Close.IsVisible = !_selecting;
            v.Check.BackgroundColor = on ? Theme.Primary : Colors.Transparent;
            v.Check.Stroke = on ? Theme.Primary : Theme.TextFaint;
            v.Check.Content!.IsVisible = on;
            v.Card.Stroke = on ? new SolidColorBrush(Theme.Primary) : v.BaseStroke;
            v.Card.StrokeThickness = on ? 2 : v.BaseThickness;
        }
        _allText.Text = _items.Count > 0 && _chosen.Count == _items.Count ? "ביטול הבחירה" : "בחירת הכל";
        _delText.Text = _chosen.Count > 0 ? $"מחיקה ({_chosen.Count})" : "מחיקה";
        _delButton.Opacity = _chosen.Count > 0 ? 1 : 0.5;
    }

    /// <summary>מוחק את ההודעות שסומנו (התראות אישיות נמחקות, הודעות של אופק מוסתרות).</summary>
    private async Task DeleteChosen()
    {
        var del = _chosen.ToList();
        if (del.Count == 0) return;
        foreach (var m in del) _cards[m].Card.Opacity = 0.3;
        var results = await Task.WhenAll(del.Select(async m =>
        {
            try { await MessagesState.Delete(m); return true; }
            catch (Exception ex) { AppLog.Error("MessagesPage.DeleteChosen", ex); return false; }
        }));
        for (int i = 0; i < del.Count; i++)
        {
            var m = del[i];
            if (results[i]) { _list.Children.Remove(_cards[m].Card); _cards.Remove(m); _items.Remove(m); }
            else _cards[m].Card.Opacity = 1;
        }
        SetSelecting(false);
        SyncSelectButton();
        if (results.Any(r => !r)) await _popups.ShowAlert("חלק מההודעות לא נמחקו", "נסו שוב בעוד רגע.", "סגירה");
        if (_items.Count == 0) await Load(); // "אין הודעות"
    }

    /// <summary>הכפתור "בחירה" מופיע רק כשיש הודעות.</summary>
    private void SyncSelectButton()
    {
        bool show = _items.Count > 0;
        if (show && !ToolbarItems.Contains(_selectItem)) ToolbarItems.Add(_selectItem);
        else if (!show) { ToolbarItems.Remove(_selectItem); if (_selecting) SetSelecting(false); }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
        _ = MessagesState.MarkSeen();
    }

    private async Task Load()
    {
        if (_list.Children.Count == 0)
            _list.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 80, 0, 0) });
        List<MessageItem> items;
        try { items = await MessagesState.LoadAll(); }
        catch (Exception ex)
        {
            AppLog.Error("MessagesPage.Load", ex);
            _list.Children.Clear();
            await _popups.ShowAlert("ההודעות לא נטענו", "נסו שוב בעוד רגע.", "סגירה");
            return;
        }

        _list.Children.Clear();
        _cards.Clear();
        _chosen.Clear();
        _items = items;
        SyncSelectButton();
        if (items.Count == 0)
        {
            _list.Children.Add(new VerticalStackLayout
            {
                Spacing = 8, Margin = new Thickness(0, 70, 0, 0),
                Children =
                {
                    Theme.Icon("forum", Theme.TextFaint, 44),
                    new Label { Text = "אין הודעות", FontSize = 17, FontAttributes = FontAttributes.None, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center },
                    new Label { Text = "כאן יופיעו הודעות מאופק, תזכורות לשיעורים ועדכונים.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center }
                }
            });
            return;
        }
        foreach (var m in items) _list.Children.Add(Card(m));
        Paint();
    }

    private async Task Remove(MessageItem m, View card)
    {
        try
        {
            await card.FadeToAsync(0, 150);
            _list.Children.Remove(card);
            _items.Remove(m);
            _cards.Remove(m);
            SyncSelectButton();
            await MessagesState.Delete(m);
            if (_list.Children.Count == 0) await Load(); // "אין הודעות"
        }
        catch (Exception ex)
        {
            AppLog.Error("MessagesPage.Delete", ex);
            await _popups.ShowAlert("ההודעה לא נמחקה", "נסו שוב בעוד רגע.", "סגירה");
            await Load();
        }
    }

    /// <summary>"היום 14:05" / "אתמול 20:00" / "יום שלישי 3/12".</summary>
    public static string When(long at)
    {
        var zoneNow = IsraelTime.Now;
        var t = DateTimeOffset.FromUnixTimeMilliseconds(at).UtcDateTime.Add(zoneNow - DateTime.UtcNow).AddSeconds(0);
        t = new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0);
        if (t.Date == zoneNow.Date) return $"היום {t:HH:mm}";
        if (t.Date == zoneNow.Date.AddDays(-1)) return $"אתמול {t:HH:mm}";
        return t.ToString("dddd d/M", Hebrew);
    }

    private static string IconFor(MessageItem m) =>
        m.FromTeacher || m.Title == "הודעה מאופק" ? "campaign" :
        m.Title.Contains("בוטל") ? "event_busy" :
        m.Title.Contains("התפנה") ? "event_available" :
        m.Title.Contains("הועבר") ? "swap_horiz" :
        m.Title.Contains("משך") ? "timelapse" :
        m.Title.Contains("נקבע") ? "event" :
        m.Title.Contains("תזכורת") || m.Title.Contains("מחר") || m.Title.Contains("היום") ? "alarm" : "notifications";

    private View Card(MessageItem m)
    {
        Color fg = m.FromTeacher ? Theme.PrimaryText : Theme.Text;
        var head = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8
        };
        // עיגול סימון (רק במצב בחירה)
        var check = new Border
        {
            WidthRequest = 22, HeightRequest = 22, StrokeThickness = 1.5, Stroke = Theme.TextFaint, BackgroundColor = Colors.Transparent,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(), VerticalOptions = LayoutOptions.Center, IsVisible = false,
            Content = Theme.Icon("check", Theme.OnPrimary, 16)
        };
        head.Add(check, 0, 0);
        // X קטן למחיקה (אזור הלחיצה גדול מהאייקון)
        var close = new Grid { WidthRequest = 30, HeightRequest = 30, Margin = new Thickness(0, -6, 0, -6), Children = { Theme.Icon("close", Theme.TextFaint, 18) } };
        head.Add(close, 4, 0);
        head.Add(Theme.Icon(IconFor(m), m.FromTeacher ? Theme.Primary : Theme.Slate, 20), 1, 0);
        head.Add(new Label { Text = m.Title, FontSize = 15, FontAttributes = FontAttributes.None, TextColor = fg, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation }, 2, 0);
        head.Add(new Label { Text = When(m.At), FontSize = 12, TextColor = Theme.TextMuted, VerticalOptions = LayoutOptions.Center }, 3, 0);
        var stack = new VerticalStackLayout { Spacing = 6, Children = { head } };
        if (!string.IsNullOrWhiteSpace(m.Body))
            stack.Children.Add(new Label { Text = m.Body, FontSize = Theme.FontBody, TextColor = m.FromTeacher ? Theme.PrimaryText : Theme.TextMuted, LineBreakMode = LineBreakMode.WordWrap });
        var card = Theme.Card(stack, new Thickness(14, 12));
        close.OnTap(() => { if (!_selecting) _ = Remove(m, card); });
        if (m.FromTeacher)
        {
            card.BackgroundColor = Theme.PrimarySoft;
            card.Stroke = Theme.ChipBorder;
        }
        // במצב בחירה: לחיצה על ההודעה מסמנת / מבטלת סימון
        card.OnTap(() => { if (!_selecting) return; if (!_chosen.Remove(m)) _chosen.Add(m); Paint(); });
        _cards[m] = (card, check, close, card.Stroke, card.StrokeThickness);
        return card;
    }
}

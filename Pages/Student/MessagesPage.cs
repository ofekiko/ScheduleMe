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
/// X על הודעה מוחק אותה, ו"מחיקת הכל" בסרגל העליון מוחק את כולן (בלי חלון אישור).
/// </summary>
public class MessagesPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _list = new() { Padding = new Thickness(16, 14, 16, 24), Spacing = 10 };
    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");
    private List<MessageItem> _items = new();
    private readonly ToolbarItem _deleteAll;

    public MessagesPage()
    {
        Title = "הודעות";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        var refresh = new RefreshView { Content = new ScrollView { Content = _list }, RefreshColor = Theme.Primary };
        refresh.Refreshing += async (s, e) => { await Load(); refresh.IsRefreshing = false; };
        Content = new Grid { Children = { refresh, _popups } };
        _deleteAll = new ToolbarItem { Text = "מחיקת הכל", Order = ToolbarItemOrder.Primary, Command = new Command(async () => await DeleteAll()) };
    }

    /// <summary>"מחיקת הכל": מוחק את כל ההודעות שמוצגות (התראות אישיות נמחקות, הודעות של אופק מוסתרות).</summary>
    private async Task DeleteAll()
    {
        if (_items.Count == 0) return;
        var all = _items.ToList();
        _items.Clear();
        ToolbarItems.Remove(_deleteAll);
        _list.Children.Clear();
        _list.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 80, 0, 0) });
        try { await Task.WhenAll(all.Select(MessagesState.Delete)); }
        catch (Exception ex)
        {
            AppLog.Error("MessagesPage.DeleteAll", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו למחוק את כל ההודעות.", "סגור");
        }
        await Load();
    }

    /// <summary>הכפתור "מחיקת הכל" מופיע רק כשיש הודעות.</summary>
    private void SyncDeleteAll()
    {
        bool show = _items.Count > 0;
        if (show && !ToolbarItems.Contains(_deleteAll)) ToolbarItems.Add(_deleteAll);
        else if (!show) ToolbarItems.Remove(_deleteAll);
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
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לטעון את ההודעות.", "סגור");
            return;
        }

        _list.Children.Clear();
        _items = items;
        SyncDeleteAll();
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
    }

    private async Task Remove(MessageItem m, View card)
    {
        try
        {
            await card.FadeToAsync(0, 150);
            _list.Children.Remove(card);
            _items.Remove(m);
            SyncDeleteAll();
            await MessagesState.Delete(m);
            if (_list.Children.Count == 0) await Load(); // "אין הודעות"
        }
        catch (Exception ex)
        {
            AppLog.Error("MessagesPage.Delete", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו למחוק את ההודעה.", "סגור");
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
        m.FromTeacher ? "campaign" :
        m.Title.Contains("בוטל") ? "event_busy" :
        m.Title.Contains("התפנה") ? "event_available" :
        m.Title.Contains("הועבר") ? "swap_horiz" :
        m.Title.Contains("נקבע") ? "event" :
        m.Title.Contains("תזכורת") || m.Title.Contains("מחר") || m.Title.Contains("היום") ? "alarm" : "notifications";

    private View Card(MessageItem m)
    {
        Color fg = m.FromTeacher ? Theme.PrimaryText : Theme.Text;
        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8 };
        // X קטן למחיקה (אזור הלחיצה גדול מהאייקון)
        var close = new Grid { WidthRequest = 30, HeightRequest = 30, Margin = new Thickness(0, -6, 0, -6), Children = { Theme.Icon("close", Theme.TextFaint, 18) } };
        head.Add(close, 3, 0);
        head.Add(Theme.Icon(IconFor(m), m.FromTeacher ? Theme.Primary : Theme.Slate, 20), 0, 0);
        head.Add(new Label { Text = m.Title, FontSize = 15, FontAttributes = FontAttributes.None, TextColor = fg, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation }, 1, 0);
        head.Add(new Label { Text = When(m.At), FontSize = 12, TextColor = Theme.TextMuted, VerticalOptions = LayoutOptions.Center }, 2, 0);
        var stack = new VerticalStackLayout { Spacing = 6, Children = { head } };
        if (!string.IsNullOrWhiteSpace(m.Body))
            stack.Children.Add(new Label { Text = m.Body, FontSize = Theme.FontBody, TextColor = m.FromTeacher ? Theme.PrimaryText : Theme.TextMuted, LineBreakMode = LineBreakMode.WordWrap });
        var card = Theme.Card(stack, new Thickness(14, 12));
        close.OnTap(() => _ = Remove(m, card));
        if (m.FromTeacher)
        {
            card.BackgroundColor = Theme.PrimarySoft;
            card.Stroke = Theme.ChipBorder;
        }
        return card;
    }
}

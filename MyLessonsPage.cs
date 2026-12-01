using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "השיעורים שלי": השיעורים הקרובים, ומתחתם 10 השיעורים האחרונים שהתקיימו.
/// לניהול שיעור (ביטול, העברה, קבצים) - לוחצים עליו ביומן.
/// </summary>
public class MyLessonsPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _list = new() { Padding = new Thickness(16, 8, 16, 24) };
    private readonly RefreshView _refresh;

    public MyLessonsPage()
    {
        Title = "השיעורים שלי";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        _refresh = new RefreshView { Content = new ScrollView { Content = _list }, RefreshColor = Theme.Primary };
        _refresh.Refreshing += async (s, e) => { await Load(); _refresh.IsRefreshing = false; };
        Content = new Grid { Children = { _refresh, _popups } };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private async Task Load()
    {
        if (_list.Children.Count == 0)
            _list.Children.Add(new ActivityIndicator { IsRunning = true, Color = Theme.Primary, Margin = new Thickness(0, 80, 0, 0) });

        DateTime today = IsraelTime.Today;
        List<ScheduleEntry> upcoming, history;
        try
        {
            var range = CloudFunctions.GetSchedule(today, today.AddDays(Math.Min(ScheduleRules.Current.MaxDaysAhead, 21)), includeHistory: true);
            var result = await range;
            upcoming = result.Days.Values.SelectMany(d => d).Where(l => l.IsMine)
                .Where(l => DateTime.Parse(l.DateString).Add(TimeSpan.Parse(l.StartTimeString)).AddMinutes(l.DurationMinutes) > IsraelTime.Now)
                .OrderBy(l => l.DateString + l.StartTimeString).ToList();
            history = result.History ?? new List<ScheduleEntry>();
        }
        catch (Exception ex)
        {
            AppLog.Error("MyLessonsPage.Load", ex);
            _list.Children.Clear();
            await _popups.ShowAlert("שגיאה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו לטעון את השיעורים.", "סגור");
            return;
        }

        _list.Children.Clear();
        _list.Children.Add(Theme.SectionLabel("השיעורים הקרובים"));
        if (upcoming.Count == 0)
            _list.Children.Add(new Label { Text = "אין שיעורים מתוכננים. אפשר לקבוע בטאב \"יומן\".", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, Margin = new Thickness(2, 4, 2, 8) });
        foreach (var lesson in upcoming) _list.Children.Add(Card(lesson));

        if (history.Count > 0)
        {
            _list.Children.Add(Theme.SectionLabel("שיעורים שהתקיימו"));
            foreach (var lesson in history) _list.Children.Add(Card(lesson, past: true));
        }
    }

    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");

    private static View Card(ScheduleEntry lesson, bool past = false)
    {
        DateTime date = DateTime.Parse(lesson.DateString);
        var meta = new List<View>
        {
            Theme.Meta("event", date.ToString("dddd d/M", Hebrew), Theme.CardMeta),
            Theme.Meta("schedule", $"{lesson.DurationMinutes} דקות", Theme.CardMeta)
        };
        if (lesson.IsRecurring) meta.Add(Theme.Meta("repeat", "קבוע", Theme.CardMeta));
        if (lesson.IsOnline) meta.Add(Theme.Meta("videocam", "אונליין", Theme.CardMeta));
        string title = (lesson.KidId != null ? $"{lesson.StudentName} · " : "") + (lesson.Subject ?? "שיעור");
        var card = past
            ? Theme.LessonCard(title, lesson.StartTimeString, meta, Theme.TextFaint, Theme.Surface, Theme.TextMuted)
            : Theme.LessonCard(title, lesson.StartTimeString, meta);
        card.Margin = new Thickness(0, 0, 0, 8);
        return card;
    }
}

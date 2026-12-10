using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Firebase.Database;
using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

public partial class AdminDashboardPage : ContentPage, ITabLeave
{
    private DateTime _currentSelectedDate;

    // היומן מגיע מפונקציית הענן getSchedule (במצב מנהל: כל הפרטים + המפתח של כל רשומה), שבוע בכל פעם.
    private readonly Dictionary<string, List<ScheduleEntry>> _days = new();
    private readonly HashSet<DateTime> _loadedWeeks = new();

    // מצב העברת שיעור: השיעור שמעבירים (null = מצב רגיל). בזמן הזה כל משבצת פנויה היא "העבר לכאן".
    private ScheduleEntry? _moving;

    // מי מחכה לכל יום (רשימת המתנה של תלמידים)
    private readonly Dictionary<string, List<string>> _waitlist = new();

    // החופשות שלי (מגיעות עם היומן) - באנר צהוב בימים האלה
    private readonly Dictionary<string, Vacation> _vacations = new();

    public AdminDashboardPage()
    {
        InitializeComponent();
        // ☰ (תפריט הצד של המורה) מימין, והסרגל ברוחב מלא וצמוד למעלה כמו בשאר המסכים
        TopRow.Add(TeacherMenu.Burger(this), 0, 0);
        if (CalendarHeader.Parent is Border bar)
        {
            bar.Margin = 0;
            bar.StrokeThickness = 0;
            bar.StrokeShape = new Microsoft.Maui.Controls.Shapes.Rectangle();
            bar.Shadow = Theme.BarShadow;
            bar.BackgroundColor = Colors.Transparent;
            bar.Background = Theme.BarBrush;
            CalendarHeader.Padding = 0;
            // שורת החודש כסרגל בפני עצמו, עם אותו רקע וצל כמו הסרגל בשאר המסכים (Theme.FloatingBar);
            // הימים מתחתיו בדיוק באמצע בין הצל לתחתית
            int topIndex = CalendarHeader.Children.IndexOf(TopRow);
            CalendarHeader.Children.Remove(TopRow);
            CalendarHeader.Children.Insert(topIndex, new Border { Background = Theme.BarBrush, StrokeThickness = 0, Padding = 0, Shadow = Theme.BarShadow, Content = TopRow });
            CalendarHeader.Spacing = 0;
            if (CalendarHeader.Children[1] is Grid daysRow) daysRow.Padding = new Thickness(4, 12);
        }
        _currentSelectedDate = IsraelTime.Today;

        UpdateWeekDisplay();
        GenerateDaysBar();
        CalendarSwipe.Attach(this, CalendarHeader, SlotsScroll, Popups, MoveDays);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _ = AppLog.FlushPendingCrash(); // קריסה מההפעלה הקודמת, אם הייתה
        await LoadLessonsFromCloud();
        _watcher.Start(LoadLessonsFromCloud); // שינוי ביומן (גם מטלפון אחר) - המסך מתעדכן לבד
    }

    private readonly ScheduleWatcher _watcher = new();

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _watcher.Stop();
    }

    private static DateTime WeekStart(DateTime date) => date.Date.AddDays(-(int)date.DayOfWeek);

    /// <summary>טוען מחדש את השבוע המוצג.</summary>
    private async Task LoadLessonsFromCloud()
    {
        _days.Clear();
        _loadedWeeks.Clear();
        _vacations.Clear();
        await EnsureWeekLoaded(_currentSelectedDate);
    }

    private async Task EnsureWeekLoaded(DateTime date)
    {
        DateTime weekStart = WeekStart(date);
        if (_loadedWeeks.Contains(weekStart))
        {
            GenerateTimeSlots();
            return;
        }

        GenerateTimeSlots(); // מציג "טוען..." עד שהנתונים מגיעים

        try
        {
            var result = await CloudFunctions.GetSchedule(weekStart, weekStart.AddDays(6));
            foreach (var (dateStr, entries) in result.Days)
            {
                _days[dateStr] = entries;
                _waitlist.Remove(dateStr);
            }
            foreach (var (dateStr, names) in result.WaitlistByDate ?? new()) _waitlist[dateStr] = names;
            foreach (var v in result.Vacations ?? new()) _vacations[v.Id ?? v.From] = v;
            _loadedWeeks.Add(weekStart);
        }
        catch (Exception ex)
        {
            AppLog.Error("AdminDashboard.EnsureWeekLoaded", ex);
            await Popups.ShowAlert("היומן לא נטען", ex is CloudFunctionException ? ex.Message : "בדוק את החיבור ונסה שוב.", "סגירה");
        }

        GenerateTimeSlots();
    }

    private List<ScheduleEntry> EntriesFor(DateTime date) =>
        _days.TryGetValue(date.ToString("yyyy-MM-dd"), out var entries) ? entries : new List<ScheduleEntry>();

    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");

    /// <summary>"דצמבר 2026" בראש היומן.</summary>
    private void UpdateWeekDisplay()
    {
        CurrentMonthLabel.Text = _currentSelectedDate.ToString("MMMM yyyy", Hebrew);
        // "היום" מופיע רק בשבוע אחר (בשבוע הנוכחי היום כבר מסומן בסרגל)
        TodayChip.IsVisible = WeekStart(_currentSelectedDate) != WeekStart(IsraelTime.Today);
    }

    /// <summary>ממסך הבית: מציג את היום של השיעור ופותח את פרטי השיעור.</summary>
    public async Task OpenLesson(ScheduleEntry lesson)
    {
        _currentSelectedDate = DateTime.Parse(lesson.DateString);
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
        await ShowLessonDetails(lesson);
    }

    private async void OnTodayTapped(object? sender, TappedEventArgs e)
    {
        _currentSelectedDate = IsraelTime.Today;
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
    }

    /// <summary>סרגל הימים: אות היום + התאריך. נבחר = כחול כהה, היום = נקודה.</summary>
    private void GenerateDaysBar()
    {
        DaysGrid.Children.Clear();
        string[] days = { "א׳", "ב׳", "ג׳", "ד׳", "ה׳", "ו׳", "ש׳" };
        DateTime weekStart = WeekStart(_currentSelectedDate);
        DateTime today = IsraelTime.Today;

        for (int i = 0; i < 7; i++)
        {
            DateTime date = weekStart.AddDays(i);
            bool selected = date == _currentSelectedDate.Date;
            bool saturday = i == 6;
            Color fg = selected ? Theme.OnPrimary : saturday ? Theme.TextFaint : Theme.ButtonText;

            var stack = new VerticalStackLayout
            {
                Spacing = 0,
                Padding = new Thickness(0, 6, 0, 4),
                Children =
                {
                    new Label { Text = days[i], FontSize = Theme.FontCaption, TextColor = fg, HorizontalTextAlignment = TextAlignment.Center },
                    new Label { Text = date.Day.ToString(), FontSize = 17, TextColor = fg, HorizontalTextAlignment = TextAlignment.Center },
                    // נקודה מתחת להיום (Border ולא BoxView: באנדרואיד BoxView עם פינות מעוגלות מצויר כריבוע שחור)
                    new Border
                    {
                        WidthRequest = 6, HeightRequest = 6, Margin = new Thickness(0, 2, 0, 0),
                        StrokeThickness = 0,
                        StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
                        BackgroundColor = selected ? Theme.OnPrimary : Theme.Primary,
                        Opacity = date == today ? 1 : 0,
                        HorizontalOptions = LayoutOptions.Center
                    }
                }
            };
            var pill = new Border
            {
                BackgroundColor = selected ? Theme.Primary : saturday ? Colors.Transparent : Theme.ButtonBg,
                StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
                Margin = new Thickness(2, 0),
                Content = stack
            };
            int dayIndex = i;
            pill.OnTap(() => OnDayClicked(dayIndex));
            DaysGrid.Add(pill, i, 0);
        }
    }

    private void OnDayClicked(int clickedDayOfWeek)
    {
        int currentDayOfWeek = (int)_currentSelectedDate.DayOfWeek;
        int difference = clickedDayOfWeek - currentDayOfWeek;
        _currentSelectedDate = _currentSelectedDate.AddDays(difference);

        UpdateWeekDisplay();
        GenerateDaysBar();
        GenerateTimeSlots(); // אותו שבוע - כבר טעון
    }

    /// <summary>כפתור לוח השנה שליד שם החודש: בחירת כל יום (גם עבר - כדי לראות שיעורים שהיו).</summary>
    private async void OnPickDateTapped(object? sender, TappedEventArgs e)
    {
        var picked = await DayPickerSheet.Pick(Popups, _currentSelectedDate, _ => true);
        if (picked is not DateTime chosen) return;
        _currentSelectedDate = chosen;
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
    }

    /// <summary>
    /// יומן המורה: ציר שעות מלא (כל משבצת פנויה, וכל שיעור / חסימה ככרטיס בגובה של משך הזמן).
    /// </summary>
    /// <summary>
    /// המשבצת הפנויה הבאה ביומן של המורה: כל חצי שעה עגולה (16:00, 16:30...).
    /// שיעור שמתחיל באמצע (למשל 16:15) עדיין מופיע במקומו, ואחרי שיעור מופיעה השעה הראשונה שבאמת פנויה.
    /// </summary>
    private static TimeSpan NextFreeSlot(TimeSpan current, List<ScheduleEntry> lessons)
    {
        const int Step = 30;
        var next = TimeSpan.FromMinutes((Math.Floor(current.TotalMinutes / Step) + 1) * Step);
        foreach (var l in lessons)
            if (TimeSpan.TryParse(l.StartTimeString, out var s) && s > current && s < next) next = s;
        return next;
    }

    private void GenerateTimeSlots()
    {
        TimeSlotsLayout.Children.Clear();

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Saturday)
        {
            TimeSlotsLayout.Children.Add(new VerticalStackLayout
            {
                Spacing = 8,
                Margin = new Thickness(0, 50, 0, 0),
                Children =
                {
                    Theme.Icon("weekend", Theme.Slate, 40),
                    new Label { Text = "שבת - אין שיעורים היום", FontSize = Theme.FontBody, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center }
                }
            });
            return;
        }

        if (!_loadedWeeks.Contains(WeekStart(_currentSelectedDate)))
        {
            TimeSlotsLayout.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 80, 0, 0) });
            return;
        }

        // שעות היומן לפי ההגדרות (מגיעות מהשרת עם היומן)
        TimeSpan startTime = ScheduleRules.Current.FirstSlot;
        TimeSpan endTime = ScheduleRules.Current.LastSlot(_currentSelectedDate.DayOfWeek);

        var todaysLessons = EntriesFor(_currentSelectedDate);
        string? movingFrom = null;
        if (_moving != null)
        {
            // השיעור שמעבירים לא תופס מקום, כך שאפשר להזיז אותו גם ברבע שעה
            movingFrom = todaysLessons.FirstOrDefault(l => SameLesson(l, _moving))?.StartTimeString;
            todaysLessons = todaysLessons.Where(l => !SameLesson(l, _moving)).ToList();
        }

        if (_vacations.Values.FirstOrDefault(v => v.Covers(_currentSelectedDate)) is Vacation vac)
        {
            string note = string.IsNullOrWhiteSpace(vac.Note) ? "" : $" ({vac.Note})";
            TimeSlotsLayout.Children.Add(Theme.Banner("beach_access",
                $"חופשה {vac.RangeText}{note} - תלמידים לא יכולים לקבוע ביום הזה. (עריכה בהגדרות)",
                Theme.WarningSoft, Theme.Warning));
        }

        if (_waitlist.TryGetValue(_currentSelectedDate.ToString("yyyy-MM-dd"), out var waiting) && waiting.Count > 0)
        {
            TimeSlotsLayout.Children.Add(Theme.Banner("notifications_active",
                $"ממתינים למקום ביום הזה: {string.Join(", ", waiting)}. אם משהו יתפנה הם יקבלו הודעה אוטומטית.",
                Theme.WarningSoft, Theme.Warning));
        }

        // שורת סיכום: התאריך, כמה שיעורים וכמה שעות
        var realLessons = todaysLessons.Where(l => !l.IsBlock && !l.IsHold).ToList();
        double hours = realLessons.Sum(l => l.DurationMinutes) / 60.0;
        var summary = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, Margin = new Thickness(4, 6, 4, 8) };
        summary.Add(new Label { Text = _currentSelectedDate.ToString("dddd, d/M", Hebrew), FontSize = Theme.FontSmall, TextColor = Theme.TextMuted }, 0, 0);
        summary.Add(new Label
        {
            Text = realLessons.Count == 0 ? "אין שיעורים" : $"{(realLessons.Count == 1 ? "שיעור אחד" : $"{realLessons.Count} שיעורים")} · {hours:0.#} שעות",
            FontSize = Theme.FontSmall, TextColor = Theme.TextMuted
        }, 1, 0);
        TimeSlotsLayout.Children.Add(summary);

        // כל היום ברשימה אחת: שורה לכל שיעור / חסימה / שעה פנויה, עם קו דק ביניהן
        var list = new VerticalStackLayout { Spacing = 0 };
        bool isToday = _currentSelectedDate.Date == IsraelTime.Today;
        var now = IsraelTime.Now.TimeOfDay;
        bool nowDrawn = !isToday || now < startTime;

        while (startTime <= endTime)
        {
            string currentSlotTimeStr = startTime.ToString(@"hh\:mm");
            var currentLesson = todaysLessons.FirstOrDefault(l => l.StartTimeString == currentSlotTimeStr);

            // קו אדום של "עכשיו" לפני השורה הראשונה שמתחילה אחרי השעה הנוכחית
            if (!nowDrawn && startTime > now)
            {
                list.Children.Add(NowLine());
                nowDrawn = true;
            }
            else if (list.Children.Count > 0)
            {
                list.Children.Add(new BoxView { HeightRequest = 1, Color = RowLine });
            }

            View row;
            if (currentLesson != null)
            {
                row = currentLesson.IsBlock || currentLesson.IsHold ? BlockRow(currentLesson) : LessonRow(currentLesson);
                var lessonForTap = currentLesson;
                row.OnTap(() => OnLessonTapped(lessonForTap));
                startTime = startTime.Add(TimeSpan.FromMinutes(currentLesson.TotalBlockedMinutes));
            }
            else
            {
                bool isCurrentPlace = currentSlotTimeStr == movingFrom;
                bool moveTarget = _moving != null && !isCurrentPlace;
                row = FreeRow(currentSlotTimeStr, isCurrentPlace ? "כאן השיעור עכשיו" : moveTarget ? "העבר לכאן" : "פנוי", moveTarget);
                string capturedTimeStr = currentSlotTimeStr;
                row.OnTap(() =>
                {
                    if (isCurrentPlace) return;
                    if (_moving != null) OnMoveTargetTapped(capturedTimeStr);
                    else OnFreeSlotTapped(capturedTimeStr);
                });
                startTime = NextFreeSlot(startTime, todaysLessons);
            }
            list.Children.Add(row);
        }

        TimeSlotsLayout.Children.Add(new Border
        {
            BackgroundColor = Theme.Glass,
            Stroke = Theme.GlassStroke,
            Shadow = Theme.CardShadow,
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Content = list
        });
    }

    // ---------------- שורות היומן ----------------

    private static Color RowLine => Theme.Dark ? Color.FromRgba(255, 255, 255, 0.06) : Color.FromArgb("#E8EDF5");
    private static Color LessonBg => Theme.Dark ? Color.FromArgb("#246366F1") : Color.FromArgb("#F0F5FF");
    private static Color OnlineStripe => Theme.Violet;

    private static Grid RowGrid(Color? background = null, double vertical = 10) => new()
    {
        ColumnDefinitions = { new(new GridLength(46)), new(GridLength.Star), new(new GridLength(28)) },
        ColumnSpacing = 10,
        Padding = new Thickness(12, vertical),
        BackgroundColor = background ?? Colors.Transparent
    };

    private static Label TimeLabel(string text, Color color) =>
        new() { Text = text, FontSize = Theme.FontCaption, TextColor = color, VerticalOptions = LayoutOptions.Start };

    /// <summary>שעה פנויה: "פנוי" באפור ו-+ בכחול (במצב העברה: "העבר לכאן").</summary>
    private static View FreeRow(string time, string text, bool moveTarget)
    {
        var row = RowGrid(moveTarget ? Theme.ButtonBg : null, 11);
        Color fg = moveTarget ? Theme.ButtonText : Theme.TextFaint;
        row.Add(TimeLabel(time, fg).Also(l => l.VerticalOptions = LayoutOptions.Center), 0, 0);
        row.Add(new Label { Text = text, FontSize = Theme.FontSmall, TextColor = fg, VerticalOptions = LayoutOptions.Center }, 1, 0);
        if (text != "כאן השיעור עכשיו") row.Add(Theme.Icon(moveTarget ? "south_west" : "add", Theme.Primary, 20), 2, 0);
        return row;
    }

    /// <summary>שיעור: שעת התחלה וסיום, פס צבע (כחול פרונטלי, ירוק אונליין), השם ומתחתיו המקצוע והפרטים.</summary>
    private static View LessonRow(ScheduleEntry l)
    {
        var start = TimeSpan.Parse(l.StartTimeString);
        var row = RowGrid(LessonBg, 11);
        row.MinimumHeightRequest = Math.Max(58, l.DurationMinutes / 60.0 * 58);

        row.Add(new VerticalStackLayout
        {
            Spacing = 2,
            Children = { TimeLabel(l.StartTimeString, Theme.Text), TimeLabel(start.Add(TimeSpan.FromMinutes(l.DurationMinutes)).ToString(@"hh\:mm"), Theme.TextFaint) }
        }, 0, 0);

        var details = new List<string>();
        if (l.Pending) details.Add(l.MoveFrom != null ? $"העברה מ-{l.MoveFrom} · ממתין לאישור שלך" : "ממתין לאישור שלך");
        if (!string.IsNullOrWhiteSpace(l.Subject)) details.Add(l.Subject!);
        details.Add(l.IsOnline ? "אונליין" : "פרונטלי");
        if (l.IsRecurring) details.Add("קבוע");
        if (l.FileCount > 0) details.Add(l.FileCount == 1 ? "קובץ מצורף" : $"{l.FileCount} קבצים");

        var content = new Grid { ColumnDefinitions = { new(new GridLength(3)), new(GridLength.Star) }, ColumnSpacing = 10 };
        content.Add(new BoxView { Color = l.Pending ? Theme.Warning : l.IsOnline ? OnlineStripe : Theme.Primary, CornerRadius = 2 }, 0, 0);
        content.Add(new VerticalStackLayout
        {
            Spacing = 2,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = string.IsNullOrWhiteSpace(l.StudentName) ? "תלמיד/ה" : l.StudentName, FontSize = 15, TextColor = Theme.Text, LineBreakMode = LineBreakMode.TailTruncation },
                new Label { Text = string.Join(" · ", details), FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, LineBreakMode = LineBreakMode.WordWrap }
            }
        }, 1, 0);
        row.Add(content, 1, 0);
        row.Add(Theme.Icon(l.IsOnline ? "videocam" : "chevron_left", l.IsOnline ? OnlineStripe : Theme.TextFaint, 20), 2, 0);
        return row;
    }

    /// <summary>זמן חסום: אפור עם מנעול.</summary>
    private static View BlockRow(ScheduleEntry l)
    {
        var row = RowGrid(Theme.TakenBg, 11);
        row.Add(TimeLabel(l.StartTimeString, Theme.TextMuted).Also(x => x.VerticalOptions = LayoutOptions.Center), 0, 0);
        string text = l.IsHold ? $"שמור ל{l.StudentName} עד {l.HoldUntil} (רשימת המתנה)"
            : (l.Kind == "recurringBlock" ? "חסימה קבועה" : "חסום") + (string.IsNullOrEmpty(l.EndTime) ? "" : $" עד {l.EndTime}");
        row.Add(new Label { Text = text, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, VerticalOptions = LayoutOptions.Center }, 1, 0);
        row.Add(Theme.Icon(l.IsHold ? "hourglass_top" : l.Kind == "recurringBlock" ? "repeat" : "lock", Theme.TextFaint, 18), 2, 0);
        return row;
    }

    /// <summary>הקו האדום של "עכשיו" (רק ביום הנוכחי).</summary>
    private static View NowLine()
    {
        var g = new Grid { HeightRequest = 9, InputTransparent = true };
        g.Add(new BoxView { HeightRequest = 2, Color = Theme.Danger, VerticalOptions = LayoutOptions.Center });
        g.Add(new Border
        {
            WidthRequest = 9, HeightRequest = 9, StrokeThickness = 0, BackgroundColor = Theme.Danger,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
            HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center, Margin = new Thickness(52, 0, 0, 0)
        });
        return g;
    }

    // ==========================================
    // יצירה: שיעור / שיעור קבוע / חסימה
    // כל הבדיקות (חפיפה, שישי וכו') נעשות בשרת ע"י adminCreate.
    // ==========================================

    private const string ActLesson = "📅 קבע שיעור רגיל";
    private const string ActRecurring = "🔁 קבע שיעור קבוע";
    private const string ActBlockOnce = "⛔ חסימה חד-פעמית";
    private const string ActBlockRecurring = "🔁 חסימה קבועה (כל שבוע)";

    private async void OnFreeSlotTapped(string slotTimeStr)
    {
        string? action = await Popups.ShowActionSheet(
            $"פעולה לשעה {slotTimeStr}:", "ביטול", null,
            ActLesson, ActRecurring, ActBlockOnce, ActBlockRecurring);
        if (string.IsNullOrEmpty(action)) return;

        DateTime targetDate = _currentSelectedDate.Date;

        try
        {
            if (action == ActBlockOnce || action == ActBlockRecurring)
            {
                bool recurring = action == ActBlockRecurring;
                string message = recurring
                    ? $"הגדרת חסימה קבועה לכל יום {targetDate:dddd} החל מ-{slotTimeStr}\nעד איזו שעה? (לדוגמה 18:30)"
                    : $"החל מ-{slotTimeStr}\nעד איזו שעה ברצונך לחסום? (לדוגמה 18:30)";

                string? endInput = await Popups.ShowPrompt(recurring ? "חסימה קבועה" : "חסימת שעות", message, "אישור", "ביטול");
                if (string.IsNullOrWhiteSpace(endInput)) return;

                if (!TimeSpan.TryParse(endInput.Trim(), out TimeSpan endTime))
                {
                    await Popups.ShowAlert("שעת הסיום לא תקינה", "כתוב אותה כך: 18:30", "הבנתי");
                    return;
                }

                using (Popups.Busy("חוסם את השעות..."))
                {
                    await CloudFunctions.AdminCreate(recurring ? "recurringBlock" : "block", targetDate, slotTimeStr,
                                                     endTime: endTime.ToString(@"hh\:mm"));
                    await LoadLessonsFromCloud();
                }
            }
            else
            {
                bool recurring = action == ActRecurring;
                // משך ומקצוע בחלון אחד (כמו אצל התלמיד), ואז בחירת התלמיד
                int duration = 60;
                string subject = StudentCalendarPage.Subjects[0];
                var form = new VerticalStackLayout { Spacing = 2 };
                form.Children.Add(new Label
                {
                    Text = $"{targetDate.ToString("dddd d/M", Hebrew)} · {slotTimeStr}{(recurring ? " · כל שבוע" : "")}",
                    FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 6)
                });
                form.Children.Add(StudentCalendarPage.Centered(Theme.SectionLabel("משך")));
                form.Children.Add(StudentCalendarPage.ChoiceRow(new[] { ("שעה", 60), ("שעה וחצי", 90), ("שעתיים", 120) }, () => duration, v => duration = v));
                form.Children.Add(StudentCalendarPage.Centered(Theme.SectionLabel("מקצוע")));
                form.Children.Add(StudentCalendarPage.ChoiceRow(StudentCalendarPage.Subjects.Select(s => (s, s)), () => subject, v => subject = v));
                const string next = "המשך לבחירת תלמיד";
                string? go = await Popups.ShowDetailsSheet(recurring ? "שיעור קבוע" : "קביעת שיעור", form, "ביטול", new PopupAction(next, Theme.Primary, Colors.White));
                if (go != next) return;

                var picked = await PickStudent();
                if (picked == null) return;

                using (Popups.Busy("קובע את השיעור..."))
                {
                    await CloudFunctions.AdminCreate(recurring ? "recurringLesson" : "lesson", targetDate, slotTimeStr,
                                                     duration: duration, subject: subject,
                                                     studentUid: picked.Value.Uid, kidId: picked.Value.KidId);
                    await LoadLessonsFromCloud();
                }
            }
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("השעה לא עודכנה", ex.Message, "סגירה");
            return;
        }
        catch (Exception ex)
        {
            AppLog.Error("AdminDashboard.OnFreeSlotTapped", ex);
            await Popups.ShowAlert("השעה לא עודכנה", "נסה שוב.", "סגירה");
            return;
        }
    }

    /// <summary>
    /// בחירת תלמיד מהרשימה. מחזיר את ה-UID של החשבון (ובחשבון משפחתי גם איזה ילד), או null אם בוטל.
    /// בחשבון משפחתי כל ילד מופיע בנפרד: "נועה (רינה)". אם יש שני תלמידים עם אותו שם, מוצג גם האימייל.
    /// </summary>
    private async Task<(string Uid, string? KidId)?> PickStudent()
    {
        var students = (await FirebaseService.Db.Child("Students").OnceAsync<StudentModel>())
            .Where(s => s.Object != null && !string.IsNullOrEmpty(s.Object.FullName))
            .OrderBy(s => s.Object.FullName)
            .ToList();

        if (students.Count == 0)
        {
            await Popups.ShowAlert("אין תלמידים", "עדיין לא נרשמו תלמידים.", "הבנתי");
            return null;
        }

        // כל אפשרות: (שם להצגה, uid, kidId)
        var options = new List<(string Name, string Uid, string? KidId, string Email)>();
        foreach (var s in students)
        {
            var kids = s.Object.KidList;
            if (kids.Count > 0)
            {
                foreach (var (kidId, kid) in kids) options.Add(($"{kid.FullName} ({s.Object.FullName})", s.Key, kidId, s.Object.Email));
            }
            else if (!s.Object.IsParent)
            {
                options.Add((s.Object.FullName, s.Key, null, s.Object.Email));
            }
        }
        options = options.OrderBy(o => o.Name).ToList();

        var duplicateNames = options.GroupBy(o => o.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var labelToChoice = new Dictionary<string, (string Uid, string? KidId)>();
        foreach (var o in options)
        {
            string label = duplicateNames.Contains(o.Name) ? $"{o.Name} ({o.Email})" : o.Name;
            labelToChoice.TryAdd(label, (o.Uid, o.KidId));
        }

        string? choice = await Popups.ShowActionSheet("בחר תלמיד:", "ביטול", null, labelToChoice.Keys.ToArray());
        return choice != null && labelToChoice.TryGetValue(choice, out var picked) ? picked : null;
    }

    // ==========================================
    // פעולות על פריט קיים - לפי המפתח שהשרת החזיר (Id)
    // ==========================================

/// <summary>בקשה של תלמיד לשיעור היום: אישור או דחייה. התלמיד מקבל הודעה בכל מקרה.</summary>
    private async Task HandlePendingTapped(ScheduleEntry lesson)
    {
        const string approve = "אישור השיעור", decline = "דחייה";
        string end = TimeSpan.Parse(lesson.StartTimeString).Add(TimeSpan.FromMinutes(lesson.DurationMinutes)).ToString(@"hh\:mm");
        string text = (lesson.MoveFrom != null
                          ? $"{lesson.StudentName} מבקש/ת להעביר את השיעור מ-{lesson.MoveFrom} להיום {lesson.StartTimeString}-{end}"
                          : $"{lesson.StudentName} מבקש/ת שיעור היום {lesson.StartTimeString}-{end}") +
                      (string.IsNullOrWhiteSpace(lesson.Subject) ? "" : $" ב{lesson.Subject}") + (lesson.IsOnline ? " (אונליין)" : "") + "." +
                      (string.IsNullOrWhiteSpace(lesson.StudentNotes) ? "" : $"\nהערה: {lesson.StudentNotes}");
        var details = new Label { Text = text, FontSize = 15, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(8, 0) };
        string? action = await Popups.ShowDetailsSheet(lesson.MoveFrom != null ? "בקשה להעביר שיעור להיום" : "בקשה לשיעור היום", details, "סגירה",
            new PopupAction(approve, Theme.Primary, Theme.OnPrimary, "check"),
            new PopupAction(decline, Theme.DangerSoft, Theme.Danger, "close"));
        if (action != approve && action != decline) return;
        if (action == decline && !await Popups.ShowConfirm("דחיית הבקשה", $"לבטל את הבקשה של {lesson.StudentName}?\nהתלמיד יקבל הודעה.", "כן, בטל", "חזור")) return;
        try
        {
            using (Popups.Busy(action == approve ? "מאשר..." : "מבטל את הבקשה..."))
            {
                await CloudFunctions.AdminRespondPending(lesson.Id!, action == approve);
                await LoadLessonsFromCloud();
            }
            PopupHost.Toast(action == approve ? "השיעור אושר" : "הבקשה בוטלה");
        }
        catch (CloudFunctionException ex)
        {
            await LoadLessonsFromCloud();
            await Popups.ShowAlert("לא הצלחנו", ex.Message, "סגירה");
        }
    }

    private async void OnLessonTapped(ScheduleEntry lesson)
    {
        try
        {
            switch (lesson.Kind)
            {
                case "recurring":
                    await HandleRecurringLessonTapped(lesson);
                    break;
                case "recurringBlock":
                    if (await Popups.ShowConfirm("ביטול חסימה קבועה", "לבטל את החסימה מהשבוע הזה והלאה?", "כן, בטל", "חזור"))
                    {
                        using (Popups.Busy("מבטל את החסימה..."))
                        {
                            await CloudFunctions.AdminStopRecurring("recurringBlock", lesson.Id!, _currentSelectedDate.Date);
                            await LoadLessonsFromCloud();
                        }
                    }
                    break;
                case "hold":
                    await Popups.ShowAlert("שעה שמורה", $"השעה התפנתה, ו{lesson.StudentName} קיבל/ה הודעה כי נרשם/ה ראשון/ה לרשימת ההמתנה. היא שמורה לו/ה עד {lesson.HoldUntil}, ואם לא יקבע/תקבע - היא עוברת לבא בתור.", "הבנתי");
                    break;
                case "block":
                    if (await Popups.ShowConfirm("שחרור חסימה", "לפנות את השעה הזו?", "כן, שחרר", "ביטול"))
                    {
                        using (Popups.Busy("משחרר את המשבצת..."))
                        {
                            await FirebaseService.Db.Child("Lessons").Child(lesson.Id!).DeleteAsync();
                            await LoadLessonsFromCloud();
                        }
                    }
                    break;
                default:
                    if (lesson.Pending) await HandlePendingTapped(lesson);
                    else await HandleLessonTapped(lesson);
                    break;
            }
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("השינוי לא נשמר", ex.Message, "סגירה");
            await LoadLessonsFromCloud();
        }
        catch (Exception ex)
        {
            AppLog.Error("AdminDashboard.OnLessonTapped", ex);
            await Popups.ShowAlert("השינוי לא נשמר", "נסה שוב.", "סגירה");
        }
    }

    private async Task HandleRecurringLessonTapped(ScheduleEntry lesson)
    {
        const string stop = "🛑 הפסק שיעור קבוע מכאן והלאה";
        const string details = "ℹ️ צפה בפרטים";
        const string cancelWeek = "❌ בטל שיעור רק לשבוע זה";

        var actions = new List<string> { details, cancelWeek };
        AddLessonActions(lesson, actions);
        string? action = await Popups.ShowActionSheet($"שיעור קבוע: {lesson.StudentName}", "סגירה", stop, actions.ToArray());
        if (await HandleLessonAction(lesson, action)) return;

        if (action == cancelWeek)
        {
            if (await Popups.ShowConfirm("ביטול לשבוע זה", $"לבטל את השיעור של {lesson.StudentName} ב-{lesson.StartTimeString} רק לשבוע הזה?\nהתלמיד יקבל התראה ומייל.", "כן, בטל", "חזור"))
            {
                using (Popups.Busy("מבטל את השיעור..."))
                {
                    await CloudFunctions.CancelLesson(lesson);
                    await LoadLessonsFromCloud();
                }
            }
        }
        else if (action == stop)
        {
            if (await Popups.ShowConfirm("הפסקת שיעור קבוע", "השיעור יבוטל מהשבוע הזה והלאה. שיעורים שכבר התקיימו נשמרים.\nהתלמיד יקבל התראה ומייל.", "כן, הפסק", "חזור"))
            {
                using (Popups.Busy("מפסיק את השיעור הקבוע..."))
                {
                    await CloudFunctions.AdminStopRecurring("recurring", lesson.Id!, _currentSelectedDate.Date);
                    await LoadLessonsFromCloud();
                }
            }
        }
        else if (action == details)
        {
            await ShowLessonDetails(lesson);
        }
    }

    private async Task HandleLessonTapped(ScheduleEntry lesson)
    {
        const string delete = "מחק שיעור";
        const string details = "ℹ️ צפה בפרטים מלאים";

        var actions = new List<string> { details };
        AddLessonActions(lesson, actions);
        string? action = await Popups.ShowActionSheet($"שיעור עם {lesson.StudentName} ({lesson.StartTimeString})", "סגירה", delete, actions.ToArray());
        if (await HandleLessonAction(lesson, action)) return;

        if (action == details)
        {
            await ShowLessonDetails(lesson);
        }
        else if (action == delete)
        {
            if (await Popups.ShowConfirm("ביטול שיעור", $"לבטל את השיעור של {lesson.StudentName}?\nהתלמיד יקבל התראה ומייל.", "כן, בטל", "ביטול"))
            {
                using (Popups.Busy("מבטל את השיעור..."))
                {
                    await CloudFunctions.CancelLesson(lesson);
                    await LoadLessonsFromCloud();
                }
            }
        }
    }

    /// <summary>
    /// פרטי השיעור והתלמיד (מגיעים מהשרת יחד עם היומן), כולל הכתובת - עם כפתור ניווט ב-Waze.
    /// </summary>
    private async Task ShowLessonDetails(ScheduleEntry lesson)
    {
        string Or(string? value, string fallback = "לא צוין") => string.IsNullOrWhiteSpace(value) ? fallback : value;

        // ---- כותרת: שם התלמיד + תגיות (שעה, משך, מקצוע, קבוע, אונליין) ----
        var start = TimeSpan.Parse(lesson.StartTimeString);
        string range = $"{lesson.StartTimeString}–{start.Add(TimeSpan.FromMinutes(lesson.DurationMinutes)):hh\\:mm}";
        string length = lesson.DurationMinutes switch { 60 => "שעה", 90 => "שעה וחצי", 120 => "שעתיים", var m => $"{m} דקות" };

        // (לא FlexLayout - בתוך גיליון הוא תופס גובה מיותר ומשאיר שטח ריק למטה)
        var tags = new VerticalStackLayout { Spacing = 0 };
        tags.Children.Add(new HorizontalStackLayout { HorizontalOptions = LayoutOptions.Center, Children = { Tag("schedule", range), Tag("timer", length), Tag("menu_book", lesson.Subject) } });
        var extra = new HorizontalStackLayout { HorizontalOptions = LayoutOptions.Center };
        if (lesson.IsRecurring) extra.Children.Add(Tag("repeat", "שיעור קבוע"));
        if (lesson.IsOnline) extra.Children.Add(Tag("videocam", "אונליין"));
        if (extra.Children.Count > 0) tags.Children.Add(extra);

        var details = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                new Label { Text = lesson.StudentName, FontSize = 22, FontAttributes = FontAttributes.None, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center },
                tags
            }
        };

        // ---- השיעור ----
        var lessonRows = new List<View>
        {
            InfoRow("sticky_note_2", "הערה", Or(lesson.StudentNotes, "אין הערות"))
        };
        if (lesson.FileCount > 0)
        {
            var filesRow = (VerticalStackLayout)InfoRow("attach_file", lesson.FileCount == 1 ? "קובץ" : $"{lesson.FileCount} קבצים", "");
            filesRow.Children.RemoveAt(1); // בלי שורת טקסט - התוויות במקומה
            filesRow.Spacing = 6;
            filesRow.Children.Add(Theme.FileChips(lesson.Files!, f => _ = OpenFile(f)));
            lessonRows.Add(filesRow);
        }
        if (lesson.IsOnline)
        {
            if (string.IsNullOrWhiteSpace(lesson.OnlineLink)) lessonRows.Add(InfoRow("link", "קישור", Or(lesson.OnlineLink)));
            else
            {
                var linkRow = (VerticalStackLayout)InfoRow("link", "קישור לשיעור", "");
                linkRow.Children.RemoveAt(1);
                linkRow.Spacing = 6;
                linkRow.Children.Add(LinkCard(lesson.OnlineLink!));
                lessonRows.Add(linkRow);
            }
        }
        details.Children.Add(InfoCard("השיעור", lessonRows));

        // ---- התלמיד ----
        var studentRows = new List<View>();
        if (lesson.ParentName != null) studentRows.Add(InfoRow("family_restroom", "הורה", lesson.ParentName));
        studentRows.Add(InfoRow("call", "טלפון", Or(lesson.StudentPhone)));
        studentRows.Add(InfoRow("location_on", "כתובת", Or(lesson.StudentAddress)));
        studentRows.Add(InfoRow("school", "כיתה", Or(lesson.Grade)));
        studentRows.Add(InfoRow("functions", "יחידות", Or(lesson.Units)));
        details.Children.Add(InfoCard("התלמיד", studentRows));

        const string waze = "Waze";
        const string call = "התקשר";
        const string whatsapp = "WhatsApp";

        var buttons = new List<PopupAction>();
        const string openLink = "קישור";
        if (lesson.IsOnline && !string.IsNullOrWhiteSpace(lesson.OnlineLink)) buttons.Add(new PopupAction(openLink, Theme.Primary, Icon: "videocam", Tile: true));
        else if (!string.IsNullOrWhiteSpace(lesson.StudentAddress)) buttons.Add(new PopupAction(waze, Color.FromArgb("#0284C7"), Icon: "navigation", Tile: true));
        if (!string.IsNullOrWhiteSpace(lesson.StudentPhone))
        {
            buttons.Add(new PopupAction(call, Theme.Primary, Icon: "call", Tile: true));
            buttons.Add(new PopupAction(whatsapp, Color.FromArgb("#15803D"), Icon: "chat", Tile: true));
        }

        string? choice = await Popups.ShowDetailsSheet("", details, "סגירה", buttons.ToArray());
        try
        {
            switch (choice)
            {
                case openLink:
                    await Launcher.OpenAsync(new Uri(lesson.OnlineLink!));
                    break;
                case waze:
                    await Launcher.OpenAsync($"https://waze.com/ul?q={Uri.EscapeDataString(lesson.StudentAddress!)}&navigate=yes");
                    break;
                case call:
                    PhoneDialer.Open(lesson.StudentPhone!);
                    break;
                case whatsapp:
                    string digits = new string(lesson.StudentPhone!.Where(char.IsDigit).ToArray());
                    if (digits.StartsWith("0")) digits = "972" + digits[1..];
                    await Launcher.OpenAsync($"https://wa.me/{digits}");
                    break;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error($"ShowLessonDetails/{choice}", ex);
            await Popups.ShowAlert(choice == call ? "אין חיוג מהמכשיר הזה" : "לא נפתח", choice == call ? $"הטלפון: {lesson.StudentPhone}" : "נסה שוב.", "סגירה");
        }
    }

    /// <summary>תגית קטנה בכחול בהיר: אייקון + טקסט.</summary>
    private static View Tag(string icon, string text) => new Border
    {
        BackgroundColor = Theme.PrimarySoft,
        StrokeThickness = 0,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
        Padding = new Thickness(9, 4),
        Margin = new Thickness(3, 0, 3, 6),
        Content = new HorizontalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Icon(icon, Theme.Primary, 15),
                new Label { Text = text, FontSize = Theme.FontCaption, TextColor = Theme.PrimaryText, VerticalOptions = LayoutOptions.Center }
            }
        }
    };

    /// <summary>שורת פרט: אייקון, שם הפרט באפור, והערך.</summary>
    private static View InfoRow(string icon, string label, string value)
    {
        // ממורכז: שם הפרט (עם אייקון) קטן ואפור למעלה, הערך מתחתיו
        return new VerticalStackLayout
        {
            Spacing = 2,
            Padding = new Thickness(0, 8),
            Children =
            {
                new HorizontalStackLayout
                {
                    Spacing = 4,
                    HorizontalOptions = LayoutOptions.Center,
                    Children =
                    {
                        Theme.Icon(icon, Theme.Slate, 16),
                        new Label { Text = label, FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, VerticalOptions = LayoutOptions.Center }
                    }
                },
                new Label { Text = value, FontSize = Theme.FontBody, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.WordWrap }
            }
        };
    }

    private static Label CenteredLabel(Label label)
    {
        label.HorizontalTextAlignment = TextAlignment.Center;
        return label;
    }

    /// <summary>קבוצת פרטים בכרטיס עם כותרת קטנה וקווים דקים בין השורות.</summary>
    private static View InfoCard(string title, List<View> rows)
    {
        var stack = new VerticalStackLayout { Spacing = 0 };
        for (int i = 0; i < rows.Count; i++)
        {
            if (i > 0) stack.Children.Add(new BoxView { HeightRequest = 1, Color = Theme.Line });
            stack.Children.Add(rows[i]);
        }
        return new VerticalStackLayout
        {
            Spacing = 0,
            Children = { CenteredLabel(Theme.SectionLabel(title)), Theme.Card(stack, new Thickness(12, 2)) }
        };
    }

    // ==========================================
    // פעולות משותפות לשיעור רגיל ולשיעור קבוע: העברה (לפני השיעור), סיכום ותשלום (אחרי שהתחיל)
    // ==========================================

    private const string MoveAction = "🔀 העבר לזמן אחר";
    private const string NoteAction = "📝 סיכום ושיעורי בית";

    private static string FilesAction(ScheduleEntry lesson) => $"📎 קבצים מהתלמיד ({lesson.FileCount})";

    private const string OpenLinkAction = "💻 פתח את הקישור לשיעור";
    private const string ToOnlineAction = "💻 הפוך לשיעור אונליין";
    private const string ToHomeAction = "🏠 הפוך לשיעור פרונטלי";

    private static void AddLessonActions(ScheduleEntry lesson, List<string> actions)
    {
        if (lesson.FileCount > 0) actions.Insert(0, FilesAction(lesson));
        if (lesson.IsOnline && !string.IsNullOrEmpty(lesson.OnlineLink)) actions.Insert(0, OpenLinkAction);
        // שיעור קבוע: משנה את כל הסדרה, לכן מותר גם אחרי שהשבוע הזה התחיל
        if (!HasStarted(lesson) || lesson.IsRecurring) actions.Add(lesson.IsOnline ? ToHomeAction : ToOnlineAction);
        if (HasStarted(lesson))
        {
            actions.Add(NoteAction);
            actions.Add(PaymentAction);
        }
        else
        {
            actions.Insert(0, MoveAction);
        }
    }

    /// <returns>true אם הפעולה טופלה כאן.</returns>
    private async Task<bool> HandleLessonAction(ScheduleEntry lesson, string? action)
    {
        switch (action)
        {
            case PaymentAction:
                await ShowPaymentActions(lesson);
                return true;
            case NoteAction:
                await Navigation.PushAsync(new LessonNoteEditorPage(lesson));
                return true;
            case MoveAction:
                StartMove(lesson);
                return true;
            case OpenLinkAction:
                await OpenLink(lesson.OnlineLink!);
                return true;
            case ToOnlineAction:
            case ToHomeAction:
                await SwitchOnline(lesson, action == ToOnlineAction);
                return true;
            case not null when lesson.FileCount > 0 && action == FilesAction(lesson):
                await Navigation.PushAsync(new LessonAttachmentsPage(lesson, editable: false, $"{lesson.StudentName} · {lesson.Subject}"));
                return true;
            default:
                return false;
        }
    }

    /// <summary>הקישור לשיעור ככרטיס קטן: "Google Meet" (או שם האתר) במקום הכתובת המלאה. לחיצה פותחת.</summary>
    private View LinkCard(string link)
    {
        string host = Uri.TryCreate(link, UriKind.Absolute, out var uri) ? uri.Host.Replace("www.", "") : link;
        string name = host switch
        {
            var h when h.Contains("meet.google") => "Google Meet",
            var h when h.Contains("zoom.") => "Zoom",
            var h when h.Contains("teams.") => "Microsoft Teams",
            _ => host
        };
        var card = new Border
        {
            BackgroundColor = Theme.PrimarySoft,
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(10, 7, 12, 7),
            HorizontalOptions = LayoutOptions.Center,
            Content = new HorizontalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    Theme.Icon("videocam", Theme.Primary, 18),
                    new Label { Text = name, FontSize = Theme.FontCaption, TextColor = Theme.PrimaryText, MaximumWidthRequest = 220, LineBreakMode = LineBreakMode.TailTruncation, MaxLines = 1, VerticalOptions = LayoutOptions.Center },
                    Theme.Icon("open_in_new", Theme.Primary, 15)
                }
            }
        };
        card.OnTap(() => _ = OpenLink(link));
        return card;
    }

    private async Task OpenFile(LessonFile file)
    {
        if (string.IsNullOrEmpty(file.Url)) return;
        try
        {
            await Launcher.OpenAsync(new Uri(file.Url));
        }
        catch (Exception ex)
        {
            AppLog.Error("AdminDashboard.OpenFile", ex);
            await Popups.ShowAlert("הקובץ לא נפתח", "נסה שוב.", "סגירה");
        }
    }

    private async Task OpenLink(string link)
    {
        try
        {
            await Launcher.OpenAsync(new Uri(link));
        }
        catch (Exception ex)
        {
            AppLog.Error("AdminDashboard.OpenLink", ex);
            await Popups.ShowAlert("הקישור לא נפתח", $"הקישור:\n{link}", "סגירה");
        }
    }

    /// <summary>אונליין / פרונטלי. לאונליין אפשר לכתוב קישור מיוחד לשיעור (ריק = הקישור הקבוע מההגדרות).</summary>
    private async Task SwitchOnline(ScheduleEntry lesson, bool online)
    {
        string scope = lesson.IsRecurring ? "\n(שיעור קבוע: השינוי חל על כל השבועות)" : "";
        string? link = null;
        if (online)
        {
            string hint = ScheduleRules.Current.OnlineEnabled
                ? "השאר ריק כדי להשתמש בקישור הקבוע מההגדרות, או הדבק קישור מיוחד לשיעור הזה."
                : "עדיין אין קישור קבוע בהגדרות - הדבק קישור גוגל מיט לשיעור.";
            link = await Popups.ShowPrompt("שיעור אונליין", hint + scope, "שמירה", "ביטול", "", Keyboard.Url);
            if (link == null) return;
        }
        else if (!await Popups.ShowConfirm("שיעור פרונטלי", $"להפוך את השיעור של {lesson.StudentName} לפרונטלי?{scope}", "כן", "ביטול"))
        {
            return;
        }

        using (Popups.Busy("מעדכן את השיעור..."))
        {
            await CloudFunctions.SetLessonOnline(lesson, online, string.IsNullOrWhiteSpace(link) ? null : link.Trim());
            await LoadLessonsFromCloud();
        }
        await Popups.ShowAlert("עודכן", $"השיעור עכשיו {(online ? "אונליין" : "פרונטלי")}. התלמיד קיבל הודעה.", "סגירה");
    }

    // ==========================================
    // העברת שיעור: בוחרים "העבר לזמן אחר", ואז משבצת פנויה (אפשר לעבור בין ימים ושבועות).
    // שיעור קבוע זז רק לשבוע הזה. השרת (moveLesson) בודק חפיפה ומודיע לתלמיד.
    // ==========================================

    private static bool SameLesson(ScheduleEntry a, ScheduleEntry b) =>
        a.Kind == b.Kind && a.Id == b.Id && a.DateString == b.DateString && a.StartTimeString == b.StartTimeString;

    private void StartMove(ScheduleEntry lesson)
    {
        _moving = lesson;
        string recurring = lesson.IsRecurring ? " (רק לשבוע הזה)" : "";
        MoveBannerLabel.Text = $"בחר זמן חדש לשיעור של {lesson.StudentName}{recurring} מ-{DateTime.Parse(lesson.DateString):dd/MM} {lesson.StartTimeString}.";
        MoveBanner.IsVisible = true;
        GenerateTimeSlots();
    }

    public void OnTabLeft() { if (_moving != null) OnCancelMoveClicked(null, EventArgs.Empty); }

    private void OnCancelMoveClicked(object? sender, EventArgs e)
    {
        _moving = null;
        MoveBanner.IsVisible = false;
        GenerateTimeSlots();
    }

    private async void OnMoveTargetTapped(string slotTimeStr)
    {
        var lesson = _moving;
        if (lesson == null) return;
        DateTime targetDate = _currentSelectedDate.Date;

        if (!await Popups.ShowConfirm("העברת שיעור",
                $"להעביר את השיעור של {lesson.StudentName}\nמ-{DateTime.Parse(lesson.DateString):dd/MM} בשעה {lesson.StartTimeString}\nל-{targetDate:dd/MM} בשעה {slotTimeStr}?\nהתלמיד יקבל התראה ומייל.",
                "כן, העבר", "לא"))
            return;

        using (Popups.Busy("מעביר את השיעור..."))
        {
            try
            {
                await CloudFunctions.MoveLesson(lesson, targetDate, slotTimeStr);
            }
            catch (CloudFunctionException ex)
            {
                await Popups.ShowAlert("השיעור לא הועבר", ex.Message, "סגירה");
                return;
            }
            catch (Exception ex)
            {
                AppLog.Error("AdminDashboard.Move", ex);
                await Popups.ShowAlert("השיעור לא הועבר", "נסה שוב.", "סגירה");
                return;
            }

            _moving = null;
            MoveBanner.IsVisible = false;
            await LoadLessonsFromCloud();
        }
    }

    // ==========================================
    // תשלום וקבלה לשיעור שהתקיים (קיצור דרך; הרשימה המלאה בעמוד התשלומים)
    // ==========================================

    private const string PaymentAction = "💰 תשלום וקבלה";

    private static bool HasStarted(ScheduleEntry lesson) =>
        DateTime.Parse(lesson.DateString).Add(TimeSpan.Parse(lesson.StartTimeString)) <= IsraelTime.Now;

    private class PaymentRecord
    {
        public bool Paid { get; set; }
        public bool Receipt { get; set; }
    }

    private async Task ShowPaymentActions(ScheduleEntry lesson)
    {
        // אותו מפתח כמו בשרת (functions/payments.js: paymentKey)
        string key = $"{lesson.DateString}_{lesson.Kind}_{lesson.Id}";
        var node = FirebaseService.Db.Child("Payments").Child(key);
        var record = await node.OnceSingleAsync<PaymentRecord>() ?? new PaymentRecord();

        string paid = record.Paid ? "↩️ סמן כלא שולם" : "✅ סמן כשולם";
        string receipt = record.Receipt ? "❌ סמן שלא הוצאה קבלה" : "🧾 סמן שהוצאתי קבלה";
        string status = $"{(record.Paid ? "שולם" : "לא שולם")} · {(record.Receipt ? "הוצאה קבלה" : "בלי קבלה")}";

        string? choice = await Popups.ShowActionSheet($"{lesson.StudentName} {DateTime.Parse(lesson.DateString):dd/MM}\n{status}", "סגירה", null, paid, receipt);
        if (choice == null) return;
        using var busy = Popups.Busy("שומר...");
        if (choice == paid)
        {
            if (record.Paid)
            {
                await node.PatchAsync(new Dictionary<string, object> { ["Paid"] = false });
                await node.Child("PaidDate").DeleteAsync();
            }
            else
            {
                await node.PatchAsync(new Dictionary<string, object> { ["Paid"] = true, ["PaidDate"] = IsraelTime.Today.ToString("yyyy-MM-dd") });
            }
        }
        else if (choice == receipt)
        {
            await node.PatchAsync(new Dictionary<string, object> { ["Receipt"] = !record.Receipt });
        }
    }

    private async void OnPreviousWeekClicked(object? sender, EventArgs e)
    {
        _currentSelectedDate = _currentSelectedDate.AddDays(-7);
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
    }

    private async void OnNextWeekClicked(object? sender, EventArgs e)
    {
        _currentSelectedDate = _currentSelectedDate.AddDays(7);
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
    }

    /// <summary>מעביר את היומן במספר ימים (החלקה: יום על השעות, שבוע על סרגל הימים).</summary>
    private async Task MoveDays(int days)
    {
        _currentSelectedDate = _currentSelectedDate.AddDays(days);
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
    }
}

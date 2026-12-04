using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Firebase.Database;
using Firebase.Database.Query;
using Microsoft.Maui.ApplicationModel.Communication;
using OfekTutor.Controls;

namespace OfekTutor;

public partial class StudentCalendarPage : ContentPage, ITabLeave
{
    private DateTime _currentSelectedDate;

    // היומן מגיע מפונקציית הענן getSchedule, שבוע בכל פעם.
    // המפתח הוא תאריך "yyyy-MM-dd"; שיעורים של אחרים מגיעים רק כ"תפוס".
    private readonly Dictionary<string, List<ScheduleEntry>> _days = new();
    private readonly HashSet<DateTime> _loadedWeeks = new();

    // עד כמה שעות לפני השיעור אפשר לבטל - מגיע מהשרת (RULES.cancelMinHours) עם כל טעינת יומן.
    private int _cancelMinHours = 4;

    private string _studentName;
    private string _studentEmail;

    // הפרופיל של בעל החשבון (נטען בכל כניסה לעמוד). בחשבון משפחתי - הילדים שאפשר לקבוע להם.
    private StudentModel? _profile;
    private List<KeyValuePair<string, KidModel>> Kids => _profile?.KidList ?? new();
    private bool IsFamily => _profile?.IsParent == true;

    private const string TEACHER_PHONE_NUMBER = "0558824368";

    // מצב העברת שיעור: השיעור שמעבירים (null = מצב רגיל). בזמן הזה כל משבצת פנויה היא "העבר לכאן".
    private ScheduleEntry? _moving;

    // הימים שהתלמיד ברשימת ההמתנה שלהם ("הודע לי אם יתפנה מקום")
    private readonly HashSet<string> _waitlistDates = new();
    // השעה והאורך שביקש לכל יום ברשימה (הרשמה ישנה ליום שלם - לא כאן)
    private readonly Dictionary<string, WaitTime> _waitlistTimes = new();
    // חופשות של המורה (בימים האלה היומן סגור)
    private readonly Dictionary<string, Vacation> _vacations = new();

    private Vacation? VacationOn(DateTime date) => _vacations.Values.FirstOrDefault(v => v.Covers(date));

    public StudentCalendarPage(string studentName, string studentEmail)
    {
        InitializeComponent();
        _studentName = studentName;
        _studentEmail = studentEmail;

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
    }

    private static DateTime WeekStart(DateTime date) => date.Date.AddDays(-(int)date.DayOfWeek);

    /// <summary>הפרופיל והיומן נטענים במקביל (לא אחד אחרי השני).</summary>
    private async Task LoadLessonsFromCloud()
    {
        await Task.WhenAll(LoadProfile(), ReloadSchedule());
        GenerateTimeSlots(); // הפרופיל משפיע על התצוגה (בחשבון משפחתי)
    }

    private async Task LoadProfile()
    {
        try
        {
            string uid = FirebaseService.CurrentUid;
            var updatedStudent = uid == null ? null : await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
            if (updatedStudent != null)
            {
                _profile = updatedStudent;
                _studentName = updatedStudent.FullName;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentCalendar.LoadProfile", ex);
        }
    }

    /// <summary>
    /// איזה טווח לטעון: כל התקופה שאפשר לקבוע בה (מתחילת השבוע הנוכחי ועד סוף השבוע של עוד שבועיים)
    /// בבקשה אחת, כך שמעבר לשבוע הבא מוצג מיד בלי לחכות לשרת.
    /// שבוע מחוץ לתקופה הזו (למשל שבוע שעבר) נטען לבד.
    /// </summary>
    private static (DateTime From, DateTime To) RangeFor(DateTime date)
    {
        DateTime today = IsraelTime.Today;
        DateTime first = WeekStart(today);
        DateTime last = WeekStart(today.AddDays(14)); // טעינה מראש בלבד; שבועות רחוקים יותר נטענים כשעוברים אליהם
        DateTime week = WeekStart(date);

        return week >= first && week <= last
            ? (first, last.AddDays(6))
            : (week, week.AddDays(6));
    }

    private void ApplySchedule(ScheduleResult result, DateTime from, DateTime to)
    {
        _cancelMinHours = result.CancelMinHours;
        foreach (var (dateStr, entries) in result.Days)
        {
            _days[dateStr] = entries;
            _waitlistDates.Remove(dateStr);
            _waitlistTimes.Remove(dateStr);
        }
        foreach (var date in result.WaitlistDates ?? new List<string>()) _waitlistDates.Add(date);
        foreach (var (date, time) in result.WaitlistTimes ?? new()) _waitlistTimes[date] = time;
        foreach (var v in result.Vacations ?? new()) _vacations[v.Id ?? v.From] = v;
        for (DateTime week = from; week <= to; week = week.AddDays(7))
        {
            _loadedWeeks.Add(week);
        }
    }

    /// <summary>
    /// טוען מחדש אחרי שינוי (קביעה/ביטול/הערה) או בחזרה לעמוד.
    /// היומן הישן נשאר על המסך עד שהחדש מגיע, ורק אז מוחלף.
    /// </summary>
    private async Task ReloadSchedule()
    {
        var (from, to) = RangeFor(_currentSelectedDate);
        if (!_loadedWeeks.Contains(WeekStart(_currentSelectedDate)))
        {
            GenerateTimeSlots(); // מציג "טוען..." רק אם אין מה להציג
        }

        try
        {
            var result = await CloudFunctions.GetSchedule(from, to);
            _days.Clear();
            _loadedWeeks.Clear();
            _vacations.Clear(); // חופשה שנמחקה בינתיים נעלמת
            ApplySchedule(result, from, to);
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentCalendar.ReloadSchedule", ex);
            await Popups.ShowAlert("שגיאה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו לטעון את היומן.", "סגור");
        }

        GenerateTimeSlots();
    }

    private async Task EnsureWeekLoaded(DateTime date)
    {
        if (_loadedWeeks.Contains(WeekStart(date)))
        {
            GenerateTimeSlots();
            return;
        }

        GenerateTimeSlots(); // מציג "טוען..." עד שהנתונים מגיעים

        var (from, to) = RangeFor(date);
        try
        {
            ApplySchedule(await CloudFunctions.GetSchedule(from, to), from, to);
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentCalendar.EnsureWeekLoaded", ex);
            await Popups.ShowAlert("שגיאה", ex is CloudFunctionException ? ex.Message : "לא הצלחנו לטעון את היומן.", "סגור");
        }

        // ייתכן שהמשתמש עבר לשבוע אחר בזמן הטעינה - מציגים את מה שנבחר עכשיו
        GenerateTimeSlots();
    }

    private List<ScheduleEntry> EntriesFor(DateTime date) =>
        _days.TryGetValue(date.ToString("yyyy-MM-dd"), out var entries) ? entries : new List<ScheduleEntry>();

    // המייל נשלח ע"י פונקציית ענן (sendQueuedEmail), כך שאין שום סיסמה בתוך האפליקציה.
    private Task SendNotificationEmail(string subject, string body) =>
        FirebaseService.QueueTeacherEmail(subject, body);

    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");

    /// <summary>"דצמבר 2026" בראש היומן.</summary>
    private void UpdateWeekDisplay()
    {
        CurrentMonthLabel.Text = _currentSelectedDate.ToString("MMMM yyyy", Hebrew);
        // כשכבר נמצאים על היום - הכפתור "חזרה להיום" מעומעם
        TodayChip.Opacity = _currentSelectedDate.Date == IsraelTime.Today ? 0.5 : 1;
    }

    /// <summary>סרגל הימים: אות היום + התאריך. נבחר = כחול כהה, היום = נקודה, שבת = מעומעם.</summary>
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
            bool vacation = !saturday && VacationOn(date) != null;
            Color fg = selected ? Theme.OnPrimary : saturday ? Theme.TextFaint : vacation ? VacationText : Theme.ButtonText;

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
                BackgroundColor = selected ? Theme.Primary : saturday ? Colors.Transparent : vacation ? VacationBg : Theme.ButtonBg,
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

    private void OnTodayTapped(object? sender, TappedEventArgs e)
    {
        if (_currentSelectedDate.Date != IsraelTime.Today) OnTodayClicked(sender, e);
    }

    /// <summary>קפיצה ליום מסוים (מבחירת היום בלוח השנה).</summary>
    private async Task GoToDate(DateTime date)
    {
        _currentSelectedDate = date.Date;
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
    }

    /// <summary>
    /// כפתור לוח השנה שליד החודש: חודש שלם, היום במסגרת, ימים שעברו ושבתות באפור (לא לחיצים).
    /// לחיצה על יום סוגרת את החלון וקופצת אליו.
    /// </summary>
    private async void OnPickDateTapped(object? sender, TappedEventArgs e)
    {
        DateTime today = IsraelTime.Today;
        DateTime month = new(_currentSelectedDate.Year, _currentSelectedDate.Month, 1);
        DateTime? picked = null;

        var title = new Label { FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center };
        var grid = new Grid { RowSpacing = 6 };
        for (int c = 0; c < 7; c++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        void Draw()
        {
            title.Text = month.ToString("MMMM yyyy", Hebrew);
            grid.Children.Clear();
            grid.RowDefinitions.Clear();
            string[] heads = { "א", "ב", "ג", "ד", "ה", "ו", "ש" };
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int c = 0; c < 7; c++)
                grid.Add(new Label { Text = heads[c], FontSize = Theme.FontCaption, FontAttributes = FontAttributes.Bold, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center }, c, 0);

            int offset = (int)month.DayOfWeek;
            int days = DateTime.DaysInMonth(month.Year, month.Month);
            int rows = (offset + days + 6) / 7;
            for (int r = 0; r < rows; r++) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int d = 1; d <= days; d++)
            {
                DateTime date = new(month.Year, month.Month, d);
                int cell = offset + d - 1;
                bool off = date < today || date.DayOfWeek == DayOfWeek.Saturday;
                bool isToday = date == today, selected = date == _currentSelectedDate.Date;
                var dayView = new Border
                {
                    HeightRequest = 38, WidthRequest = 38, HorizontalOptions = LayoutOptions.Center,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
                    StrokeThickness = isToday && !selected ? 1.5 : 0,
                    Stroke = Theme.Primary,
                    BackgroundColor = selected ? Theme.Primary : Colors.Transparent,
                    Content = new Label
                    {
                        Text = d.ToString(), FontSize = 15,
                        FontAttributes = isToday || selected ? FontAttributes.Bold : FontAttributes.None,
                        TextColor = selected ? Theme.OnPrimary : off ? Color.FromArgb("#CBD5E1") : isToday ? Theme.Primary : Theme.Text,
                        HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center
                    }
                };
                if (!off) dayView.OnTap(() => { picked = date; Popups.Dismiss(); });
                grid.Add(dayView, cell % 7, cell / 7 + 1);
            }
        }

        View Arrow(string icon, int months) =>
            Theme.Icon(icon, Theme.Primary, 28).OnTap(() => { month = month.AddMonths(months); Draw(); });

        var head = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, Margin = new Thickness(4, 0, 4, 10) };
        head.Add(Arrow("chevron_right", -1), 0, 0); // בעברית "קודם" מימין
        head.Add(title, 1, 0);
        head.Add(Arrow("chevron_left", 1), 2, 0);
        Draw();

        await Popups.ShowDetailsSheet("בחירת יום", new VerticalStackLayout { Children = { head, grid } }, "סגור");
        if (picked is DateTime chosen) await GoToDate(chosen);
    }

    /// <summary>כפתור "היום" - חזרה ליום הנוכחי.</summary>
    private async void OnTodayClicked(object? sender, EventArgs e)
    {
        _currentSelectedDate = IsraelTime.Today;
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
    }

    private static readonly Color VacationBg = Color.FromArgb("#FEF3C7");
    private static readonly Color VacationText = Color.FromArgb("#92400E");

    /// <summary>"אופק בחופשה": התאריכים, ההערה, וממתי אפשר לקבוע שוב.</summary>
    private static View VacationDay(Vacation v)
    {
        DateTime reopen = v.ToDate.AddDays(1);
        if (reopen.DayOfWeek == DayOfWeek.Saturday) reopen = reopen.AddDays(1);
        string range = v.From == v.To ? $"ב-{v.RangeText}" : $"מ-{v.RangeText}";
        var stack = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                new Label { Text = "🏖️", FontSize = 40, HorizontalTextAlignment = TextAlignment.Center },
                new Label { Text = "אופק בחופשה", FontSize = 19, FontAttributes = FontAttributes.Bold, TextColor = VacationText, HorizontalTextAlignment = TextAlignment.Center },
                new Label { Text = $"אין שיעורים {range}.\nאפשר לקבוע שוב מ-{reopen.Day}.{reopen.Month}.", FontSize = Theme.FontSmall, TextColor = VacationText, HorizontalTextAlignment = TextAlignment.Center }
            }
        };
        if (!string.IsNullOrWhiteSpace(v.Note))
            stack.Children.Add(new Label { Text = v.Note, FontSize = Theme.FontCaption, TextColor = VacationText, Opacity = 0.8, HorizontalTextAlignment = TextAlignment.Center });
        return new Border
        {
            BackgroundColor = VacationBg, StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
            Padding = new Thickness(16, 22), Margin = new Thickness(0, 16, 0, 0),
            Content = stack
        };
    }

    /// <summary>הודעה במרכז היומן (שבת, יום שעבר וכו').</summary>
    private static View EmptyDay(string icon, string text) => new VerticalStackLayout
    {
        Spacing = 8,
        Margin = new Thickness(0, 50, 0, 0),
        Children =
        {
            Theme.Icon(icon, Theme.Slate, 40),
            new Label { Text = text, FontSize = Theme.FontBody, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center }
        }
    };

    /// <summary>
    /// היום הנבחר: קודם השיעורים שלי (כרטיסים), ואז השעות כ"צ'יפים" לפי חלקי היום.
    /// פנוי = Tan (לחיצה = קביעה / העברה לכאן), תפוס = אפור (לחיצה = רשימת המתנה).
    /// </summary>
    private void GenerateTimeSlots()
    {
        TimeSlotsLayout.Children.Clear();

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Saturday)
        {
            TimeSlotsLayout.Children.Add(EmptyDay("weekend", "שבת - אין שיעורים היום"));
            return;
        }

        if (!_loadedWeeks.Contains(WeekStart(_currentSelectedDate)))
        {
            TimeSlotsLayout.Children.Add(new ActivityIndicator { IsRunning = true, Color = Theme.Primary, Margin = new Thickness(0, 80, 0, 0) });
            return;
        }

        // שעות היומן והגבלות הקביעה לפי ההגדרות של המורה (מגיעות מהשרת עם היומן)
        var rules = ScheduleRules.Current;
        TimeSpan firstSlot = rules.FirstSlot;
        TimeSpan lastSlot = rules.LastSlot(_currentSelectedDate.DayOfWeek);

        var todaysLessons = EntriesFor(_currentSelectedDate);
        string? movingFrom = null; // השעה שבה השיעור שמעבירים נמצא עכשיו (אם הוא ביום הזה)
        bool hasLessonToday;
        if (_moving != null)
        {
            // השיעור שמעבירים לא תופס מקום (מותר להזיז אותו גם ברבע שעה); היום סגור רק אם יש לאותו תלמיד/ילד שיעור אחר בו
            movingFrom = todaysLessons.FirstOrDefault(l => SameLesson(l, _moving))?.StartTimeString;
            todaysLessons = todaysLessons.Where(l => !SameLesson(l, _moving)).ToList();
            hasLessonToday = todaysLessons.Any(l => l.IsMine && l.KidId == _moving.KidId);
        }
        else
        {
            // שיעור אחד ביום לכל תלמיד. בחשבון משפחתי היום סגור רק כשלכל הילדים כבר יש שיעור בו.
            hasLessonToday = IsFamily && Kids.Count > 0
                ? Kids.All(k => todaysLessons.Any(l => l.IsMine && l.KidId == k.Key))
                : todaysLessons.Any(l => l.IsMine);
        }

        DateTime today = IsraelTime.Today;
        TimeSpan nowTime = IsraelTime.Now.TimeOfDay;
        bool pastDay = _currentSelectedDate.Date < today;
        bool tooFar = _currentSelectedDate.Date > today.AddDays(rules.MaxDaysAhead);

        string selectedKey = _currentSelectedDate.ToString("yyyy-MM-dd");
        if (_waitlistDates.Contains(selectedKey))
        {
            DateTime waitDate = _currentSelectedDate.Date;
            string waitText = _waitlistTimes.TryGetValue(selectedKey, out var wt)
                ? $"את/ה ברשימת ההמתנה לשעה {wt.Start} ({DurationText(wt.Duration)}) - נודיע לך כשהיא תתפנה. (לחיצה להסרה)"
                : "את/ה ברשימת ההמתנה ליום הזה - נודיע לך אם יתפנה מקום. (לחיצה להסרה)";
            TimeSlotsLayout.Children.Add(Theme.Banner("notifications_active", waitText,
                Theme.WarningSoft, Theme.Warning, async () => await LeaveWaitlist(waitDate)));
        }

        // ---- השיעורים שלי ----
        var mine = todaysLessons.Where(l => l.IsMine).OrderBy(l => l.StartTimeString).ToList();
        if (mine.Count > 0)
        {
            TimeSlotsLayout.Children.Add(Theme.SectionLabel(mine.Count == 1 && mine[0].KidId == null ? "השיעור שלי" : "השיעורים שלי"));
            foreach (var lesson in mine)
            {
                var meta = new List<View> { Theme.Meta("schedule", $"{lesson.DurationMinutes} דקות", Theme.CardMeta) };
                if (lesson.IsRecurring) meta.Add(Theme.Meta("repeat", "קבוע", Theme.CardMeta));
                if (lesson.IsOnline) meta.Add(Theme.Meta("videocam", "אונליין", Theme.CardMeta));
                if (lesson.FileCount > 0) meta.Add(Theme.Meta("attach_file", lesson.FileCount.ToString(), Theme.CardMeta));
                // נקבע עכשיו בתוך חלון "אי אפשר לבטל": אפשר בכל זאת לבטל/לשנות עוד כמה דקות (נרשם בטעות).
                // שיעור רחוק יותר - אפשר לבטל ממילא, אז לא מציגים את זה.
                int graceLeft = GraceMinutesLeft(lesson);
                if (graceLeft > 0 && InsideNoCancelWindow(lesson)) meta.Add(Theme.Meta("undo", $"אפשר לבטל עוד {graceLeft} דק'", Theme.CardMeta));
                string title = (lesson.KidId != null ? $"{lesson.StudentName} · " : "") + (lesson.Subject ?? "שיעור");
                var card = Theme.LessonCard(title, lesson.StartTimeString, meta);
                card.Margin = new Thickness(0, 0, 0, 8);
                var lessonForTap = lesson;
                card.OnTap(() => OnLessonTapped(lessonForTap));
                TimeSlotsLayout.Children.Add(card);
            }
        }

        // ---- חופשה של המורה ----
        if (!pastDay && VacationOn(_currentSelectedDate) is Vacation vac)
        {
            TimeSlotsLayout.Children.Add(VacationDay(vac));
            return;
        }

        // ---- יום שאי אפשר לקבוע בו ----
        if (pastDay || tooFar || (hasLessonToday && _moving == null))
        {
            string text = pastDay ? "היום הזה כבר עבר."
                : tooFar ? $"אפשר לקבוע עד {rules.MaxDaysAhead} ימים מראש."
                : IsFamily ? "לכל הילדים כבר יש שיעור ביום הזה." : "כבר יש לך שיעור ביום הזה.";
            if (mine.Count == 0) TimeSlotsLayout.Children.Add(EmptyDay(pastDay ? "history" : "event_busy", text));
            else TimeSlotsLayout.Children.Add(new Label { Text = text, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, Margin = new Thickness(2, 8) });
            return;
        }

        // ---- השעות: פנוי / תפוס, לפי חלקי היום ----
        // כל שיעור/חסימה תופסים את הזמן שלהם + ההפסקה (TotalBlockedMinutes)
        var busy = todaysLessons.Select(l =>
        {
            var start = TimeSpan.Parse(l.StartTimeString);
            return (Start: start, End: start.Add(TimeSpan.FromMinutes(l.TotalBlockedMinutes)));
        }).ToList();
        _busyToday = busy;

        // שלוש עמודות זו לצד זו (בוקר מימין), ובכל אחת רק השעות הפנויות - כל חצי שעה
        var groups = new (string Title, string Icon, Color IconColor, TimeSpan From, TimeSpan To)[]
        {
            ("בוקר", "wb_sunny", Color.FromArgb("#F59E0B"), TimeSpan.Zero, new TimeSpan(12, 0, 0)),
            ("צהריים", "light_mode", Color.FromArgb("#3B82F6"), new TimeSpan(12, 0, 0), new TimeSpan(17, 0, 0)),
            ("ערב", "dark_mode", Color.FromArgb("#1E40AF"), new TimeSpan(17, 0, 0), new TimeSpan(24, 0, 0))
        };
        int moveMinutes = 60; // גם בהעברה: כל זמן שנכנס בו שיעור של שעה (את האורך בוחרים מחדש אחרי הלחיצה)
        var columns = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        int freeCount = 0;
        for (int g = 0; g < groups.Length; g++)
        {
            var (title, icon, iconColor, from, to) = groups[g];
            columns.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var stack = new VerticalStackLayout
            {
                Spacing = 7,
                Children =
                {
                    new HorizontalStackLayout
                    {
                        Spacing = 4, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 0, 3),
                        Children =
                        {
                            Theme.Icon(icon, iconColor, 18),
                            new Label { Text = title, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Theme.Text, VerticalOptions = LayoutOptions.Center }
                        }
                    }
                }
            };

            int inGroup = 0;
            foreach (var t in StudentSlotTimes(firstSlot, lastSlot, rules.SlotMinutes))
            {
                if (t < from || t >= to) continue;
                // היום: שעות שכבר עברו (או פחות מ-MinMinutesAhead מעכשיו) לא מוצגות בכלל
                if (_currentSelectedDate.Date == today && t < nowTime.Add(TimeSpan.FromMinutes(rules.MinMinutesAhead))) continue;

                string timeStr = t.ToString(@"h\:mm");
                string valueStr = t.ToString(@"hh\:mm");
                if (valueStr == movingFrom)
                {
                    // המקום הנוכחי של השיעור שמעבירים
                    var here = SlotChip(timeStr, selected: true);
                    here.Opacity = 0.5;
                    stack.Children.Add(here);
                    inGroup++;
                    continue;
                }
                // שעה תפוסה לא מוצגת - גם אם אפילו שיעור של שעה שמתחיל כאן (+ ההפסקה) היה נתקע בשיעור הבא
                if (!Fits(busy, t, moveMinutes, rules.BreakMinutes)) continue;

                freeCount++;
                inGroup++;
                var chip = SlotChip(timeStr);
                chip.OnTap(() => { if (_moving != null) OnMoveTargetTapped(valueStr); else OnFreeSlotTapped(valueStr); });
                stack.Children.Add(chip);
            }
            if (inGroup == 0)
                stack.Children.Add(new Label { Text = "אין שעות פנויות", FontSize = Theme.FontCaption, TextColor = Theme.TextFaint, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8) });

            columns.Add(new Border
            {
                BackgroundColor = Theme.Surface, Stroke = Theme.Line, StrokeThickness = 1,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
                Padding = new Thickness(7, 11), VerticalOptions = LayoutOptions.Start,
                Content = stack
            }, g, 0);
        }

        if (freeCount > 0) TimeSlotsLayout.Children.Add(columns);
        else TimeSlotsLayout.Children.Add(Theme.Banner("event_busy", "אין שעות פנויות ביום הזה.", Theme.PrimarySoft, Theme.PrimaryText));

        // מתחת לשעות: "אין שעה מתאימה?" + כניסה לרשימת ההמתנה (לא בזמן העברת שיעור)
        if (_moving == null)
        {
            var button = new Border
            {
                BackgroundColor = Theme.WarningSoft, StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
                Padding = new Thickness(18, 10), HorizontalOptions = LayoutOptions.Center,
                Content = new HorizontalStackLayout
                {
                    Spacing = 6,
                    Children =
                    {
                        Theme.Icon("notifications", Theme.Warning, 19),
                        new Label { Text = "כניסה לרשימת המתנה", FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Theme.Warning, VerticalOptions = LayoutOptions.Center }
                    }
                }
            };
            button.OnTap(async () => await ShowWaitlistSheet());
            TimeSlotsLayout.Children.Add(new VerticalStackLayout
            {
                Spacing = 8, Margin = new Thickness(0, 18, 0, 8),
                Children =
                {
                    new Label { Text = freeCount > 0 ? "אין שעה מתאימה?" : "רוצה שנודיע לך כשמשהו מתפנה?", FontSize = 14, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center },
                    button
                }
            });
        }
    }

    /// <summary>השעות שתלמיד רואה: כל חצי שעה (או לפי גודל המשבצת, אם הוא גדול מזה).</summary>
    private static IEnumerable<TimeSpan> StudentSlotTimes(TimeSpan first, TimeSpan last, int slotMinutes)
    {
        int step = Math.Max(30, slotMinutes);
        // מתחילים בשעה עגולה או בחצי (גם אם המשבצת הראשונה היא למשל 10:15)
        var start = TimeSpan.FromMinutes(Math.Ceiling(first.TotalMinutes / step) * step);
        for (var t = start; t <= last; t = t.Add(TimeSpan.FromMinutes(step))) yield return t;
    }

    /// <summary>שעה בעמודה: ממלאת את רוחב העמודה.</summary>
    private static Border SlotChip(string text, bool selected = false) => new()
    {
        BackgroundColor = selected ? Theme.Primary : Colors.White,
        Stroke = selected ? Theme.Primary : Theme.ChipBorder,
        StrokeThickness = 1.2,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Padding = new Thickness(0, 9),
        Content = new Label
        {
            Text = text, FontSize = 16,
            TextColor = selected ? Theme.OnPrimary : Theme.Text,
            FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None,
            HorizontalTextAlignment = TextAlignment.Center
        }
    };

    internal static string DurationText(int minutes) =>
        minutes == 90 ? "שעה וחצי" : minutes == 120 ? "שעתיים" : minutes == 60 ? "שעה" : $"{minutes} דק'";

    /// <summary>
    /// קביעת שיעור: כל החוקים (חפיפה, שיעור אחד ביום, עד שבועיים מראש וכו') נבדקים בשרת ע"י bookLesson.
    /// אחרי בחירת משך השיעור נשלחת בדיקה מוקדמת (dryRun) - ברקע, בזמן שהתלמיד בוחר מקצוע,
    /// כדי שלא יחכה לה וגם ישמע על התנגשות לפני שימלא הערות.
    /// </summary>
    /// <summary>"📚 השיעור שלי" / "🔁 השיעור הקבוע של נועה".</summary>
    private static string LessonTitle(ScheduleEntry lesson, bool withIcon = true)
    {
        string whose = lesson.KidId != null ? $"של {lesson.StudentName}" : "שלי";
        string title = lesson.IsRecurring ? $"השיעור הקבוע {whose}" : $"השיעור {whose}";
        return withIcon ? (lesson.IsRecurring ? "🔁 " : "📚 ") + title : title;
    }

    /// <summary>
    /// בחשבון משפחתי: עבור איזה ילד השיעור (רק ילדים שאין להם עדיין שיעור באותו יום).
    /// מחזיר (true, kidId) אם נבחר, (true, null) בחשבון רגיל, (false, null) אם בוטל.
    /// </summary>
    private async Task<(bool Ok, string? KidId, string? KidName)> PickKid(DateTime date)
    {
        if (!IsFamily) return (true, null, null);

        var busy = EntriesFor(date).Where(l => l.IsMine && l.KidId != null).Select(l => l.KidId).ToHashSet();
        var free = Kids.Where(k => !busy.Contains(k.Key)).ToList();
        if (Kids.Count == 0)
        {
            await Popups.ShowAlert("אין ילדים בחשבון", "כדי לקבוע שיעור, הוסיפו את הילדים בעמוד \"הפרופיל שלי\".", "הבנתי");
            return (false, null, null);
        }
        if (free.Count == 0)
        {
            await Popups.ShowAlert("לא ניתן לקבוע", "לכל הילדים כבר יש שיעור ביום הזה.", "הבנתי");
            return (false, null, null);
        }
        if (Kids.Count == 1) return (true, free[0].Key, free[0].Value.FullName);

        string? choice = await Popups.ShowActionSheet("עבור מי השיעור?", "ביטול", null, free.Select(k => k.Value.FullName).ToArray());
        var picked = free.FirstOrDefault(k => k.Value.FullName == choice);
        return picked.Key == null ? (false, null, null) : (true, picked.Key, picked.Value.FullName);
    }

    /// <summary>
    /// האם שיעור באורך הזה שמתחיל ב-start (כולל ההפסקה אחריו) לא חופף לאף שיעור/חסימה - אותו חוק כמו בשרת.
    /// </summary>
    internal static bool Fits(List<(TimeSpan Start, TimeSpan End)> busy, TimeSpan start, int minutes, int breakMinutes)
    {
        var end = start.Add(TimeSpan.FromMinutes(minutes + breakMinutes));
        return !busy.Any(b => start < b.End && b.Start < end);
    }

    private List<(TimeSpan Start, TimeSpan End)> _busyToday = new();

    /// <summary>"שעה" / "שעה וחצי" / "שעתיים" לדקות.</summary>
    internal static int DurationFromText(string text) =>
        text.Contains("שעתיים") ? 120 : text.Contains("וחצי") ? 90 : 60;

    /// <summary>
    /// בחירת אורך שיעור שמתחיל ב-slotTimeStr: רק אורכים שנכנסים לפני השיעור הבא (ובשישי - עד הסוף).
    /// מחזיר דקות, או null אם ביטלו.
    /// </summary>
    private async Task<int?> AskDuration(DateTime date, string slotTimeStr, string title)
    {
        var rules = ScheduleRules.Current;
        var slotStart = TimeSpan.Parse(slotTimeStr);
        var lengths = new (string Text, int Minutes)[] { ("שעה", 60), ("שעה וחצי", 90), ("שעתיים", 120) }
            .Where(o => Fits(_busyToday, slotStart, o.Minutes, rules.BreakMinutes))
            .Where(o => date.DayOfWeek != DayOfWeek.Friday || slotStart.TotalMinutes + o.Minutes + rules.BreakMinutes <= rules.FridayEnd)
            .Select(o => o.Text).ToArray();
        if (lengths.Length == 0) lengths = new[] { "שעה" }; // השרת יסביר למה לא
        string? action = await Popups.ShowActionSheet(title, "ביטול", null, lengths);
        return string.IsNullOrEmpty(action) ? null : DurationFromText(action);
    }

    private async void OnFreeSlotTapped(string slotTimeStr)
    {
        DateTime targetDate = _currentSelectedDate.Date;
        string targetDateStr = targetDate.ToString("yyyy-MM-dd");

        var (kidOk, kidId, kidName) = await PickKid(targetDate);
        if (!kidOk) return;

        int? chosen = await AskDuration(targetDate, slotTimeStr, $"קביעת שיעור לשעה {slotTimeStr}\nבחר משך שיעור:");
        if (chosen == null) return;
        int duration = chosen.Value;

        Task<string?> availabilityCheck = CheckSlotAvailable(targetDate, slotTimeStr, duration, kidId);

        string? subjectAction = await Popups.ShowActionSheet("בחר מקצוע:", "ביטול", null, "מתמטיקה", "מדעי המחשב");
        if (string.IsNullOrEmpty(subjectAction)) return;

        bool online = false;
        if (ScheduleRules.Current.OnlineEnabled)
        {
            const string atHome = "🏠 פרונטלי (אופק מגיע אליך)";
            const string remote = "💻 אונליין (בגוגל מיט)";
            string? where = await Popups.ShowActionSheet("איפה השיעור?", "ביטול", null, atHome, remote);
            if (string.IsNullOrEmpty(where)) return;
            online = where == remote;
        }

        string? unavailableReason;
        using (Popups.Busy("בודק שהשעה פנויה...")) unavailableReason = await availabilityCheck;
        if (unavailableReason != null)
        {
            await Popups.ShowAlert("לא ניתן לקבוע", unavailableReason, "הבנתי");
            return;
        }

        // הערה וקבצים בחלון אחד, לפני הקביעה (הקבצים עולים אחרי שהשיעור נקבע)
        var extras = await Popups.ShowNoteAndFiles("הערות וקבצים (לא חובה)", "יש חומר שתרצה שנעבור עליו? אפשר לכתוב או לצרף דף עבודה",
                                                   null, null, "קבע את השיעור");
        if (extras == null) return;

        string? newLessonId;
        bool filesFailed = false;
        // מסך טעינה עד שהשיעור נקבע, הקבצים עלו והיומן מתעדכן (אי אפשר ללחוץ על משהו אחר בינתיים)
        using (Popups.Busy(extras.Added.Count > 0 ? "קובע את השיעור ומעלה קבצים..." : "קובע את השיעור..."))
        {
            try
            {
                newLessonId = await CloudFunctions.BookLesson(targetDate, slotTimeStr, duration, subjectAction, extras.Note, kidId, online: online);
                AppLog.Info($"Lesson booked: {targetDateStr} {slotTimeStr} for {_studentEmail}");
            }
            catch (CloudFunctionException ex)
            {
                // למשל אם מישהו אחר תפס את המשבצת בזמן שמילאת את הפרטים
                await ReloadSchedule();
                await Popups.ShowAlert("השיעור לא נקבע", ex.Message, "סגור");
                return;
            }

            if (extras.Added.Count > 0 && newLessonId != null)
            {
                var booked = new ScheduleEntry
                {
                    DateString = targetDateStr, StartTimeString = slotTimeStr, DurationMinutes = duration,
                    IsMine = true, Id = newLessonId, Subject = subjectAction, KidId = kidId, StudentName = kidName
                };
                filesFailed = !await SaveLessonFiles(booked, new List<LessonFile>(), extras.Added);
            }
            await ReloadSchedule();
        }

        string whose = kidName != null ? $"של {kidName} " : "";
        string sent = (extras.Note.Length > 0, extras.Added.Count) switch
        {
            (true, 0) => "\nההערה נשלחה לאופק.",
            (false, 1) => "\nהקובץ נשלח לאופק.",
            (false, > 1) => $"\n{extras.Added.Count} הקבצים נשלחו לאופק.",
            (true, 1) => "\nההערה והקובץ נשלחו לאופק.",
            (true, > 1) => $"\nההערה ו-{extras.Added.Count} הקבצים נשלחו לאופק.",
            _ => ""
        };
        if (filesFailed)
            sent = (extras.Note.Length > 0 ? "\nההערה נשלחה לאופק." : "") +
                   "\n\nהקבצים לא עלו. אפשר לצרף אותם שוב מהשיעור ביומן ← \"הערות וקבצים\".";
        await Popups.ShowAlert("✅ השיעור נקבע",
            $"השיעור {whose}נקבע ל-{targetDate:dd/MM} בשעה {slotTimeStr}.{sent}", "מעולה");
    }

    /// <summary>מעלה את הקבצים החדשים ושומר את רשימת הקבצים המלאה של השיעור. false אם משהו נכשל.</summary>
    private static async Task<bool> SaveLessonFiles(ScheduleEntry lesson, List<LessonFile> kept, List<FileResult> added)
    {
        try
        {
            var all = new List<LessonFile>(kept);
            foreach (var f in added)
            {
                await using var stream = await f.OpenReadAsync();
                all.Add(await CloudFunctions.UploadStudentFile(f.FileName, stream, f.ContentType));
            }
            lesson.Files = await CloudFunctions.SetLessonAttachments(lesson, all);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("SaveLessonFiles", ex);
            return false;
        }
    }

    /// <summary>בדיקה מוקדמת מול השרת. מחזירה null אם אפשר לקבוע, אחרת את הסיבה.</summary>
    private static async Task<string?> CheckSlotAvailable(DateTime date, string start, int duration, string? kidId)
    {
        try
        {
            await CloudFunctions.BookLesson(date, start, duration, null, null, kidId, dryRun: true);
            return null;
        }
        catch (CloudFunctionException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>
    /// האם נשארו פחות מ-_cancelMinHours שעות עד השיעור (השרת בודק את זה שוב).
    /// ברבע השעה הראשונה אחרי שהתלמיד קבע/העביר - אף פעם לא מאוחר מדי (כל עוד השיעור לא התחיל).
    /// </summary>
    private bool TooLateToCancel(ScheduleEntry lesson)
    {
        DateTime lessonStart = DateTime.Parse(lesson.DateString).Add(TimeSpan.Parse(lesson.StartTimeString));
        if (GraceMinutesLeft(lesson) > 0 && lessonStart > IsraelTime.Now) return false;
        return InsideNoCancelWindow(lesson);
    }

    /// <summary>נשארו פחות מ-_cancelMinHours שעות (לפי ההגדרות) עד השיעור - בלי להתחשב ברבע השעה לטעויות.</summary>
    private bool InsideNoCancelWindow(ScheduleEntry lesson)
    {
        DateTime lessonStart = DateTime.Parse(lesson.DateString).Add(TimeSpan.Parse(lesson.StartTimeString));
        return lessonStart - IsraelTime.Now < TimeSpan.FromHours(_cancelMinHours);
    }

    /// <summary>כמה דקות נשארו מרבע השעה לטעויות (0 = נגמר / אין).</summary>
    internal static int GraceMinutesLeft(ScheduleEntry lesson)
    {
        if (lesson.GraceUntil is not long until) return 0;
        double left = (until - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 60000.0;
        return left > 0 ? (int)Math.Ceiling(left) : 0;
    }

    private async void OnLessonTapped(ScheduleEntry lesson)
    {
        TimeSpan lessonTime = TimeSpan.Parse(lesson.StartTimeString);
        DateTime today = IsraelTime.Today;

        if (_currentSelectedDate.Date < today ||
            (_currentSelectedDate.Date == today && lessonTime < IsraelTime.Now.TimeOfDay))
        {
            bool happeningNow = lesson.IsOnline && !string.IsNullOrEmpty(lesson.OnlineLink) && _currentSelectedDate.Date == today &&
                                lessonTime.Add(TimeSpan.FromMinutes(lesson.DurationMinutes)) > IsraelTime.Now.TimeOfDay;
            if (happeningNow)
            {
                if (await Popups.ShowConfirm("השיעור מתקיים עכשיו", "להצטרף לשיעור אונליין?", "💻 הצטרף", "סגור"))
                    await OpenLink(lesson.OnlineLink!);
                return;
            }
            await Popups.ShowAlert("שיעור שהסתיים", "השיעור הזה כבר עבר ולכן אי אפשר לערוך או לבטל אותו.", "הבנתי");
            return;
        }

        string actionTitle = $"{LessonTitle(lesson, withIcon: false)} ({lesson.StartTimeString})";
        string cancelActionText = lesson.IsRecurring ? "❌ בטל שיעור רק לשבוע זה" : "❌ בטל שיעור";

        string notesAction = lesson.FileCount switch { 0 => "📝 הערות וקבצים", 1 => "📝 הערות וקבצים (קובץ אחד)", var n => $"📝 הערות וקבצים ({n} קבצים)" };
        var actions = new List<string>();
        if (lesson.IsOnline && !string.IsNullOrEmpty(lesson.OnlineLink)) actions.Add(JoinAction);
        actions.AddRange(new[] { MoveAction, cancelActionText, notesAction });
        // שיעור רגיל אפשר להעביר לאונליין ובחזרה (שיעור קבוע - רק דרך אופק)
        if (!lesson.IsRecurring && lesson.IsOnline) actions.Add(ToHomeAction);
        else if (!lesson.IsRecurring && ScheduleRules.Current.OnlineEnabled) actions.Add(ToOnlineAction);
        actions.Add("ℹ️ צפה בפרטים מלאים");
        string? action = await Popups.ShowActionSheet(actionTitle, "סגור", null, actions.ToArray());

        if (action == "ℹ️ צפה בפרטים מלאים")
        {
            string notesText = string.IsNullOrWhiteSpace(lesson.StudentNotes) ? "אין הערות" : lesson.StudentNotes;
            string recurringText = lesson.IsRecurring ? "\n* זהו שיעור קבוע שחוזר כל שבוע." : "";
            string kidLine = lesson.KidId != null ? $"תלמיד/ה: {lesson.StudentName}\n" : "";
            kidLine += lesson.IsOnline ? $"מיקום: 💻 אונליין\n{lesson.OnlineLink}\n" : "מיקום: 🏠 פרונטלי\n";
            await Popups.ShowAlert("פרטי השיעור", $"{kidLine}נושא: {lesson.Subject}\nשעת התחלה: {lesson.StartTimeString}\nמשך: {lesson.DurationMinutes} דקות\nהערות: {notesText}{recurringText}", "סגור");
        }
        else if (action == cancelActionText)
        {
            if (TooLateToCancel(lesson))
            {
                await Popups.ShowAlert("אי אפשר לבטל",
                    $"אפשר לבטל שיעור עד {_cancelMinHours} שעות לפני שהוא מתחיל.\nאם קרה משהו, צור קשר עם אופק.", "הבנתי");
                return;
            }
            await HandleStudentCancellation(lesson);
        }
        else if (action == notesAction)
        {
            await HandleNotesAndFiles(lesson);
        }
        else if (action == JoinAction)
        {
            await OpenLink(lesson.OnlineLink!);
        }
        else if (action == ToOnlineAction || action == ToHomeAction)
        {
            await SwitchOnline(lesson, action == ToOnlineAction);
        }
        else if (action == MoveAction)
        {
            if (TooLateToCancel(lesson))
            {
                await Popups.ShowAlert("אי אפשר להעביר",
                    $"אפשר להעביר שיעור עד {_cancelMinHours} שעות לפני שהוא מתחיל.\nאם קרה משהו, צור קשר עם אופק.", "הבנתי");
                return;
            }
            StartMove(lesson);
        }
    }

    // ==========================================
    // שיעור אונליין
    // ==========================================

    private const string JoinAction = "💻 הצטרף לשיעור אונליין";
    private const string ToOnlineAction = "💻 העבר לשיעור אונליין";
    private const string ToHomeAction = "🏠 העבר לשיעור פרונטלי";

    private async Task OpenLink(string link)
    {
        try
        {
            await Launcher.OpenAsync(new Uri(link));
        }
        catch (Exception ex)
        {
            AppLog.Error("OpenLink", ex);
            await Popups.ShowAlert("שגיאה", $"לא הצלחנו לפתוח את הקישור:\n{link}", "סגור");
        }
    }

    private async Task SwitchOnline(ScheduleEntry lesson, bool online)
    {
        string question = online
            ? "להעביר את השיעור לאונליין? אופק יקבל הודעה, והקישור יופיע כאן בשיעור."
            : "להחזיר את השיעור לפרונטלי (אופק מגיע אליך)? אופק יקבל הודעה.";
        if (!await Popups.ShowConfirm(online ? "שיעור אונליין" : "שיעור פרונטלי", question, "כן", "לא")) return;
        using (Popups.Busy("מעדכן את השיעור..."))
        {
            try
            {
                await CloudFunctions.SetLessonOnline(lesson, online);
            }
            catch (CloudFunctionException ex)
            {
                await Popups.ShowAlert("לא בוצע", ex.Message, "סגור");
                return;
            }
            await ReloadSchedule();
        }
    }

    // ==========================================
    // רשימת המתנה: כפתור "כניסה לרשימת המתנה" מתחת לשעות -> בוחרים שעה תפוסה ואורך שיעור,
    // ומקבלים הודעה כשהשעה הזאת מתפנה לאורך הזה (הבדיקה בשרת, ב-waitlist.js)
    // ==========================================


    private async Task ShowWaitlistSheet()
    {
        DateTime date = _currentSelectedDate.Date;
        string dateKey = date.ToString("yyyy-MM-dd");
        var rules = ScheduleRules.Current;
        DateTime today = IsraelTime.Today;

        string? problem =
            _moving != null ? "קודם צריך לסיים את העברת השיעור." :
            date.DayOfWeek == DayOfWeek.Saturday ? "בשבת אין שיעורים." :
            date < today ? "היום הזה כבר עבר." :
            date > today.AddDays(rules.MaxDaysAhead) ? $"אפשר להירשם עד {rules.MaxDaysAhead} ימים מראש." :
            !_loadedWeeks.Contains(WeekStart(date)) ? "היומן עוד נטען, נסו שוב בעוד רגע." : null;
        var entries = EntriesFor(date);
        bool hasLesson = IsFamily && Kids.Count > 0
            ? Kids.All(k => entries.Any(l => l.IsMine && l.KidId == k.Key))
            : entries.Any(l => l.IsMine);
        if (problem == null && hasLesson) problem = IsFamily ? "לכל הילדים כבר יש שיעור ביום הזה." : "כבר יש לך שיעור ביום הזה.";
        if (problem != null)
        {
            await Popups.ShowAlert("רשימת המתנה", problem, "הבנתי");
            return;
        }

        // השעות התפוסות (אלה שלא מוצגות ביומן)
        var busy = entries.Select(l =>
        {
            var s = TimeSpan.Parse(l.StartTimeString);
            return (Start: s, End: s.Add(TimeSpan.FromMinutes(l.TotalBlockedMinutes)));
        }).ToList();
        TimeSpan minTime = date == today ? IsraelTime.Now.TimeOfDay.Add(TimeSpan.FromMinutes(rules.MinMinutesAhead)) : TimeSpan.Zero;
        var taken = StudentSlotTimes(rules.FirstSlot, rules.LastSlot(date.DayOfWeek), rules.SlotMinutes)
            .Where(t => t >= minTime && !Fits(busy, t, 60, rules.BreakMinutes))
            .Select(t => t.ToString(@"hh\:mm")).ToList();
        if (taken.Count == 0)
        {
            await Popups.ShowAlert("רשימת המתנה", "כל השעות ביום הזה פנויות - אפשר פשוט לקבוע שיעור.", "הבנתי");
            return;
        }

        _waitlistTimes.TryGetValue(dateKey, out var current);
        string? chosenTime = current != null && taken.Contains(current.Start) ? current.Start : null;
        int chosenDuration = current?.Duration ?? 60;

        // בחירה: שעה (רשת של 4) ואורך (3 כפתורים). הנבחר - כחול.
        var timeChips = new List<(Border Chip, string Value)>();
        var durationChips = new List<(Border Chip, int Value)>();
        void Paint()
        {
            foreach (var (chip, value) in timeChips) PaintChoice(chip, value == chosenTime);
            foreach (var (chip, value) in durationChips) PaintChoice(chip, value == chosenDuration);
        }

        var timeGrid = new Grid { ColumnSpacing = 7, RowSpacing = 7 };
        for (int c = 0; c < 4; c++) timeGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int i = 0; i < taken.Count; i++)
        {
            if (i % 4 == 0) timeGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            string value = taken[i];
            var chip = ChoiceChip(TimeSpan.Parse(value).ToString(@"h\:mm"));
            chip.OnTap(() => { chosenTime = value; Paint(); });
            timeChips.Add((chip, value));
            timeGrid.Add(chip, i % 4, i / 4);
        }

        var durationGrid = new Grid { ColumnSpacing = 7, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) } };
        int[] durations = { 60, 90, 120 };
        for (int i = 0; i < durations.Length; i++)
        {
            int value = durations[i];
            var chip = ChoiceChip(DurationText(value));
            chip.OnTap(() => { chosenDuration = value; Paint(); });
            durationChips.Add((chip, value));
            durationGrid.Add(chip, i, 0);
        }
        Paint();

        Label Caption(string text) => new() { Text = text, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Theme.TextMuted, Margin = new Thickness(2, 6, 2, 0) };
        var content = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                Caption("מאיזו שעה?"), timeGrid,
                Caption("לכמה זמן?"), durationGrid,
                new Label { Text = "מוצגות רק השעות התפוסות. כשהשעה שבחרת תתפנה לאורך הזה, תקבל/י הודעה לטלפון ולמייל.", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(4, 6, 4, 0) }
            }
        };

        const string join = "הוסף אותי לרשימה";
        string dayTitle = $"רשימת המתנה · יום {"אבגדהוש"[(int)date.DayOfWeek]}׳ {date.Day}.{date.Month}";
        while (true)
        {
            string? action = await Popups.ShowDetailsSheet(dayTitle, content, "ביטול",
                new PopupAction(join, Theme.Primary, Theme.OnPrimary, "notifications"));
            if (action != join) return;
            if (chosenTime != null) break;
            await Popups.ShowAlert("רשימת המתנה", "בחר/י שעה.", "הבנתי");
        }

        try
        {
            using (Popups.Busy("רושם אותך לרשימת ההמתנה..."))
                await CloudFunctions.JoinWaitlist(date, chosenTime!, chosenDuration);
            _waitlistDates.Add(dateKey);
            _waitlistTimes[dateKey] = new WaitTime { Start = chosenTime!, Duration = chosenDuration };
            GenerateTimeSlots();
            await Popups.ShowAlert("נרשמת",
                $"כשהשעה {TimeSpan.Parse(chosenTime!):h\\:mm} ({DurationText(chosenDuration)}) תתפנה ב-{date:dd/MM}, נשלח לך התראה ומייל.", "מעולה");
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("לא נרשמת", ex.Message, "סגור");
        }
    }

    private static Border ChoiceChip(string text) => new()
    {
        StrokeThickness = 1.5,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Padding = new Thickness(0, 9),
        Content = new Label { Text = text, FontSize = 15, HorizontalTextAlignment = TextAlignment.Center }
    };

    private static void PaintChoice(Border chip, bool on)
    {
        chip.BackgroundColor = on ? Theme.ButtonBg : Colors.White;
        chip.Stroke = on ? Theme.Primary : Theme.Line;
        if (chip.Content is Label label)
        {
            label.TextColor = on ? Theme.PrimaryDark : Theme.Text;
            label.FontAttributes = on ? FontAttributes.Bold : FontAttributes.None;
        }
    }

    private async Task LeaveWaitlist(DateTime date)
    {
        if (!await Popups.ShowConfirm("רשימת המתנה", $"להסיר אותך מרשימת ההמתנה ל-{date:dd/MM}?", "כן, הסר", "לא")) return;
        try
        {
            using (Popups.Busy("מסיר מרשימת ההמתנה..."))
                await CloudFunctions.LeaveWaitlist(date);
            _waitlistDates.Remove(date.ToString("yyyy-MM-dd"));
            GenerateTimeSlots();
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("שגיאה", ex.Message, "סגור");
        }
    }

    // ==========================================
    // העברת שיעור: בוחרים "העבר לזמן אחר", ואז משבצת פנויה ביומן (אפשר לעבור בין ימים ושבועות).
    // שיעור קבוע זז רק לשבוע הזה. כל החוקים נבדקים בשרת (moveLesson).
    // ==========================================

    private const string MoveAction = "🔀 העבר לזמן אחר";

    /// <summary>אותו שיעור (גם אחרי טעינה מחדש של היומן, שיוצרת אובייקטים חדשים).</summary>
    private static bool SameLesson(ScheduleEntry a, ScheduleEntry b) =>
        a.IsMine && a.DateString == b.DateString && a.StartTimeString == b.StartTimeString &&
        a.Id == b.Id && a.RecurringId == b.RecurringId;

    private void StartMove(ScheduleEntry lesson)
    {
        _moving = lesson;
        string recurring = lesson.IsRecurring ? " (רק לשבוע הזה)" : "";
        MoveBannerLabel.Text = $"בחר/י זמן חדש ל{LessonTitle(lesson, withIcon: false)}{recurring} מ-{DateTime.Parse(lesson.DateString):dd/MM} {lesson.StartTimeString}. אפשר לעבור בין ימים ושבועות.";
        MoveBanner.IsVisible = true;
        GenerateTimeSlots();
    }

    private void EndMove()
    {
        _moving = null;
        MoveBanner.IsVisible = false;
        GenerateTimeSlots();
    }

    private void OnCancelMoveClicked(object? sender, EventArgs e) => EndMove();

    public void OnTabLeft() { if (_moving != null) EndMove(); }

    private async void OnMoveTargetTapped(string slotTimeStr)
    {
        var lesson = _moving;
        if (lesson == null) return;
        DateTime targetDate = _currentSelectedDate.Date;

        // בזמן החדש שואלים מחדש כמה זמן השיעור יהיה (רק אורכים שנכנסים לפני השיעור הבא)
        int? duration = await AskDuration(targetDate, slotTimeStr, $"העברת השיעור ל-{targetDate:dd/MM} בשעה {slotTimeStr}\nכמה זמן השיעור יהיה?");
        if (duration == null) return;

        if (!await Popups.ShowConfirm("העברת שיעור",
                $"להעביר את {LessonTitle(lesson, withIcon: false)}\nמ-{DateTime.Parse(lesson.DateString):dd/MM} בשעה {lesson.StartTimeString} ({DurationText(lesson.DurationMinutes)})\nל-{targetDate:dd/MM} בשעה {slotTimeStr} ({DurationText(duration.Value)})?",
                "כן, העבר", "לא"))
            return;

        using (Popups.Busy("מעביר את השיעור..."))
        {
            try
            {
                await CloudFunctions.MoveLesson(lesson, targetDate, slotTimeStr, duration: duration.Value);
            }
            catch (CloudFunctionException ex)
            {
                await ReloadSchedule();
                await Popups.ShowAlert("השיעור לא הועבר", ex.Message, "סגור");
                return;
            }
            _moving = null;
            MoveBanner.IsVisible = false;
            await ReloadSchedule();
        }
        await Popups.ShowAlert("הועבר!", $"השיעור הועבר ל-{targetDate:dd/MM} בשעה {slotTimeStr}.", "מעולה");
    }

    private async Task HandleStudentCancellation(ScheduleEntry lesson)
    {
        string promptMsg = lesson.IsRecurring
            ? "האם אתה בטוח שברצונך לבטל את השיעור הקבוע רק עבור השבוע הזה?"
            : "האם אתה בטוח שברצונך לבטל את השיעור הזה?";

        bool confirm = await Popups.ShowConfirm("ביטול שיעור", promptMsg, "כן, בטל", "לא, חזור");
        if (!confirm) return;

        // הביטול עובר דרך השרת (cancelLesson), שבודק את מגבלת השעות ושולח מייל למורה
        using (Popups.Busy("מבטל את השיעור..."))
        {
            try
            {
                await CloudFunctions.CancelLesson(lesson);
            }
            catch (CloudFunctionException ex)
            {
                await ReloadSchedule();
                await Popups.ShowAlert("השיעור לא בוטל", ex.Message, "סגור");
                return;
            }
            await ReloadSchedule();
        }
        await Popups.ShowAlert("בוטל", "השיעור בוטל בהצלחה.", "אישור");
    }

    /// <summary>הערה למורה וקבצים לשיעור - בחלון אחד. שומר רק את מה שהשתנה.</summary>
    private async Task HandleNotesAndFiles(ScheduleEntry lesson)
    {
        var result = await Popups.ShowNoteAndFiles("הערות וקבצים",
            $"{LessonTitle(lesson, withIcon: false)} · {lesson.StartTimeString}", lesson.StudentNotes, lesson.Files, "שמירה");
        if (result == null) return;

        var original = lesson.Files ?? new List<LessonFile>();
        bool noteChanged = result.Note != (lesson.StudentNotes ?? "").Trim();
        bool filesChanged = result.Added.Count > 0 || result.Kept.Count != original.Count;
        if (!noteChanged && !filesChanged) return;

        bool noteFailed = false, filesFailed = false;
        using (Popups.Busy(result.Added.Count > 0 ? "שומר ומעלה קבצים..." : "שומר..."))
        {
            if (noteChanged)
            {
                try
                {
                    var updateData = new Dictionary<string, object> { { "StudentNotes", result.Note } };
                    if (lesson.IsRecurring && !string.IsNullOrEmpty(lesson.RecurringId))
                        await FirebaseService.Db.Child("RecurringLessons").Child(lesson.RecurringId).PatchAsync(updateData);
                    else if (!string.IsNullOrEmpty(lesson.Id))
                        await FirebaseService.Db.Child("Lessons").Child(lesson.Id).PatchAsync(updateData);

                    string who = lesson.KidId != null ? $"{lesson.StudentName} ({_studentName})" : _studentName;
                    await SendNotificationEmail($"עדכון הערה: {who}",
                        $"התלמיד/ה {who} עדכן/ה את ההערה לשיעור ב-{lesson.DateString} ({lesson.StartTimeString}):\n\n\"{result.Note}\"");
                }
                catch (Exception ex)
                {
                    AppLog.Error("HandleNotesAndFiles/note", ex);
                    noteFailed = true;
                }
            }
            if (filesChanged) filesFailed = !await SaveLessonFiles(lesson, result.Kept, result.Added);
            await ReloadSchedule();
        }

        if (noteFailed || filesFailed)
        {
            string what = noteFailed && filesFailed ? "ההערה והקבצים לא נשמרו" : noteFailed ? "ההערה לא נשמרה" : "הקבצים לא נשמרו";
            await Popups.ShowAlert("שגיאה", $"{what}. אנא נסה שוב.", "סגור");
            return;
        }
        await Popups.ShowAlert("נשמר", "אופק יקבל הודעה על השינוי.", "אישור");
    }

    /// <summary>
    /// פתיחת שיעור מ"השיעורים שלי": עוברים ליום שלו ביומן ופותחים אותו כאילו לחצו עליו כאן
    /// (ביטול, העברה, קבצים, הערה - הכל כרגיל).
    /// </summary>
    public async Task OpenLesson(ScheduleEntry lesson)
    {
        _currentSelectedDate = DateTime.Parse(lesson.DateString);
        UpdateWeekDisplay();
        GenerateDaysBar();
        await EnsureWeekLoaded(_currentSelectedDate);
        var match = EntriesFor(_currentSelectedDate).FirstOrDefault(l => SameLesson(l, lesson)) ?? lesson;
        OnLessonTapped(match);
    }

    /// <summary>רק בוחר את היום (לפני המעבר לטאב, כדי שהטעינה בחזרה ליומן תהיה של השבוע הנכון).</summary>
    public void SelectDate(DateTime date)
    {
        _currentSelectedDate = date.Date;
        UpdateWeekDisplay();
        GenerateDaysBar();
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

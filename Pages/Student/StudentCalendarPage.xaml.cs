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
    // המחיר של כל אורך שיעור לתלמיד הזה (מהשרת). null - המורה לא הגדיר מחירים.
    private Dictionary<int, decimal>? _prices;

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
        TodayChip.OnTap(() => { if (_currentSelectedDate.Date != IsraelTime.Today) OnTodayClicked(null, EventArgs.Empty); });
        _studentName = studentName;
        _studentEmail = studentEmail;

        _currentSelectedDate = IsraelTime.Today;
        UpdateWeekDisplay();
        GenerateDaysBar();
        CalendarSwipe.Attach(this, CalendarHeader, SlotsScroll, Popups, MoveDays);
        // ☰ ותפריט הצד, כמו בשאר המסכים של התלמיד
        TopRow.Add(StudentMenu.Burger(this, Popups), 0, 0);
        // משמאל: אייקון הפרופיל. שני הצדדים באותו רוחב כדי שהחודש יישאר באמצע.
        TopRow.ColumnDefinitions[0].Width = new GridLength(56);
        TopRow.ColumnDefinitions[2].Width = new GridLength(56);
        var profile = StudentMenu.ProfileButton(this);
        profile.HorizontalOptions = LayoutOptions.End;
        profile.VerticalOptions = LayoutOptions.Center;
        TopRow.Add(profile, 2, 0);
        // הסרגל ברוחב מלא וצמוד למעלה, כמו בשאר המסכים (Theme.FloatingBar)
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
        }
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

    /// <summary>הפרופיל והיומן נטענים במקביל (לא אחד אחרי השני).</summary>
    private async Task LoadLessonsFromCloud()
    {
        // חזרה לטאב: בונים את השעות מחדש רק אם משהו השתנה. קודם כל חזרה בנתה את כל המשבצות פעמיים (תקיעה) ומחקה את השעה שנבחרה.
        var profile = LoadProfile();
        var schedule = ReloadSchedule(force: false);
        await Task.WhenAll(profile, schedule);
        if ((profile.Result && !schedule.Result) || TimeSlotsLayout.Children.Count == 0) GenerateTimeSlots();
    }

    private string? _profileSig, _scheduleSig;

    /// <returns>true אם הפרופיל השתנה מהפעם הקודמת.</returns>
    private async Task<bool> LoadProfile()
    {
        try
        {
            string uid = FirebaseService.CurrentUid;
            var updatedStudent = uid == null ? null : await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
            if (updatedStudent != null)
            {
                string sig = Newtonsoft.Json.JsonConvert.SerializeObject(updatedStudent);
                if (sig == _profileSig) return false;
                _profileSig = sig;
                _profile = updatedStudent;
                _studentName = updatedStudent.FullName;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentCalendar.LoadProfile", ex);
        }
        return false;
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
        if (result.Prices != null) _prices = result.Prices;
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
    /// <param name="force">false (חזרה לטאב): אם היומן לא השתנה - לא בונים את השעות מחדש.</param>
    /// <returns>true אם השעות נבנו מחדש.</returns>
    private async Task<bool> ReloadSchedule(bool force = true)
    {
        var (from, to) = RangeFor(_currentSelectedDate);
        if (!_loadedWeeks.Contains(WeekStart(_currentSelectedDate)))
        {
            GenerateTimeSlots(); // מציג "טוען..." רק אם אין מה להציג
        }

        try
        {
            var result = await CloudFunctions.GetSchedule(from, to);
            string sig = $"{from:yyyyMMdd}-{to:yyyyMMdd}|{Newtonsoft.Json.JsonConvert.SerializeObject(result)}";
            if (!force && sig == _scheduleSig && _loadedWeeks.Contains(WeekStart(_currentSelectedDate))) return false;
            _scheduleSig = sig;
            _days.Clear();
            _loadedWeeks.Clear();
            _vacations.Clear(); // חופשה שנמחקה בינתיים נעלמת
            ApplySchedule(result, from, to);
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentCalendar.ReloadSchedule", ex);
            await Popups.ShowAlert("היומן לא נטען", ex is CloudFunctionException ? ex.Message : "בדקו את החיבור ונסו שוב.", "סגירה");
        }

        GenerateTimeSlots();
        return true;
    }

    private async Task EnsureWeekLoaded(DateTime date)
    {
        if (_loadedWeeks.Contains(WeekStart(date)))
        {
            ShowDay();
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
            await Popups.ShowAlert("היומן לא נטען", ex is CloudFunctionException ? ex.Message : "בדקו את החיבור ונסו שוב.", "סגירה");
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
        UpdateDayBar();
    }

    private static readonly string[] HebrewDays = { "ראשון", "שני", "שלישי", "רביעי", "חמישי", "שישי", "שבת" };

    /// <summary>
    /// שורת היום מתחת לשבוע: "יום רביעי, 16 בדצמבר" משמאל, ומימין "היום" - כפתור עם מסגרת כשנבחר יום אחר,
    /// ובלי מסגרת (רק סימון, לא לחיץ) כשנמצאים על היום. אותו גודל בשני המצבים, כך שהשעות לא זזות.
    /// </summary>
    private void UpdateDayBar()
    {
        var d = _currentSelectedDate.Date;
        bool isToday = d == IsraelTime.Today;
        DayLabel.Text = $"יום {HebrewDays[(int)d.DayOfWeek]}, {d.Day} ב{d.ToString("MMMM", Hebrew)}";
        DayLabel.TextColor = Theme.TextMuted;
        TodayChipIcon.TextColor = Theme.ButtonText;
        TodayChipText.TextColor = Theme.ButtonText;

        // המסגרת של "היום" מופיעה / נעלמת בדהייה כשעוברים מהיום ליום אחר (ולהפך)
        double target = isToday ? 0 : 1;
        void Paint(double v)
        {
            TodayChip.Stroke = Theme.ChipBorder.WithAlpha((float)(Theme.ChipBorder.Alpha * v));
            TodayChip.BackgroundColor = Theme.Surface.WithAlpha((float)(Theme.Surface.Alpha * v));
        }
        TodayChip.AbortAnimation("chip");
        if (_chipLevel is double from && from != target)
            TodayChip.Animate("chip", new Animation(v => { _chipLevel = v; Paint(v); }, from, target, Easing.CubicOut), length: 260);
        else { _chipLevel = target; Paint(target); }
    }

    private double? _chipLevel; // 1 = כפתור עם מסגרת, 0 = רק סימון (נמצאים על היום)

    /// <summary>סרגל הימים: אות היום + התאריך. נבחר = כחול כהה, היום = נקודה, שבת = מעומעם.</summary>
    // סרגל הימים: באותו שבוע רק צובעים מחדש (בנייה של 7 ימים מחדש בכל החלקה תקעה אותה)
    private DateTime _barWeek;
    private string? _barSig;
    private readonly List<(Border Pill, Label Name, Label Num, Border Dot)> _barPills = new();

    // צל צמוד לימים בשורה העליונה: הצל הרגיל של כרטיס (10) רחב מהמקום שיש לו ונחתך בקו בקצה השורה
    private static Shadow DayShadow => new() { Brush = new SolidColorBrush(Color.FromArgb("#141E3C")), Opacity = 0.08f, Radius = 6, Offset = new Point(0, 2) };

    private void GenerateDaysBar()
    {
        string[] days = { "א׳", "ב׳", "ג׳", "ד׳", "ה׳", "ו׳", "ש׳" };
        DateTime weekStart = WeekStart(_currentSelectedDate);
        DateTime today = IsraelTime.Today;
        string sig = string.Join(",", Enumerable.Range(0, 7).Select(i => VacationOn(weekStart.AddDays(i)) != null ? "v" : "-")) + today.ToString("yyyyMMdd") + Theme.Key;
        bool rebuild = weekStart != _barWeek || sig != _barSig || _barPills.Count != 7 || DaysGrid.Children.Count != 7;
        if (rebuild)
        {
            DaysGrid.Children.Clear();
            _barPills.Clear();
            _barWeek = weekStart;
            _barSig = sig;
        }

        for (int i = 0; i < 7; i++)
        {
            DateTime date = weekStart.AddDays(i);
            bool selected = date == _currentSelectedDate.Date;
            bool saturday = i == 6;
            bool vacation = !saturday && VacationOn(date) != null;
            Color fg = selected ? Theme.OnPrimary : saturday ? Theme.TextFaint : vacation ? VacationText : Theme.ButtonText;

            if (rebuild)
            {
                var name = new Label { Text = days[i], FontSize = Theme.FontCaption, HorizontalTextAlignment = TextAlignment.Center };
                var num = new Label { Text = date.Day.ToString(), FontSize = 17, HorizontalTextAlignment = TextAlignment.Center };
                // נקודה מתחת להיום (Border ולא BoxView: באנדרואיד BoxView עם פינות מעוגלות מצויר כריבוע שחור)
                var dot = new Border
                {
                    WidthRequest = 6, HeightRequest = 6, Margin = new Thickness(0, 2, 0, 0),
                    StrokeThickness = 0,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
                    Opacity = date == today ? 1 : 0,
                    HorizontalOptions = LayoutOptions.Center
                };
                var pill = new Border
                {
                    StrokeThickness = 0,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                    // מקום מעל ומתחת: הצל של היום לא נחתך בקצה השורה (אחרת נראה כמו קו צמוד לימים)
                    Margin = new Thickness(2, 12, 2, 12),
                    Content = new VerticalStackLayout { Spacing = 0, Padding = new Thickness(0, 6, 0, 4), Children = { name, num, dot } }
                };
                int dayIndex = i;
                pill.OnTap(() => OnDayClicked(dayIndex));
                DaysGrid.Add(pill, i, 0);
                _barPills.Add((pill, name, num, dot));
            }

            var (p, n, d, o) = _barPills[i];
            n.TextColor = fg;
            d.TextColor = fg;
            o.BackgroundColor = selected ? Theme.OnPrimary : Theme.Primary;
            p.BackgroundColor = selected ? Theme.Primary : saturday ? Colors.Transparent : vacation ? VacationBg : Theme.Surface;
            p.Background = selected ? Theme.HeroBrush : null;
            // היום הנבחר מלא עם צל צמוד, ימים רגילים מורמים בצל רך, שבת שטוחה
            p.Shadow = selected ? Theme.ButtonShadow : saturday || Theme.CardShadow == null ? null : DayShadow;
        }
    }

    private void OnDayClicked(int clickedDayOfWeek)
    {
        int currentDayOfWeek = (int)_currentSelectedDate.DayOfWeek;
        int difference = clickedDayOfWeek - currentDayOfWeek;
        if (difference == 0) return;
        _currentSelectedDate = _currentSelectedDate.AddDays(difference);

        UpdateWeekDisplay();
        GenerateDaysBar();
        ShowDay(); // אותו שבוע - כבר טעון (ומהשמור, אם היום כבר נבנה)
        _ = CalendarSwipe.SoftIn(SlotsScroll, difference > 0 ? 1 : -1);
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
        // תלמיד: רק ימים שאפשר לקבוע בהם (לא ימים שעברו ולא שבת)
        DateTime today = IsraelTime.Today;
        var picked = await DayPickerSheet.Pick(Popups, _currentSelectedDate, d => d >= today && d.DayOfWeek != DayOfWeek.Saturday);
        if (picked is DateTime chosen) await GoToDate(chosen);
    }

    /// <summary>כפתור "היום" - חזרה ליום הנוכחי.</summary>
    /// <summary>"היום": קפיצה ליום של היום, והשעות (וסרגל הימים, אם עוברים שבוע) נכנסים בהחלקה מהכיוון של היום.</summary>
    private async void OnTodayClicked(object? sender, EventArgs e)
    {
        var from = _currentSelectedDate.Date;
        var today = IsraelTime.Today;
        if (from == today) return;
        int dir = today > from ? 1 : -1;
        bool otherWeek = WeekStart(today) != WeekStart(from);
        _currentSelectedDate = today;
        UpdateWeekDisplay();
        GenerateDaysBar();
        if (otherWeek) _ = CalendarSwipe.SoftIn(DaysGrid, dir);
        _ = CalendarSwipe.SoftIn(SlotsScroll, dir);
        await EnsureWeekLoaded(_currentSelectedDate);
    }

    private static Color VacationBg => Theme.VacationBg;
    private static Color VacationText => Theme.TextMuted;

    /// <summary>יום חסום (חופשה של המורה): רק "לא ניתן לקבוע שיעורים" וממתי אפשר שוב - בלי סיבה ובלי ההערה.</summary>
    private static View VacationDay(Vacation v)
    {
        DateTime reopen = v.ToDate.AddDays(1);
        if (reopen.DayOfWeek == DayOfWeek.Saturday) reopen = reopen.AddDays(1);
        string range = v.From == v.To ? $"ב-{v.RangeText}" : $"מ-{v.RangeText}";
        var icon = Theme.Icon("event_busy", VacationText, 40);
        icon.HorizontalOptions = LayoutOptions.Center;
        var stack = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                icon,
                new Label { Text = "לא ניתן לקבוע שיעורים", FontSize = 19, FontAttributes = FontAttributes.None, TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center },
                new Label { Text = $"היומן סגור {range}.\nאפשר לקבוע שוב מ-{reopen.Day}.{reopen.Month}.", FontSize = Theme.FontSmall, TextColor = VacationText, HorizontalTextAlignment = TextAlignment.Center }
            }
        };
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
    // ---------------- השעות של היום: נבנות פעם אחת ונשמרות ----------------
    // בניית כל המשבצות של יום (עשרות רכיבים) תקעה כל החלקה בין ימים. לכן כל יום שנבנה נשמר
    // (ברכיב מוסתר שנמצא במסך, כך שגם החלק של אנדרואיד כבר מוכן), והימים הסמוכים נבנים מראש ברקע אחרי ההחלקה.
    // כל שינוי בנתונים (GenerateTimeSlots) מוחק את מה שנשמר ובונה מחדש.
    private VerticalStackLayout? _stash;
    private readonly Dictionary<DateTime, (VerticalStackLayout Box, List<(TimeSpan Start, TimeSpan End)>? Busy, DateTime BuiltAt)> _days2 = new();
    private DateTime? _shownDay;      // היום שמוצג עכשיו, אם אפשר לשמור אותו
    private int _prefetchToken;

    /// <summary>בונה מחדש את היום המוצג (הנתונים השתנו): מוחק את כל הימים השמורים.</summary>
    private void GenerateTimeSlots()
    {
        _days2.Clear();
        _stash?.Children.Clear();
        _shownDay = null;
        ShowDay();
    }

    /// <summary>מציג את היום הנבחר: מהשמור אם יש, אחרת בונה. אחר כך מכין ברקע את הימים הסמוכים.</summary>
    private void ShowDay()
    {
        HideSlotCta();
        DateTime date = _currentSelectedDate.Date;

        // אותו יום כבר מוצג (ונבנה מהנתונים הנוכחיים) - אין מה לבנות
        if (_shownDay == date && TimeSlotsLayout.Children.Count > 0) { PrefetchAround(date); return; }

        // היום שמוצג עכשיו חוזר לשמור (בלי לבנות אותו שוב כשחוזרים אליו)
        if (_shownDay is DateTime shown && shown != date && EnsureStash() is { } stash)
        {
            var box = new VerticalStackLayout { Spacing = 0 };
            var views = TimeSlotsLayout.Children.ToList();
            TimeSlotsLayout.Children.Clear();
            foreach (var v in views) box.Children.Add(v);
            stash.Children.Add(box);
            if (_days2.TryGetValue(shown, out var old)) { stash.Children.Remove(old.Box); }
            _days2[shown] = (box, _busyToday, _days2.TryGetValue(shown, out var o2) ? o2.BuiltAt : DateTime.UtcNow);
        }
        else TimeSlotsLayout.Children.Clear();
        _shownDay = null;

        if (_days2.TryGetValue(date, out var saved) && DateTime.UtcNow - saved.BuiltAt < TimeSpan.FromMinutes(3))
        {
            var views = saved.Box.Children.ToList();
            saved.Box.Children.Clear();
            _stash?.Children.Remove(saved.Box);
            foreach (var v in views) TimeSlotsLayout.Children.Add(v);
            _busyToday = saved.Busy ?? new();
            _days2[date] = (saved.Box, saved.Busy, saved.BuiltAt); // הקופסה ריקה עכשיו; מתמלאת שוב כשעוזבים את היום
        }
        else
        {
            if (_days2.Remove(date, out var stale)) _stash?.Children.Remove(stale.Box);
            BuildDay(date, TimeSlotsLayout, out var busy);
            _busyToday = busy ?? new();
            if (Cacheable(date)) _days2[date] = (new VerticalStackLayout { Spacing = 0 }, busy, DateTime.UtcNow);
        }
        if (Cacheable(date)) _shownDay = date;
        TrimDays(date);
        PrefetchAround(date);
    }

    /// <summary>שומרים רק יום שהנתונים שלו טעונים, ולא בזמן העברת שיעור.</summary>
    private bool Cacheable(DateTime date) => _moving == null && _loadedWeeks.Contains(WeekStart(date));

    /// <summary>הרכיב המוסתר שבו נשמרים הימים (בתוך המסך, כדי שהחלק של אנדרואיד ייבנה מראש).</summary>
    private VerticalStackLayout? EnsureStash()
    {
        if (_stash != null) return _stash;
        if (Content is not Grid root) return null;
        _stash = new VerticalStackLayout { IsVisible = false, InputTransparent = true };
        Grid.SetRow(_stash, 2);
        root.Children.Insert(0, _stash);
        return _stash;
    }

    /// <summary>שומרים רק את הימים הקרובים ליום המוצג.</summary>
    private void TrimDays(DateTime around)
    {
        foreach (var d in _days2.Keys.Where(d => Math.Abs((d - around).TotalDays) > 3).ToList())
        {
            _stash?.Children.Remove(_days2[d].Box);
            _days2.Remove(d);
        }
    }

    /// <summary>אחרי שההחלקה נגמרת: בונים ברקע את היום הבא ואת הקודם (אחד בכל פעם, כדי לא לתקוע).</summary>
    private void PrefetchAround(DateTime date)
    {
        int token = ++_prefetchToken;
        var targets = new[] { date.AddDays(1), date.AddDays(-1) };
        int delay = 320;
        foreach (var d in targets)
        {
            var day = d;
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(delay), () =>
            {
                if (token != _prefetchToken || _currentSelectedDate.Date != date) return; // המשתמש כבר עבר יום
                if (!Cacheable(day) || _days2.ContainsKey(day) || EnsureStash() is not { } stash) return;
                try
                {
                    var box = new VerticalStackLayout { Spacing = 0 };
                    stash.Children.Add(box);
                    BuildDay(day, box, out var busy);
                    _days2[day] = (box, busy, DateTime.UtcNow);
                }
                catch (Exception ex) { AppLog.Error("StudentCalendar.Prefetch", ex); }
            });
            delay += 140;
        }
    }

    /// <summary>בונה את השעות של יום אחד לתוך target (busyOut = השעות התפוסות ביום, בשביל בחירת אורך השיעור).</summary>
    private void BuildDay(DateTime date, Layout target, out List<(TimeSpan Start, TimeSpan End)>? busyOut)
    {
        busyOut = null;

        if (date.DayOfWeek == DayOfWeek.Saturday)
        {
            target.Children.Add(EmptyDay("weekend", "שבת - אין שיעורים היום"));
            return;
        }

        if (!_loadedWeeks.Contains(WeekStart(date)))
        {
            target.Children.Add(new OfekTutor.Controls.GradientSpinner { Margin = new Thickness(0, 80, 0, 0) });
            return;
        }

        // שעות היומן והגבלות הקביעה לפי ההגדרות של המורה (מגיעות מהשרת עם היומן)
        var rules = ScheduleRules.Current;
        TimeSpan firstSlot = rules.FirstSlot;
        TimeSpan lastSlot = rules.LastSlot(date.DayOfWeek);

        var todaysLessons = EntriesFor(date);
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
        bool pastDay = date.Date < today;
        bool tooFar = date.Date > today.AddDays(rules.MaxDaysAhead);

        string selectedKey = date.ToString("yyyy-MM-dd");
        if (_waitlistDates.Contains(selectedKey))
        {
            DateTime waitDate = date.Date;
            string waitText = _waitlistTimes.TryGetValue(selectedKey, out var wt)
                ? $"נרשמת לרשימת ההמתנה לשעה {wt.Start} ({DurationText(wt.Duration)}) - נודיע לך כשהיא תתפנה. (לחיצה להסרה)"
                : "נרשמת לרשימת ההמתנה ליום הזה - נודיע לך אם יתפנה מקום. (לחיצה להסרה)";
            target.Children.Add(Theme.Banner("notifications_active", waitText,
                Theme.WarningSoft, Theme.Warning, async () => await LeaveWaitlist(waitDate)));
        }

        // ---- השיעורים שלי ----
        var mine = todaysLessons.Where(l => l.IsMine).OrderBy(l => l.StartTimeString).ToList();
        if (mine.Count > 0)
        {
            target.Children.Add(Theme.SectionLabel(mine.Count == 1 && mine[0].KidId == null ? "השיעור שלי" : "השיעורים שלי"));
            foreach (var lesson in mine)
            {
                var meta = new List<View> { Theme.Meta("schedule", $"{lesson.DurationMinutes} דקות", Theme.CardMeta) };
                if (lesson.Pending) meta.Insert(0, Theme.Meta("hourglass_top", lesson.MoveFrom != null ? $"העברה מ-{lesson.MoveFrom} · ממתין לאישור" : "ממתין לאישור של אופק", Theme.Warning));
                if (lesson.IsRecurring) meta.Add(Theme.Meta("repeat", "קבוע", Theme.CardMeta));
                else if (lesson.RecurringRequested) meta.Add(Theme.Meta("hourglass_top", "בקשה לשיעור קבוע", Theme.CardMeta));
                if (lesson.IsOnline) meta.Add(Theme.Meta("videocam", "אונליין", Theme.CardMeta));
                if (lesson.FileCount > 0) meta.Add(Theme.Meta("attach_file", lesson.FileCount.ToString(), Theme.CardMeta));
                // נקבע עכשיו בתוך חלון "אי אפשר לבטל": אפשר בכל זאת לבטל/לשנות עוד כמה דקות (נרשם בטעות).
                // שיעור רחוק יותר - אפשר לבטל ממילא, אז לא מציגים את זה.
                int graceLeft = GraceMinutesLeft(lesson);
                if (!lesson.Pending && graceLeft > 0 && InsideNoCancelWindow(lesson)) meta.Add(Theme.Meta("undo", $"אפשר לבטל עוד {graceLeft} דק'", Theme.CardMeta));
                string title = (lesson.KidId != null ? $"{lesson.StudentName} · " : "") + (lesson.Subject ?? "שיעור");
                var card = Theme.LessonCard(title, lesson.StartTimeString, meta);
                card.Margin = new Thickness(0, 0, 0, 8);
                var lessonForTap = lesson;
                card.OnTap(() => OnLessonTapped(lessonForTap));
                target.Children.Add(card);
            }
        }

        // ---- חופשה של המורה ----
        if (!pastDay && VacationOn(date) is Vacation vac)
        {
            target.Children.Add(VacationDay(vac));
            return;
        }

        // ---- יום שאי אפשר לקבוע בו ----
        if (pastDay || tooFar || (hasLessonToday && _moving == null))
        {
            string text = pastDay ? "היום הזה כבר עבר."
                : tooFar ? $"אפשר לקבוע עד {rules.MaxDaysAhead} ימים מראש."
                : IsFamily ? "לכל הילדים כבר יש שיעור ביום הזה." : "כבר יש לך שיעור ביום הזה.";
            if (mine.Count == 0) target.Children.Add(EmptyDay(pastDay ? "history" : "event_busy", text));
            else target.Children.Add(new Label { Text = text, FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, Margin = new Thickness(2, 8) });
            return;
        }

        // ---- השעות: פנוי / תפוס, לפי חלקי היום ----
        // כל שיעור/חסימה תופסים את הזמן שלהם + ההפסקה (TotalBlockedMinutes)
        var busy = todaysLessons.Select(l =>
        {
            var start = TimeSpan.Parse(l.StartTimeString);
            return (Start: start, End: start.Add(TimeSpan.FromMinutes(l.TotalBlockedMinutes)));
        }).ToList();
        busyOut = busy;

        // בוקר / צהריים / ערב - כל אחד בשורה משלו, 4 שעות בשורה, רק השעות הפנויות (כל חצי שעה).
        // לחיצה על שעה בוחרת אותה, והכפתור למטה ("קביעת שיעור ב-18:00") ממשיך לקביעה / להעברה.
        var groups = new (string Title, string Icon, Color IconColor, TimeSpan From, TimeSpan To)[]
        {
            ("בוקר", "wb_sunny", Theme.TextMuted, TimeSpan.Zero, new TimeSpan(12, 0, 0)),
            ("צהריים", "light_mode", Theme.TextMuted, new TimeSpan(12, 0, 0), new TimeSpan(17, 0, 0)),
            ("ערב", "dark_mode", Theme.TextMuted, new TimeSpan(17, 0, 0), new TimeSpan(24, 0, 0))
        };
        int moveMinutes = 60; // גם בהעברה: כל זמן שנכנס בו שיעור של שעה (את האורך בוחרים מחדש אחרי הלחיצה)
        var sections = new VerticalStackLayout { Spacing = 0 };
        int freeCount = 0;
        foreach (var (title, icon, iconColor, from, to) in groups)
        {
            var wrap = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
            for (int i = 0; i < 4; i++) wrap.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            int inGroup = 0;
            void Place(View v) { if (inGroup % 4 == 0) wrap.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); wrap.Add(v, inGroup % 4, inGroup / 4); inGroup++; }

            foreach (var t in StudentSlotTimes(firstSlot, lastSlot, rules.SlotMinutes))
            {
                if (t < from || t >= to) continue;
                // היום: שעות שכבר עברו לא מוצגות. כל השאר אפשר לבקש (שיעור לאותו יום צריך אישור של המורה)
                if (date.Date == today && t <= nowTime) continue;

                string timeStr = t.ToString(@"h\:mm");
                string valueStr = t.ToString(@"hh\:mm");
                if (valueStr == movingFrom)
                {
                    // המקום הנוכחי של השיעור שמעבירים
                    var here = SlotChip(timeStr, selected: true);
                    here.Opacity = 0.5;
                    Place(here);
                    continue;
                }
                // שעה תפוסה לא מוצגת - גם אם אפילו שיעור של שעה שמתחיל כאן (+ ההפסקה) היה נתקע בשיעור הבא
                if (!Fits(busy, t, moveMinutes, rules.BreakMinutes)) continue;

                freeCount++;
                var chip = SlotChip(timeStr);
                chip.OnTap(() => PickSlot(chip, valueStr, timeStr));
                Place(chip);
            }
            // כל חלק ביום: כותרת (אייקון + שם) ומתחתיה השעות, בלי מסגרת
            var inner = new VerticalStackLayout { Spacing = 0 };
            inner.Children.Add(new HorizontalStackLayout
            {
                Spacing = 5, Margin = new Thickness(2, 9, 2, inGroup > 0 ? 8 : 9),
                Children =
                {
                    Theme.Icon(icon, iconColor, 19),
                    new Label { Text = inGroup > 0 ? title : $"{title} · אין שעות פנויות", FontSize = 14, TextColor = Theme.TextMuted, VerticalOptions = LayoutOptions.Center }
                }
            });
            if (inGroup > 0) inner.Children.Add(wrap);
            sections.Children.Add(new Border
            {
                BackgroundColor = Colors.Transparent,   // בלי מסגרת לכל חלק ביום - רק הכותרת (בוקר / צהריים / ערב)
                StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                Padding = new Thickness(0), Margin = new Thickness(0, 10, 0, 0),
                Content = inner
            });
        }

        // התאריך כבר מופיע בשורת היום שמעל השעות (DayBar), אז כאן רק השעות עצמן
        if (freeCount > 0) target.Children.Add(sections);
        else target.Children.Add(Theme.Banner("event_busy", "אין שעות פנויות ביום הזה.", Theme.PrimarySoft, Theme.PrimaryText));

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
                        new Label { Text = "כניסה לרשימת המתנה", FontSize = 14, FontAttributes = FontAttributes.None, TextColor = Theme.Warning, VerticalOptions = LayoutOptions.Center }
                    }
                }
            };
            button.OnTap(async () => await ShowWaitlistSheet());
            target.Children.Add(new VerticalStackLayout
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
    // ---------------- בחירת שעה + הכפתור למטה ----------------
    private Border? _slotCta;
    private Label? _slotCtaText;
    private Label? _slotCtaIcon;
    private Border? _pickedChip;
    private string? _pickedValue;

    private void HideSlotCta()
    {
        if (_pickedChip != null) PaintChip(_pickedChip, false); // המשבצות נשמרות - לא משאירים אחת צבועה
        _pickedChip = null;
        _pickedValue = null;
        if (_slotCta != null) _slotCta.IsVisible = false;
        TimeSlotsLayout.Padding = new Thickness(16, 8, 16, 24);
    }

    /// <summary>לחיצה על שעה: מסמנים אותה ומציגים למטה "קביעת שיעור ב-18:00" (או "העברה ל-18:00").</summary>
    private void PickSlot(Border chip, string value, string shown)
    {
        // לחיצה נוספת על אותה שעה מבטלת את הבחירה
        if (chip == _pickedChip) { HideSlotCta(); return; }
        if (_pickedChip != null) PaintChip(_pickedChip, false);
        PaintChip(chip, true);
        _pickedChip = chip;
        _pickedValue = value;

        // הכפתור יושב בשכבה החיצונית של המסך (שתמיד ממלאת אותו), צמוד למטה מעל סרגל הטאבים,
        // ולא בשורה של רשימת השעות: שם הוא עלה למעלה כשהיו מעט שעות.
        if (_slotCta == null && Content is Grid root)
        {
            _slotCtaIcon = Theme.Icon("event_available", Colors.White, 20);
            _slotCtaText = new Label { FontSize = 16, TextColor = Colors.White, VerticalOptions = LayoutOptions.Center };
            _slotCta = new Border
            {
                Background = Theme.HeroBrush,
                StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                Shadow = Theme.ButtonShadow,
                Padding = new Thickness(14), Margin = new Thickness(16, 0, 16, 12),
                VerticalOptions = LayoutOptions.End,
                Content = new HorizontalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, Children = { _slotCtaIcon, _slotCtaText } }
            };
            _slotCta.OnTap(() =>
            {
                if (_pickedValue is not { } v) return;
                if (_moving != null) OnMoveTargetTapped(v); else OnFreeSlotTapped(v);
            });
            // לפני החלונות הקופצים, כדי שהם ימשיכו להופיע מעליו
            root.Children.Insert(Math.Max(0, root.Children.IndexOf(Popups)), _slotCta);
        }
        if (_slotCta == null) return;
        _slotCtaIcon!.Text = _moving != null ? "swap_horiz" : "event_available";
        _slotCtaText!.Text = _moving != null ? $"העברה ל-{shown}" : $"קביעת שיעור ב-{shown}";
        _slotCta.IsVisible = true;
        TimeSlotsLayout.Padding = new Thickness(16, 8, 16, 90); // שהכפתור לא יסתיר את השעות האחרונות
    }

    private static void PaintChip(Border chip, bool selected)
    {
        Color sel = Theme.HeroOnNavy && !Theme.Graphite ? Color.FromArgb("#1F2D5C") : Theme.Primary;
        chip.BackgroundColor = selected ? sel : Theme.Surface;
        chip.Stroke = selected ? sel : Theme.ChipBorder;
        chip.StrokeThickness = selected || Theme.Dark ? 1.2 : 0;
        chip.Shadow = selected ? Theme.ButtonShadow : Theme.CardShadow;
        if (chip.Content is Label l) l.TextColor = selected ? Theme.OnPrimary : Theme.Text;
    }

    private static Border SlotChip(string text, bool selected = false) => new()
    {
        BackgroundColor = selected ? Theme.Primary : Theme.Surface,
        Stroke = selected ? Theme.Primary : Theme.ChipBorder,
        StrokeThickness = selected || Theme.Dark ? 1.2 : 0,   // בבהיר הצל מפריד, בלי מסגרת
        Shadow = selected ? Theme.ButtonShadow : Theme.CardShadow,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Padding = new Thickness(0, 11),
        Content = new Label
        {
            Text = text, FontSize = 16,
            TextColor = selected ? Theme.OnPrimary : Theme.Text,
            FontAttributes = selected ? FontAttributes.None : FontAttributes.None,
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
    /// <summary>"השיעור שלי" / "השיעור הקבוע של נועה".</summary>
    private static string LessonTitle(ScheduleEntry lesson, bool withIcon = false)
    {
        string whose = lesson.KidId != null ? $"של {lesson.StudentName}" : "שלי";
        return lesson.IsRecurring ? $"השיעור הקבוע {whose}" : $"השיעור {whose}";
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

    /// <summary>מסך 3 של הקביעה: סיכום כל מה שנבחר לפני שקובעים. true = לקבוע.</summary>
    private async Task<bool> ShowBookingSummary(DateTime date, string time, BookingChoice c, NoteFilesResult extras,
                                                string title = "סיכום קביעת שיעור", string book = "קביעת השיעור")
    {
        var preview = new ScheduleEntry
        {
            DateString = date.ToString("yyyy-MM-dd"), StartTimeString = time, DurationMinutes = c.Duration,
            Subject = c.Subject, IsOnline = c.Online, KidId = c.KidId, StudentName = c.KidName,
            StudentNotes = string.IsNullOrWhiteSpace(extras.Note) ? null : extras.Note, RecurringRequested = c.Weekly
        };
        var names = extras.Kept.Select(f => f.Name ?? "").Concat(extras.Added.Select(f => f.FileName)).ToList();
        var card = LessonDetailsView.Card(preview, withSubject: true, fileNames: names);
        string? picked = await Popups.ShowDetailsSheet(title, card, "חזרה", new PopupAction(book, Theme.Primary, Colors.White, "event_available"));
        return picked == book;
    }

    private async void OnFreeSlotTapped(string slotTimeStr)
    {
        DateTime targetDate = _currentSelectedDate.Date;
        string targetDateStr = targetDate.ToString("yyyy-MM-dd");

        // בחשבון משפחתי: רק ילדים שאין להם עדיין שיעור ביום הזה
        var kids = new List<KeyValuePair<string, KidModel>>();
        if (IsFamily)
        {
            var busyKids = EntriesFor(targetDate).Where(l => l.IsMine && l.KidId != null).Select(l => l.KidId).ToHashSet();
            kids = Kids.Where(k => !busyKids.Contains(k.Key)).ToList();
            if (Kids.Count == 0) { await Popups.ShowAlert("אין ילדים בחשבון", "כדי לקבוע שיעור, הוסיפו את הילדים ב\"פרופיל\".", "הבנתי"); return; }
            if (kids.Count == 0) { await Popups.ShowAlert("לא ניתן לקבוע", "לכל הילדים כבר יש שיעור ביום הזה.", "הבנתי"); return; }
        }

        var lengths = AvailableLengths(targetDate, slotTimeStr);
        BookingChoice choice = await DefaultChoice(kids, lengths);
        NoteFilesResult? extras = null;
        while (true)
        {
            // מסך 1: ילד, משך, מקצוע, פרונטלי/אונליין
            var picked = await AskBookingOptions(targetDate, slotTimeStr, kids, lengths, choice, showWeekly: targetDate != IsraelTime.Today);
            if (picked == null) return;
            choice = picked;

            // בדיקה מוקדמת ברקע, בזמן שממלאים הערות
            Task<string?> availabilityCheck = CheckSlotAvailable(targetDate, slotTimeStr, choice.Duration, choice.KidId);

            // מסך 2: הערה וקבצים (הקבצים עולים אחרי שהשיעור נקבע). "חזרה" - למסך 1.
            // מסך 3: סיכום של כל מה שנבחר. "חזרה" - להערות וקבצים (עם מה שכבר נכתב וצורף).
            bool confirmed = false;
            while (true)
            {
                var n = await Popups.ShowNoteAndFiles("הערות וקבצים (לא חובה)", "יש חומר שתרצו שנעבור עליו? אפשר לכתוב או לצרף דף עבודה",
                                                      extras?.Note, null, "המשך", "חזרה", extras?.Added);
                if (n == null) break;
                extras = n;
                if (await ShowBookingSummary(targetDate, slotTimeStr, choice, extras)) { confirmed = true; break; }
            }
            if (!confirmed || extras == null) continue;

            string? unavailableReason;
            using (Popups.Busy("בודק שהשעה פנויה...")) unavailableReason = await availabilityCheck;
            if (unavailableReason != null)
            {
                await Popups.ShowAlert("לא ניתן לקבוע", unavailableReason, "הבנתי");
                return;
            }
            break;
        }
        string? kidId = choice.KidId, kidName = choice.KidName;
        int duration = choice.Duration;
        string subjectAction = choice.Subject;
        bool online = choice.Online;

        string? newLessonId;
        bool filesFailed = false, weeklySent = false;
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
                await Popups.ShowAlert("השיעור לא נקבע", ex.Message, "סגירה");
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
            if (choice.Weekly && newLessonId != null)
            {
                try { await CloudFunctions.RequestRecurring(newLessonId); weeklySent = true; }
                catch (Exception ex) { AppLog.Error("Booking.RequestRecurring", ex); }
            }
            await ReloadSchedule();
        }

        string weeklyLine = !choice.Weekly ? "" : weeklySent
            ? $"\nביקשת שהשעה הזו תהיה שיעור קבוע כל שבוע. תקבל/י הודעה כשאופק יאשר."
            : "\nהבקשה לשיעור קבוע לא נשלחה. אפשר לשלוח אותה שוב מהשיעור.";
        string whose = kidName != null ? $"של {kidName} " : "";
        if (targetDate == IsraelTime.Today)
        {
            // שיעור לאותו יום - בקשה שאופק צריך לאשר
            _ = SaveLastBooking(choice);
            await Popups.ShowAlert("הבקשה נשלחה",
                $"ביקשת שיעור {whose}היום בשעה {slotTimeStr}. שיעור באותו יום צריך אישור של אופק - השעה שמורה לך, ותקבל/י הודעה כשהוא יאשר." +
                (filesFailed ? "\n\nהקבצים לא עלו. אפשר לצרף אותם שוב אחרי האישור." : ""), "הבנתי");
            return;
        }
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
                   "\n\nהקבצים לא עלו. אפשר לצרף אותם שוב מהשיעור ב\"קביעת שיעור\" ← \"הערות וקבצים\".";
        _ = SaveLastBooking(choice);
        var bookedLesson = new ScheduleEntry
        {
            DateString = targetDateStr, StartTimeString = slotTimeStr, DurationMinutes = duration, IsMine = true,
            Subject = subjectAction, KidId = kidId, StudentName = kidName, IsOnline = online,
            OnlineLink = online ? EntriesFor(targetDate).FirstOrDefault(l => l.Id == newLessonId)?.OnlineLink : null
        };
        await ShowBooked(bookedLesson, $"השיעור {whose}נקבע ל{targetDate.ToString("dddd d/M", Hebrew)} בשעה {slotTimeStr}.{sent}{weeklyLine}");
    }

    private const string RecurringRequestAction = "בקשה לשיעור קבוע";
    private const string CancelRecurringRequestAction = "ביטול הבקשה לשיעור קבוע";

    /// <summary>שולח (או מבטל) בקשה להפוך את השיעור לשיעור קבוע כל שבוע באותה שעה.</summary>
    private async Task ToggleRecurringRequest(ScheduleEntry lesson)
    {
        DateTime date = DateTime.Parse(lesson.DateString);
        string when = $"כל יום {date.ToString("dddd", Hebrew)} בשעה {lesson.StartTimeString}";
        bool cancel = lesson.RecurringRequested;
        if (!cancel && !await Popups.ShowConfirm("בקשה לשיעור קבוע",
                $"לבקש מאופק לשמור לך את השעה הזו {when}, החל מהשבוע הבא? השיעור הזה נשאר כמו שהוא.", "שליחת בקשה", "ביטול"))
            return;
        try
        {
            using (Popups.Busy(cancel ? "מבטל את הבקשה..." : "שולח את הבקשה..."))
            {
                await CloudFunctions.RequestRecurring(lesson.Id!, cancel);
                await ReloadSchedule();
            }
            await Popups.ShowAlert(cancel ? "הבקשה בוטלה" : "הבקשה נשלחה",
                cancel ? "השיעור נשאר שיעור רגיל." : $"ביקשת שיעור קבוע {when}. תקבל/י הודעה כשאופק יאשר.", "הבנתי");
        }
        catch (CloudFunctionException ex) { await Popups.ShowAlert("הבקשה לא נשלחה", ex.Message, "סגירה"); }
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
                if (await Popups.ShowConfirm("השיעור מתקיים עכשיו", "להצטרף לשיעור אונליין?", "הצטרפות", "סגירה"))
                    await OpenLink(lesson.OnlineLink!);
                return;
            }
            await Popups.ShowAlert("שיעור שהסתיים", "השיעור הזה כבר עבר ולכן אי אפשר לערוך או לבטל אותו.", "הבנתי");
            return;
        }

        // בקשה לשיעור היום שעוד לא אושרה: אפשר רק לבטל אותה
        if (lesson.Pending)
        {
            const string cancelRequest = "ביטול הבקשה";
            var details = new VerticalStackLayout
            {
                Spacing = 8,
                Children =
                {
                    LessonDetailsView.Card(lesson),
                    new Label { Text = lesson.MoveFrom != null
                        ? $"ביקשת להעביר את השיעור מ-{lesson.MoveFrom} להיום. עד שאופק יאשר, השיעור נשאר בזמן הקודם."
                        : "שיעור באותו יום צריך אישור של אופק. השעה שמורה לך, ותקבל/י הודעה כשהוא יאשר.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center }
                }
            };
            if (await Popups.ShowDetailsSheet("ממתין לאישור", details, "סגירה", new PopupAction(cancelRequest, Theme.DangerSoft, Theme.Danger, "close")) == cancelRequest)
                await HandleStudentCancellation(lesson);
            return;
        }

        // "פרטי השיעור" - אותה תצוגה כמו במסך הבית, והפעולות מתחת
        string cancelActionText = lesson.IsRecurring ? "ביטול השיעור לשבוע הזה" : "ביטול השיעור";
        const string addToCalendar = "הוספה ליומן שלי";
        var actions = new List<PopupAction>();
        if (lesson.IsOnline && !string.IsNullOrEmpty(lesson.OnlineLink)) actions.Add(new PopupAction(JoinAction, Theme.SuccessSoft, Theme.Success, "videocam"));
        actions.Add(new PopupAction(MoveAction, Icon: "swap_horiz"));
        // משך, מקצוע, מיקום, הערות וקבצים - הכל במסך אחד (כמו בקביעה). שיעור קבוע - רק לשבוע הזה.
        string editAction = lesson.IsRecurring ? "שינוי פרטי השיעור לשבוע הזה" : "שינוי פרטי השיעור";
        actions.Add(new PopupAction(editAction, Icon: "edit"));
        actions.Add(new PopupAction(addToCalendar, Icon: "event"));
        // שיעור רגיל: בקשה להפוך אותו לשיעור קבוע כל שבוע (או ביטול בקשה שכבר נשלחה)
        string? recurringAction = lesson.IsRecurring || lesson.Id == null ? null
            : lesson.RecurringRequested ? CancelRecurringRequestAction : RecurringRequestAction;
        if (recurringAction != null) actions.Add(new PopupAction(recurringAction, Icon: lesson.RecurringRequested ? "event_busy" : "event_repeat"));
        actions.Add(new PopupAction(cancelActionText, Theme.DangerSoft, Theme.Danger, "close"));
        string? action = await Popups.ShowDetailsSheet(LessonDetailsView.Title(lesson), LessonDetailsView.Card(lesson), "סגירה", actions.ToArray());

        if (action != null && action == recurringAction)
        {
            await ToggleRecurringRequest(lesson);
            return;
        }
        if (action == addToCalendar)
        {
            try { await CalendarExport.Add(lesson); }
            catch (Exception ex)
            {
                AppLog.Error("Calendar.AddToCalendar", ex);
                await Popups.ShowAlert("לא הצלחנו לפתוח את היומן", "אפשר להוסיף את השיעור ליומן ידנית.", "הבנתי");
            }
        }
        else if (action == cancelActionText)
        {
            if (TooLateToCancel(lesson))
            {
                await Popups.ShowAlert("מועד הביטול חלף",
                    LateNotice, "הבנתי");
                return;
            }
            await HandleStudentCancellation(lesson);
        }
        else if (action == JoinAction)
        {
            await OpenLink(lesson.OnlineLink!);
        }
        else if (action == editAction)
        {
            await EditLessonDetails(lesson);
        }
        else if (action == MoveAction)
        {
            if (TooLateToCancel(lesson))
            {
                await Popups.ShowAlert("אי אפשר להעביר",
                    LateNotice, "הבנתי");
                return;
            }
            StartMove(lesson);
        }
    }

    // ==========================================
    // שיעור אונליין
    // ==========================================

    private const string JoinAction = "הצטרפות לשיעור";

    private async Task OpenLink(string link)
    {
        try
        {
            await Launcher.OpenAsync(new Uri(link));
        }
        catch (Exception ex)
        {
            AppLog.Error("OpenLink", ex);
            await Popups.ShowAlert("הקישור לא נפתח", $"הקישור:\n{link}", "סגירה");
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
        // זמן שאופק חסם לא יתפנה - אי אפשר לחכות לו, ומציגים אותו בנפרד
        var blocked = entries.Where(l => l.IsBlocked).Select(l =>
        {
            var s = TimeSpan.Parse(l.StartTimeString);
            return (Start: s, End: s.Add(TimeSpan.FromMinutes(l.TotalBlockedMinutes)), Shown: s.Add(TimeSpan.FromMinutes(l.DurationMinutes)));
        }).ToList();
        var blockedBusy = blocked.Select(b => (b.Start, b.End)).ToList();
        TimeSpan minTime = date == today ? IsraelTime.Now.TimeOfDay : TimeSpan.FromMinutes(-1);
        var slots = StudentSlotTimes(rules.FirstSlot, rules.LastSlot(date.DayOfWeek), rules.SlotMinutes)
            .Where(t => t > minTime && !Fits(busy, t, 60, rules.BreakMinutes)).ToList();
        var taken = slots.Where(t => Fits(blockedBusy, t, 60, rules.BreakMinutes))
            .Select(t => t.ToString(@"hh\:mm")).ToList();
        string blockedText = string.Join(", ", blocked.Select(b => $@"{b.Start:h\:mm}-{b.Shown:h\:mm}"));
        if (taken.Count == 0)
        {
            await Popups.ShowAlert("רשימת המתנה", slots.Count > 0
                ? $"השעות התפוסות ביום הזה חסומות אצל אופק ולא יתפנו ({blockedText})."
                : "כל השעות ביום הזה פנויות - אפשר פשוט לקבוע שיעור.", "הבנתי");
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

        Label Caption(string text) => new() { Text = text, FontSize = 14, FontAttributes = FontAttributes.None, TextColor = Theme.TextMuted, Margin = new Thickness(2, 6, 2, 0) };
        var content = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                Caption("מאיזו שעה?"), timeGrid,
                Caption("לכמה זמן?"), durationGrid,
                new Label { Text = "הרשימה לפי סדר ההרשמה. כשהשעה שבחרת תתפנה, מי שנרשם ראשון מקבל הודעה, והשעה שמורה לו לשעה. אם לא קבע, היא עוברת לבא בתור.", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(4, 6, 4, 0) }
            }
        };
        if (blocked.Count > 0)
            content.Children.Add(new Label { Text = $"חסום אצל אופק ולא יתפנה: {blockedText}", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(4, 0) });

        const string join = "הוסף אותי לרשימה";
        string dayTitle = $"רשימת המתנה · יום {"אבגדהוש"[(int)date.DayOfWeek]}׳ {date.Day}.{date.Month}";
        while (true)
        {
            string? action = await Popups.ShowDetailsSheet(dayTitle, content, "ביטול",
                new PopupAction(join, Theme.Primary, Theme.OnPrimary, "notifications"));
            if (action != join) return;
            if (chosenTime != null) break;
            await Popups.ShowAlert("רשימת המתנה", "בחרו שעה.", "הבנתי");
        }

        try
        {
            using (Popups.Busy("רושם אותך לרשימת ההמתנה..."))
                await CloudFunctions.JoinWaitlist(date, chosenTime!, chosenDuration);
            _waitlistDates.Add(dateKey);
            _waitlistTimes[dateKey] = new WaitTime { Start = chosenTime!, Duration = chosenDuration };
            GenerateTimeSlots();
            await Popups.ShowAlert("נרשמת",
                $"כשהשעה {TimeSpan.Parse(chosenTime!):h\\:mm} ({DurationText(chosenDuration)}) תתפנה ב-{date:dd/MM}, נשלח לך התראה ומייל.", "סגירה");
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("לא נרשמת", ex.Message, "סגירה");
        }
    }

    private static Border ChoiceChip(string text) => new()
    {
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Padding = new Thickness(0, 9),
        Content = new Label { Text = text, FontSize = 15, HorizontalTextAlignment = TextAlignment.Center }
    };

    /// <summary>בחירה ברשימת ההמתנה: אותו מילוי כמו השעה שנבחרה ביומן (PaintChip).</summary>
    private static void PaintChoice(Border chip, bool on) => PaintChip(chip, on);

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
            await Popups.ShowAlert("לא הוסרת מרשימת ההמתנה", ex.Message, "סגירה");
        }
    }

    // ==========================================
    // העברת שיעור: בוחרים "העבר לזמן אחר", ואז משבצת פנויה ביומן (אפשר לעבור בין ימים ושבועות).
    // שיעור קבוע זז רק לשבוע הזה. כל החוקים נבדקים בשרת (moveLesson).
    // ==========================================

    private const string MoveAction = "העברה לזמן אחר";

    /// <summary>אותו שיעור (גם אחרי טעינה מחדש של היומן, שיוצרת אובייקטים חדשים).</summary>
    private static bool SameLesson(ScheduleEntry a, ScheduleEntry b) =>
        a.IsMine && a.DateString == b.DateString && a.StartTimeString == b.StartTimeString &&
        a.Id == b.Id && a.RecurringId == b.RecurringId;

    private void StartMove(ScheduleEntry lesson)
    {
        _moving = lesson;
        string recurring = lesson.IsRecurring ? " (רק לשבוע הזה)" : "";
        MoveBannerLabel.Text = $"בחרו זמן חדש ל{LessonTitle(lesson, withIcon: false)}{recurring} מ-{DateTime.Parse(lesson.DateString):dd/MM} {lesson.StartTimeString}. אפשר לעבור בין ימים ושבועות.";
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

    /// <summary>
    /// "שינוי פרטי השיעור": אותם מסכים כמו בקביעה (משך, מקצוע, מיקום ← הערות וקבצים ← סיכום), עם מה שכבר נבחר.
    /// נשמר רק מה שהשתנה. שיעור קבוע משתנה רק לשבוע הזה (השרת יוצר במקומו שיעור רגיל). אופק מקבל הודעה.
    /// </summary>
    private async Task EditLessonDetails(ScheduleEntry lesson)
    {
        var rules = ScheduleRules.Current;
        DateTime date = DateTime.Parse(lesson.DateString);
        var start = TimeSpan.Parse(lesson.StartTimeString);
        // משך: רק אורכים שנכנסים לפני השיעור הבא, ואחרי מועד הביטול - רק האורך הנוכחי
        var others = EntriesFor(date).Where(l => !SameLesson(l, lesson)).Select(l =>
        {
            var s = TimeSpan.Parse(l.StartTimeString);
            return (Start: s, End: s.Add(TimeSpan.FromMinutes(l.TotalBlockedMinutes)));
        }).ToList();
        var lengths = TooLateToCancel(lesson) ? new List<int> { lesson.DurationMinutes } : new[] { 60, 90, 120 }
            .Where(m => m == lesson.DurationMinutes || (Fits(others, start, m, rules.BreakMinutes) &&
                        (date.DayOfWeek != DayOfWeek.Friday || start.TotalMinutes + m + rules.BreakMinutes <= rules.FridayEnd)))
            .ToList();

        string origSubject = Subjects.Contains(lesson.Subject) ? lesson.Subject! : Subjects[0];
        var choice = new BookingChoice(null, lesson.KidId != null ? lesson.StudentName : null, lesson.DurationMinutes, origSubject, lesson.IsOnline);
        var origFiles = lesson.Files ?? new List<LessonFile>();
        var extras = new NoteFilesResult(lesson.StudentNotes ?? "", origFiles.ToList(), new List<FileResult>());
        string title = lesson.IsRecurring ? "שינוי פרטי השיעור (לשבוע הזה)" : "שינוי פרטי השיעור";
        bool confirmed = false;
        while (!confirmed)
        {
            var picked = await AskBookingOptions(date, lesson.StartTimeString, new(), lengths, choice, title, rules.OnlineEnabled || lesson.IsOnline);
            if (picked == null) return;
            choice = picked;
            while (true)
            {
                var n = await Popups.ShowNoteAndFiles("הערות וקבצים", "יש חומר שתרצו שנעבור עליו? אפשר לכתוב או לצרף דף עבודה",
                                                      extras.Note, extras.Kept, "המשך", "חזרה", extras.Added);
                if (n == null) break;
                extras = n;
                if (await ShowBookingSummary(date, lesson.StartTimeString, choice, extras, "סיכום השינויים", "שמירת השינויים")) { confirmed = true; break; }
            }
        }

        int? newDuration = choice.Duration != lesson.DurationMinutes ? choice.Duration : null;
        string? newSubject = choice.Subject != origSubject ? choice.Subject : null;
        bool? newOnline = choice.Online != lesson.IsOnline ? choice.Online : null;
        bool serverChange = newDuration != null || newSubject != null || newOnline != null;
        bool noteChanged = extras.Note != (lesson.StudentNotes ?? "").Trim();
        bool filesChanged = extras.Added.Count > 0 || extras.Kept.Count != origFiles.Count;
        if (!serverChange && !noteChanged && !filesChanged)
        {
            await Popups.ShowAlert("לא היו שינויים", "פרטי השיעור נשארו כמו שהיו.", "הבנתי");
            return;
        }

        bool partFailed = false;
        using (Popups.Busy(extras.Added.Count > 0 ? "שומר ומעלה קבצים..." : "שומר את השינויים..."))
        {
            var target = lesson;
            if (serverChange)
            {
                try
                {
                    string? newId = await CloudFunctions.UpdateLessonDetails(lesson, newDuration, newSubject, newOnline);
                    // שיעור קבוע הפך לשיעור רגיל לשבוע הזה: ההערה והקבצים נשמרים בשיעור החדש
                    if (lesson.IsRecurring && newId != null)
                        target = new ScheduleEntry
                        {
                            DateString = lesson.DateString, StartTimeString = lesson.StartTimeString, DurationMinutes = choice.Duration,
                            IsMine = true, Id = newId, Subject = choice.Subject, KidId = lesson.KidId, StudentName = lesson.StudentName
                        };
                }
                catch (CloudFunctionException ex)
                {
                    await ReloadSchedule();
                    await Popups.ShowAlert("השינויים לא נשמרו", ex.Message, "סגירה");
                    return;
                }
            }
            if (noteChanged)
            {
                try
                {
                    var updateData = new Dictionary<string, object> { { "StudentNotes", extras.Note } };
                    if (target.IsRecurring && !string.IsNullOrEmpty(target.RecurringId))
                        await FirebaseService.Db.Child("RecurringLessons").Child(target.RecurringId).PatchAsync(updateData);
                    else if (!string.IsNullOrEmpty(target.Id))
                        await FirebaseService.Db.Child("Lessons").Child(target.Id).PatchAsync(updateData);
                    string who = lesson.KidId != null ? $"{lesson.StudentName} ({_studentName})" : _studentName;
                    await SendNotificationEmail($"עדכון הערה: {who}",
                        $"התלמיד/ה {who} עדכן/ה את ההערה לשיעור ב-{lesson.DateString} ({lesson.StartTimeString}):\n\n\"{extras.Note}\"");
                }
                catch (Exception ex)
                {
                    AppLog.Error("EditLessonDetails/note", ex);
                    partFailed = true;
                }
            }
            if (filesChanged && !await SaveLessonFiles(target, extras.Kept, extras.Added)) partFailed = true;
            await ReloadSchedule();
        }
        if (partFailed)
        {
            await Popups.ShowAlert("חלק מהשינויים לא נשמרו", "ההערה או הקבצים לא נשמרו. אפשר לנסות שוב מ\"שינוי פרטי השיעור\".", "סגירה");
            return;
        }
        await Popups.ShowAlert("נשמר", "השינויים נשמרו. אופק יקבל הודעה.", "סגירה");
    }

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
                await Popups.ShowAlert("השיעור לא הועבר", ex.Message, "סגירה");
                return;
            }
            _moving = null;
            MoveBanner.IsVisible = false;
            await ReloadSchedule();
        }
        if (targetDate == IsraelTime.Today)
            await Popups.ShowAlert("הבקשה נשלחה", $"ביקשת להעביר את השיעור להיום בשעה {slotTimeStr}. העברה להיום צריכה אישור של אופק - עד אז השיעור נשאר ב-{DateTime.Parse(lesson.DateString):dd/MM} בשעה {lesson.StartTimeString}.", "הבנתי");
        else
            await Popups.ShowAlert("השיעור הועבר", $"השיעור הועבר ל-{targetDate:dd/MM} בשעה {slotTimeStr}.", "סגירה");
    }

    /// <summary>אותה הודעה כשמאוחר מדי לבטל וכשמאוחר מדי להעביר.</summary>
    private string LateNotice =>
        $"אפשר לבטל או להעביר באפליקציה עד {_cancelMinHours} שעות לפני השיעור. עכשיו צריך לפנות לאופק.\nלפי התקנון: ביטול פחות מ-6 שעות לפני השיעור 50 ₪, פחות משעתיים לפני השיעור 100 ₪, ואם התלמיד לא נמצא כשהמורה מגיע - מחיר מלא.";

    private async Task HandleStudentCancellation(ScheduleEntry lesson)
    {
        string promptMsg = lesson.IsRecurring
            ? "לבטל את השיעור הקבוע רק לשבוע הזה?"
            : "לבטל את השיעור הזה?";

        bool confirm = await Popups.ShowConfirm("ביטול שיעור", promptMsg, "כן, לבטל", "לא");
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
                await Popups.ShowAlert("השיעור לא בוטל", ex.Message, "סגירה");
                return;
            }
            await ReloadSchedule();
        }
        PopupHost.Toast("השיעור בוטל");
    }

    /// <summary>הערה למורה וקבצים לשיעור - בחלון אחד. שומר רק את מה שהשתנה.</summary>
    /// <param name="host">איפה להציג את החלונות (ממסך הבית - החלונות של מסך הבית).</param>
    internal async Task HandleNotesAndFiles(ScheduleEntry lesson, PopupHost? host = null)
    {
        var Popups = host ?? this.Popups;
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
            await Popups.ShowAlert(what, "נסו שוב בעוד רגע.", "סגירה");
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
        await MoveDays(-7);
    }

    private async void OnNextWeekClicked(object? sender, EventArgs e)
    {
        await MoveDays(7);
    }

    /// <summary>מעביר את היומן במספר ימים (החלקה: יום על השעות, שבוע על סרגל הימים).</summary>
    private async Task MoveDays(int days)
    {
        _currentSelectedDate = _currentSelectedDate.AddDays(days);
        UpdateWeekDisplay();
        GenerateDaysBar();
        // מעבר שבוע: סרגל הימים והשעות נכנסים בעדינות מהכיוון שאליו עברו
        if (days is 7 or -7)
        {
            _ = CalendarSwipe.SoftIn(DaysGrid, days > 0 ? 1 : -1);
            _ = CalendarSwipe.SoftIn(SlotsScroll, days > 0 ? 1 : -1);
        }
        await EnsureWeekLoaded(_currentSelectedDate);
    }
}

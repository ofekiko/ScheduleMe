using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Firebase.Database;
using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

public class StudentModel
{
    public string FullName { get; set; }
    public string Email { get; set; } 
    public string Phone { get; set; }
    public string Address { get; set; }
    public string Grade { get; set; }
    public string Units { get; set; }
    public bool WantsNotifications { get; set; } = true;
    public bool WantsEmails { get; set; } = true;

    /// <summary>חשבון משפחתי: בעל החשבון הוא הורה, והשיעורים נקבעים לילדים שב-Kids.</summary>
    public bool IsParent { get; set; }
    public Dictionary<string, KidModel>? Kids { get; set; }

    /// <summary>הילדים בחשבון משפחתי, ממוינים לפי שם (ריק בחשבון רגיל).</summary>
    public List<KeyValuePair<string, KidModel>> KidList =>
        IsParent && Kids != null
            ? Kids.Where(k => !string.IsNullOrWhiteSpace(k.Value?.FullName)).OrderBy(k => k.Value.FullName).ToList()
            : new();
}

public class LessonSession
{
    public string DateString { get; set; } 
    public string StartTimeString { get; set; } 
    public string StudentName { get; set; } 
    public string StudentEmail { get; set; } 
    public string Subject { get; set; }
    public int DurationMinutes { get; set; } 
    public string StudentNotes { get; set; } 
    public bool IsRecurring { get; set; } = false;
    
    public string googleEventId { get; set; } // חובה כדי שלא ימחק
    
    public int TotalBlockedMinutes => DurationMinutes + 15; 
}

public class RecurringBlock
{
    public int DayOfWeek { get; set; }
    public string StartTime { get; set; }
    public string EndTime { get; set; }
    public string ValidFromDateString { get; set; } 
    public string ValidUntilDateString { get; set; } 
}

public class RecurringLesson
{
    public int DayOfWeek { get; set; }
    public string StartTime { get; set; }
    public string StudentName { get; set; }
    public string StudentEmail { get; set; }
    public string Subject { get; set; }
    public int DurationMinutes { get; set; }
    public string ValidFromDateString { get; set; } 
    public string ValidUntilDateString { get; set; } 
    public string StudentNotes { get; set; } = "";
    
    public string googleEventId { get; set; } // חובה כדי שלא ימחק
}

public class CancelledRecurringLesson
{
    public string DateString { get; set; }
    public string StartTime { get; set; }
    public string StudentEmail { get; set; }
}

public partial class AdminDashboardPage : ContentPage
{
    private DateTime _currentSelectedDate;

    // היומן מגיע מפונקציית הענן getSchedule (במצב מנהל: כל הפרטים + המפתח של כל רשומה), שבוע בכל פעם.
    private readonly Dictionary<string, List<ScheduleEntry>> _days = new();
    private readonly HashSet<DateTime> _loadedWeeks = new();

    public AdminDashboardPage()
    {
        InitializeComponent();
        _currentSelectedDate = IsraelTime.Today;

        UpdateWeekDisplay();
        GenerateDaysBar();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadLessonsFromCloud();
    }

    private static DateTime WeekStart(DateTime date) => date.Date.AddDays(-(int)date.DayOfWeek);

    /// <summary>טוען מחדש את השבוע המוצג.</summary>
    private async Task LoadLessonsFromCloud()
    {
        _days.Clear();
        _loadedWeeks.Clear();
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
            }
            _loadedWeeks.Add(weekStart);
        }
        catch (Exception ex)
        {
            AppLog.Error("AdminDashboard.EnsureWeekLoaded", ex);
            await Popups.ShowAlert("שגיאת תקשורת", ex is CloudFunctionException ? ex.Message : "לא הצלחנו לטעון נתונים מהענן.", "סגור");
        }

        GenerateTimeSlots();
    }

    private List<ScheduleEntry> EntriesFor(DateTime date) =>
        _days.TryGetValue(date.ToString("yyyy-MM-dd"), out var entries) ? entries : new List<ScheduleEntry>();

    private void UpdateWeekDisplay()
    {
        CurrentWeekLabel.Text = _currentSelectedDate.ToString("dd/MM/yyyy");
    }

    private void GenerateDaysBar()
    {
        DaysGrid.Children.Clear();
        string[] days = { "א'", "ב'", "ג'", "ד'", "ה'", "ו'", "ש'" };

        for (int i = 0; i < 7; i++)
        {
            var btn = new Button
            {
                Text = days[i],
                CornerRadius = 20,
                BackgroundColor = i == (int)_currentSelectedDate.DayOfWeek ? Color.FromArgb("#2B0B98") : Color.FromArgb("#E5E7EB"),
                TextColor = i == (int)_currentSelectedDate.DayOfWeek ? Colors.White : Colors.Black,
                Margin = new Thickness(3),
                Padding = new Thickness(0)
            };

            int dayIndex = i;
            btn.Clicked += (s, e) => OnDayClicked(dayIndex);
            DaysGrid.Add(btn, i, 0);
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

    private void GenerateTimeSlots()
    {
        TimeSlotsLayout.Children.Clear();

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Saturday)
        {
            TimeSlotsLayout.Children.Add(new Label
            {
                Text = "שבת מנוחה! אין שיעורים היום 🌴",
                HorizontalOptions = LayoutOptions.Center,
                FontSize = 20,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#2B0B98"),
                Margin = new Thickness(0, 80, 0, 0)
            });
            return;
        }

        if (!_loadedWeeks.Contains(WeekStart(_currentSelectedDate)))
        {
            TimeSlotsLayout.Children.Add(new ActivityIndicator { IsRunning = true, Color = Color.FromArgb("#2B0B98"), Margin = new Thickness(0, 80, 0, 0) });
            return;
        }

        TimeSpan startTime = new TimeSpan(10, 0, 0);
        TimeSpan endTime = new TimeSpan(21, 0, 0);

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Friday)
        {
            endTime = new TimeSpan(13, 45, 0);
        }

        var todaysLessons = EntriesFor(_currentSelectedDate);

        while (startTime <= endTime)
        {
            string currentSlotTimeStr = startTime.ToString(@"hh\:mm");
            var currentLesson = todaysLessons.FirstOrDefault(l => l.StartTimeString == currentSlotTimeStr);

            var slotGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition { Width = new GridLength(60) }, new ColumnDefinition { Width = GridLength.Star } },
                Margin = new Thickness(0, 0, 0, 5)
            };

            var timeLabel = new Label { Text = currentSlotTimeStr, VerticalOptions = LayoutOptions.Center, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#555") };
            slotGrid.Add(timeLabel, 0, 0);

            var slotFrame = new Frame { CornerRadius = 8, Padding = new Thickness(15, 10), HasShadow = false };
            var tapGesture = new TapGestureRecognizer();

            if (currentLesson != null)
            {
                bool isBlocked = currentLesson.IsBlock;

                slotFrame.BackgroundColor = isBlocked ? Color.FromArgb("#FEE2E2") : Color.FromArgb("#E0E7FF");
                slotFrame.BorderColor = isBlocked ? Color.FromArgb("#F87171") : Color.FromArgb("#818CF8");
                slotFrame.HeightRequest = currentLesson.DurationMinutes > 60 ? (currentLesson.DurationMinutes / 60.0) * 50 : 60;

                string text = currentLesson.Kind switch
                {
                    "recurringBlock" => $"🔁 חסימה קבועה עד {currentLesson.EndTime}",
                    "block" => $"⛔ זמן חסום עד {currentLesson.EndTime}",
                    "recurring" => $"🔁 {currentLesson.StudentName} ({currentLesson.Subject})\n{currentLesson.DurationMinutes} דקות",
                    _ => $"📚 {currentLesson.StudentName} ({currentLesson.Subject})\n{currentLesson.DurationMinutes} דקות"
                };

                slotFrame.Content = new Label
                {
                    Text = text,
                    TextColor = isBlocked ? Color.FromArgb("#991B1B") : Color.FromArgb("#3730A3"),
                    FontAttributes = FontAttributes.Bold,
                    VerticalOptions = LayoutOptions.Center
                };

                var lessonForTap = currentLesson;
                tapGesture.Tapped += (s, e) => OnLessonTapped(lessonForTap);
                startTime = startTime.Add(TimeSpan.FromMinutes(currentLesson.TotalBlockedMinutes));
            }
            else
            {
                slotFrame.BackgroundColor = Color.FromArgb("#F9FAFB");
                slotFrame.BorderColor = Color.FromArgb("#D1D5DB");
                slotFrame.Content = new Label { Text = "+ לחץ לקביעה / חסימה", TextColor = Color.FromArgb("#9CA3AF"), VerticalOptions = LayoutOptions.Center };

                string capturedTimeStr = currentSlotTimeStr;
                tapGesture.Tapped += (s, e) => OnFreeSlotTapped(capturedTimeStr);
                startTime = startTime.Add(TimeSpan.FromMinutes(15));
            }

            slotFrame.GestureRecognizers.Add(tapGesture);
            slotGrid.Add(slotFrame, 1, 0);
            TimeSlotsLayout.Children.Add(slotGrid);
        }
    }

    // ==========================================
    // יצירה: שיעור / שיעור קבוע / חסימה
    // כל הבדיקות (חפיפה, שישי וכו') נעשות בשרת ע"י adminCreate.
    // ==========================================

    private const string ActLesson1h = "קבע שיעור רגיל (שעה)";
    private const string ActLesson2h = "קבע שיעור רגיל (שעתיים)";
    private const string ActRecurring1h = "🔁 קבע שיעור קבוע (שעה)";
    private const string ActRecurring2h = "🔁 קבע שיעור קבוע (שעתיים)";
    private const string ActBlockOnce = "⛔ חסימה חד-פעמית";
    private const string ActBlockRecurring = "🔁 חסימה קבועה (כל שבוע)";

    private async void OnFreeSlotTapped(string slotTimeStr)
    {
        string? action = await Popups.ShowActionSheet(
            $"פעולה לשעה {slotTimeStr}:", "ביטול", null,
            ActLesson1h, ActLesson2h, ActRecurring1h, ActRecurring2h, ActBlockOnce, ActBlockRecurring);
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
                    await Popups.ShowAlert("שגיאה", "שעת הסיום לא תקינה. כתוב אותה כך: 18:30", "הבנתי");
                    return;
                }

                await CloudFunctions.AdminCreate(recurring ? "recurringBlock" : "block", targetDate, slotTimeStr,
                                                 endTime: endTime.ToString(@"hh\:mm"));
            }
            else
            {
                bool recurring = action == ActRecurring1h || action == ActRecurring2h;
                int duration = action.Contains("שעתיים") ? 120 : 60;

                string? subject = await Popups.ShowActionSheet("בחר מקצוע:", "ביטול", null, "מתמטיקה", "מדעי המחשב");
                if (string.IsNullOrEmpty(subject)) return;

                var picked = await PickStudent();
                if (picked == null) return;

                await CloudFunctions.AdminCreate(recurring ? "recurringLesson" : "lesson", targetDate, slotTimeStr,
                                                 duration: duration, subject: subject,
                                                 studentUid: picked.Value.Uid, kidId: picked.Value.KidId);
            }
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("לא בוצע", ex.Message, "הבנתי");
            return;
        }
        catch (Exception ex)
        {
            AppLog.Error("AdminDashboard.OnFreeSlotTapped", ex);
            await Popups.ShowAlert("שגיאה", "הפעולה נכשלה. נסה שוב.", "סגור");
            return;
        }

        await LoadLessonsFromCloud();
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
                    if (await Popups.ShowConfirm("ביטול חסימה קבועה", "האם תרצה לבטל את החסימה מהשבוע הזה והלאה? (היסטוריית החסימות תישמר)", "כן, בטל", "חזור"))
                    {
                        await CloudFunctions.AdminStopRecurring("recurringBlock", lesson.Id!, _currentSelectedDate.Date);
                        await LoadLessonsFromCloud();
                    }
                    break;
                case "block":
                    if (await Popups.ShowConfirm("שחרור חסימה", "האם תרצה לפנות את המשבצת הזו בחזרה?", "כן, שחרר", "ביטול"))
                    {
                        await FirebaseService.Db.Child("Lessons").Child(lesson.Id!).DeleteAsync();
                        await LoadLessonsFromCloud();
                    }
                    break;
                default:
                    await HandleLessonTapped(lesson);
                    break;
            }
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("הפעולה נכשלה", ex.Message, "סגור");
            await LoadLessonsFromCloud();
        }
        catch (Exception ex)
        {
            AppLog.Error("AdminDashboard.OnLessonTapped", ex);
            await Popups.ShowAlert("שגיאה", "הפעולה נכשלה. נסה שוב.", "סגור");
        }
    }

    private async Task HandleRecurringLessonTapped(ScheduleEntry lesson)
    {
        const string stop = "🛑 הפסק שיעור קבוע מכאן והלאה";
        const string details = "צפה בפרטים";
        const string cancelWeek = "❌ בטל שיעור רק לשבוע זה";

        string? action = await Popups.ShowActionSheet($"שיעור קבוע: {lesson.StudentName}", "סגור", stop, details, cancelWeek);

        if (action == cancelWeek)
        {
            if (await Popups.ShowConfirm("ביטול לשבוע זה", $"לבטל את השיעור של {lesson.StudentName} ב-{lesson.StartTimeString} רק לשבוע הזה?\nהתלמיד יקבל התראה ומייל.", "כן, בטל", "חזור"))
            {
                await CloudFunctions.CancelLesson(lesson);
                await LoadLessonsFromCloud();
            }
        }
        else if (action == stop)
        {
            if (await Popups.ShowConfirm("הפסקת שיעור קבוע", "פעולה זו תבטל את השיעור מהשבוע הזה והלאה. היסטוריית השיעורים בעבר תישמר.\nהתלמיד יקבל התראה ומייל. להמשיך?", "כן, הפסק", "חזור"))
            {
                await CloudFunctions.AdminStopRecurring("recurring", lesson.Id!, _currentSelectedDate.Date);
                await LoadLessonsFromCloud();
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
        const string details = "צפה בפרטים מלאים";

        string? action = await Popups.ShowActionSheet($"שיעור עם {lesson.StudentName} ({lesson.StartTimeString})", "סגור", delete, details);

        if (action == details)
        {
            await ShowLessonDetails(lesson);
        }
        else if (action == delete)
        {
            if (await Popups.ShowConfirm("ביטול שיעור", $"האם אתה בטוח שברצונך למחוק את השיעור של {lesson.StudentName}?\nהתלמיד יקבל התראה ומייל.", "כן, מחק", "ביטול"))
            {
                await CloudFunctions.CancelLesson(lesson);
                await LoadLessonsFromCloud();
            }
        }
    }

    /// <summary>
    /// פרטי השיעור והתלמיד (מגיעים מהשרת יחד עם היומן), כולל הכתובת - עם כפתור ניווט ב-Waze.
    /// </summary>
    private async Task ShowLessonDetails(ScheduleEntry lesson)
    {
        string Or(string? value, string fallback = "לא צוין") => string.IsNullOrWhiteSpace(value) ? fallback : value;

        var lines = new List<string>
        {
            $"שם תלמיד: {lesson.StudentName}",
            $"נושא השיעור: {lesson.Subject}",
            $"שעת התחלה: {lesson.StartTimeString}",
            $"משך השיעור: {lesson.DurationMinutes} דקות",
            $"הערת התלמיד: {Or(lesson.StudentNotes, "אין הערות")}"
        };
        if (lesson.IsRecurring) lines.Add("(שיעור קבוע)");

        lines.Add("");
        lines.Add("--- פרטי התלמיד ---");
        lines.Add($"📍 כתובת: {Or(lesson.StudentAddress)}");
        if (lesson.ParentName != null) lines.Add($"הורה: {lesson.ParentName}");
        lines.Add($"טלפון: {Or(lesson.StudentPhone)}");
        lines.Add($"כיתה: {Or(lesson.Grade)}");
        lines.Add($"יחידות לימוד: {Or(lesson.Units)}");

        string text = string.Join("\n", lines);
        if (string.IsNullOrWhiteSpace(lesson.StudentAddress))
        {
            await Popups.ShowAlert("פרטי שיעור ותלמיד", text, "סגור");
            return;
        }

        if (await Popups.ShowConfirm("פרטי שיעור ותלמיד", text, "🧭 ניווט בוויז", "סגור"))
        {
            try
            {
                await Launcher.OpenAsync($"https://waze.com/ul?q={Uri.EscapeDataString(lesson.StudentAddress)}&navigate=yes");
            }
            catch (Exception ex)
            {
                AppLog.Error("ShowLessonDetails/Waze", ex);
                await Popups.ShowAlert("שגיאה", "לא הצלחנו לפתוח את הניווט.", "סגור");
            }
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

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool confirm = await Popups.ShowConfirm("התנתקות", "האם ברצונך להתנתק ממערכת הניהול?", "כן", "ביטול");
        if (confirm)
        {
            FirebaseService.SignOut();
            Application.Current.MainPage = new NavigationPage(new LoginPage());
        }
    }
}

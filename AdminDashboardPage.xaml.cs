using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Firebase.Database;
using Firebase.Database.Query;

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

                string? studentUid = await PickStudent();
                if (studentUid == null) return;

                await CloudFunctions.AdminCreate(recurring ? "recurringLesson" : "lesson", targetDate, slotTimeStr,
                                                 duration: duration, subject: subject, studentUid: studentUid);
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
    /// בחירת תלמיד מהרשימה. מחזיר את ה-UID שלו, או null אם בוטל.
    /// אם יש שני תלמידים עם אותו שם, מוצג גם האימייל כדי שאפשר יהיה להבדיל.
    /// </summary>
    private async Task<string?> PickStudent()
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

        var duplicateNames = students.GroupBy(s => s.Object.FullName).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var labelToUid = new Dictionary<string, string>();
        foreach (var s in students)
        {
            string label = duplicateNames.Contains(s.Object.FullName) ? $"{s.Object.FullName} ({s.Object.Email})" : s.Object.FullName;
            labelToUid.TryAdd(label, s.Key);
        }

        string? choice = await Popups.ShowActionSheet("בחר תלמיד:", "ביטול", null, labelToUid.Keys.ToArray());
        return choice != null && labelToUid.TryGetValue(choice, out var uid) ? uid : null;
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
                        await StopRecurring("RecurringBlocks", lesson.Id!);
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
            await FirebaseService.Db.Child("CancelledRecurringLessons").PostAsync(new CancelledRecurringLesson
            {
                DateString = lesson.DateString,
                StartTime = lesson.StartTimeString,
                StudentEmail = lesson.StudentEmail
            });
            await LoadLessonsFromCloud();
        }
        else if (action == stop)
        {
            if (await Popups.ShowConfirm("הפסקת שיעור קבוע", "פעולה זו תבטל את השיעור מהשבוע הזה והלאה. היסטוריית השיעורים בעבר תישמר. להמשיך?", "כן, הפסק", "חזור"))
            {
                await StopRecurring("RecurringLessons", lesson.Id!);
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
            if (await Popups.ShowConfirm("ביטול שיעור", $"האם אתה בטוח שברצונך למחוק את השיעור של {lesson.StudentName}?", "כן, מחק", "ביטול"))
            {
                await FirebaseService.Db.Child("Lessons").Child(lesson.Id!).DeleteAsync();
                await LoadLessonsFromCloud();
            }
        }
    }

    /// <summary>
    /// מפסיק שיעור/חסימה קבועים מהיום שנבחר והלאה (מגדיר תאריך סיום = יום לפני).
    /// אם הם עוד לא התחילו לפני היום הזה (נוצרו ובוטלו באותו שבוע) - מוחקים אותם לגמרי,
    /// כי אין להם היסטוריה לשמור.
    /// </summary>
    private async Task StopRecurring(string node, string id)
    {
        string newUntil = _currentSelectedDate.Date.AddDays(-1).ToString("yyyy-MM-dd");
        var record = await FirebaseService.Db.Child(node).Child(id).OnceSingleAsync<RecurringBlock>();

        if (record != null && !string.IsNullOrEmpty(record.ValidFromDateString) && string.CompareOrdinal(newUntil, record.ValidFromDateString) < 0)
        {
            await FirebaseService.Db.Child(node).Child(id).DeleteAsync();
        }
        else
        {
            await FirebaseService.Db.Child(node).Child(id).PatchAsync(new Dictionary<string, object> { { "ValidUntilDateString", newUntil } });
        }
    }

    private async Task ShowLessonDetails(ScheduleEntry lesson)
    {
        string studentDetailsText = "לא נמצאו פרטים נוספים";
        try
        {
            var studentsData = await FirebaseService.Db.Child("Students").OnceAsync<StudentModel>();
            var studentInfo = studentsData.FirstOrDefault(s => string.Equals(s.Object?.Email, lesson.StudentEmail, StringComparison.OrdinalIgnoreCase))?.Object;
            if (studentInfo != null) studentDetailsText = $"טלפון: {studentInfo.Phone}\nכיתה: {studentInfo.Grade}\nיחידות לימוד: {studentInfo.Units}";
        }
        catch (Exception ex)
        {
            AppLog.Error("ShowLessonDetails", ex);
        }

        string notesText = string.IsNullOrWhiteSpace(lesson.StudentNotes) ? "אין הערות" : lesson.StudentNotes;
        string recurringText = lesson.IsRecurring ? "\n(שיעור קבוע)" : "";
        await Popups.ShowAlert("פרטי שיעור ותלמיד", $"שם תלמיד: {lesson.StudentName}\nנושא השיעור: {lesson.Subject}\nשעת התחלה: {lesson.StartTimeString}\nמשך השיעור: {lesson.DurationMinutes} דקות\nהערת התלמיד: {notesText}{recurringText}\n\n--- פרטי התלמיד ---\n{studentDetailsText}", "סגור");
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

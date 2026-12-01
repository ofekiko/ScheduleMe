using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Firebase.Database;
using Firebase.Database.Query;
using Microsoft.Maui.ApplicationModel.Communication;
using OfekTutor.Controls;

namespace OfekTutor;

public partial class StudentCalendarPage : ContentPage
{
    private DateTime _currentSelectedDate;

    // היומן מגיע מפונקציית הענן getSchedule, שבוע בכל פעם.
    // המפתח הוא תאריך "yyyy-MM-dd"; שיעורים של אחרים מגיעים רק כ"תפוס".
    private readonly Dictionary<string, List<ScheduleEntry>> _days = new();
    private readonly HashSet<DateTime> _loadedWeeks = new();

    private string _studentName;
    private string _studentEmail;

    private const string TEACHER_PHONE_NUMBER = "0558824368";

    public StudentCalendarPage(string studentName, string studentEmail)
    {
        InitializeComponent();
        _studentName = studentName;
        _studentEmail = studentEmail;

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

    /// <summary>טוען מחדש את השבוע המוצג (ומנקה את מה שנשמר משבועות אחרים, כי ייתכן שהשתנה).</summary>
    private async Task LoadLessonsFromCloud()
    {
        _days.Clear();
        _loadedWeeks.Clear();

        try
        {
            string uid = FirebaseService.CurrentUid;
            var updatedStudent = uid == null ? null : await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
            if (updatedStudent != null)
            {
                _studentName = updatedStudent.FullName;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentCalendar.LoadStudentName", ex);
        }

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
            TimeSlotsLayout.Children.Add(new Label { Text = "שבת מנוחה! אין שיעורים היום 🌴", HorizontalOptions = LayoutOptions.Center, FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#2B0B98"), Margin = new Thickness(0, 80, 0, 0) });
            return;
        }

        if (!_loadedWeeks.Contains(WeekStart(_currentSelectedDate)))
        {
            TimeSlotsLayout.Children.Add(new ActivityIndicator { IsRunning = true, Color = Color.FromArgb("#2B0B98"), Margin = new Thickness(0, 80, 0, 0) });
            return;
        }

        TimeSpan startTime = new TimeSpan(10, 0, 0);
        TimeSpan endTime = new TimeSpan(21, 0, 0);

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Friday) endTime = new TimeSpan(13, 45, 0);

        var todaysLessons = EntriesFor(_currentSelectedDate);
        bool hasLessonToday = todaysLessons.Any(l => l.IsMine);

        DateTime today = IsraelTime.Today;
        TimeSpan nowTime = IsraelTime.Now.TimeOfDay;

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
                if (currentLesson.IsMine)
                {
                    string prefix = currentLesson.IsRecurring ? "🔁 השיעור הקבוע שלי" : "📚 השיעור שלי";
                    slotFrame.BackgroundColor = Color.FromArgb("#E0E7FF");
                    slotFrame.BorderColor = Color.FromArgb("#818CF8");
                    slotFrame.Content = new Label { Text = $"{prefix}\n{currentLesson.DurationMinutes} דקות", TextColor = Color.FromArgb("#3730A3"), FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };

                    var lessonForTap = currentLesson;
                    tapGesture.Tapped += (s, e) => OnLessonTapped(lessonForTap);
                    slotFrame.GestureRecognizers.Add(tapGesture);
                }
                else
                {
                    slotFrame.BackgroundColor = Color.FromArgb("#F3F4F6");
                    slotFrame.BorderColor = Color.FromArgb("#E5E7EB");
                    slotFrame.Content = new Label { Text = "🔒 תפוס / לא זמין", TextColor = Color.FromArgb("#9CA3AF"), VerticalOptions = LayoutOptions.Center };

                    tapGesture.Tapped += async (s, e) => await Popups.ShowAlert("תפוס", "המשבצת הזו כבר תפוסה או לא זמינה.", "הבנתי");
                    slotFrame.GestureRecognizers.Add(tapGesture);
                }

                slotFrame.HeightRequest = currentLesson.DurationMinutes > 60 ? (currentLesson.DurationMinutes / 60.0) * 50 : 60;
                startTime = startTime.Add(TimeSpan.FromMinutes(currentLesson.TotalBlockedMinutes));
            }
            else
            {
                bool isPastSlot = _currentSelectedDate.Date < today ||
                  (_currentSelectedDate.Date == today && startTime < nowTime.Add(TimeSpan.FromMinutes(60))) ||
                  _currentSelectedDate.Date > today.AddDays(14);
                bool isUnavailable = isPastSlot || hasLessonToday;

                slotFrame.BackgroundColor = isUnavailable ? Color.FromArgb("#F3F4F6") : Color.FromArgb("#F9FAFB");
                slotFrame.BorderColor = isUnavailable ? Color.FromArgb("#E5E7EB") : Color.FromArgb("#D1D5DB");

                slotFrame.Content = new Label { Text = isUnavailable ? "לא זמין" : "+ קבע שיעור", TextColor = isUnavailable ? Color.FromArgb("#D1D5DB") : Color.FromArgb("#9CA3AF"), VerticalOptions = LayoutOptions.Center };

                if (!isUnavailable)
                {
                    string capturedTimeStr = currentSlotTimeStr;
                    tapGesture.Tapped += (s, e) => OnFreeSlotTapped(capturedTimeStr);
                    slotFrame.GestureRecognizers.Add(tapGesture);
                }

                startTime = startTime.Add(TimeSpan.FromMinutes(15));
            }

            slotGrid.Add(slotFrame, 1, 0);
            TimeSlotsLayout.Children.Add(slotGrid);
        }
    }

    /// <summary>
    /// קביעת שיעור: כל החוקים (חפיפה, שיעור אחד ביום, עד שבועיים מראש וכו') נבדקים בשרת ע"י bookLesson.
    /// אחרי בחירת משך השיעור נשלחת בדיקה מוקדמת (dryRun), כדי שהתלמיד ישמע על התנגשות לפני שימלא הכל.
    /// </summary>
    private async void OnFreeSlotTapped(string slotTimeStr)
    {
        DateTime targetDate = _currentSelectedDate.Date;
        string targetDateStr = targetDate.ToString("yyyy-MM-dd");

        string? durationAction = await Popups.ShowActionSheet($"קביעת שיעור לשעה {slotTimeStr}\nבחר משך שיעור:", "ביטול", null, "שיעור רגיל (שעה)", "שיעור כפול (שעתיים)");
        if (string.IsNullOrEmpty(durationAction)) return;
        int duration = durationAction.Contains("שעתיים") ? 120 : 60;

        try
        {
            await CloudFunctions.BookLesson(targetDate, slotTimeStr, duration, null, null, dryRun: true);
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("לא ניתן לקבוע", ex.Message, "הבנתי");
            return;
        }

        string? subjectAction = await Popups.ShowActionSheet("בחר מקצוע:", "ביטול", null, "מתמטיקה", "מדעי המחשב");
        if (string.IsNullOrEmpty(subjectAction)) return;

        string? notes = await Popups.ShowPrompt("הערות לשיעור (אופציונלי)", "יש חומר ספציפי שתרצה שנעבור עליו?", "אישור", "דלג");

        try
        {
            await CloudFunctions.BookLesson(targetDate, slotTimeStr, duration, subjectAction, notes ?? "");
            AppLog.Info($"Lesson booked: {targetDateStr} {slotTimeStr} for {_studentEmail}");
        }
        catch (CloudFunctionException ex)
        {
            // למשל אם מישהו אחר תפס את המשבצת בזמן שמילאת את הפרטים
            await Popups.ShowAlert("השיעור לא נקבע", ex.Message, "סגור");
            await LoadLessonsFromCloud();
            return;
        }

        await LoadLessonsFromCloud();
        await Popups.ShowAlert("נקבע!", $"השיעור נקבע ל-{targetDate:dd/MM} בשעה {slotTimeStr}.", "מעולה");
    }

    private async void OnLessonTapped(ScheduleEntry lesson)
    {
        TimeSpan lessonTime = TimeSpan.Parse(lesson.StartTimeString);
        DateTime today = IsraelTime.Today;

        if (_currentSelectedDate.Date < today ||
            (_currentSelectedDate.Date == today && lessonTime < IsraelTime.Now.TimeOfDay))
        {
            await Popups.ShowAlert("שיעור שהסתיים", "השיעור הזה כבר עבר ולכן אי אפשר לערוך או לבטל אותו.", "הבנתי");
            return;
        }

        string actionTitle = lesson.IsRecurring ? $"השיעור הקבוע שלי ({lesson.StartTimeString})" : $"השיעור שלי ({lesson.StartTimeString})";
        string cancelActionText = lesson.IsRecurring ? "❌ בטל שיעור רק לשבוע זה" : "❌ בטל שיעור";

        string? action = await Popups.ShowActionSheet(actionTitle, "סגור", null, cancelActionText, "📝 הוסף/ערוך הערה למורה", "ℹ️ צפה בפרטים מלאים");

        if (action == "ℹ️ צפה בפרטים מלאים")
        {
            string notesText = string.IsNullOrWhiteSpace(lesson.StudentNotes) ? "אין הערות" : lesson.StudentNotes;
            string recurringText = lesson.IsRecurring ? "\n* זהו שיעור קבוע שחוזר כל שבוע." : "";
            await Popups.ShowAlert("פרטי השיעור", $"נושא: {lesson.Subject}\nשעת התחלה: {lesson.StartTimeString}\nמשך: {lesson.DurationMinutes} דקות\nהערות: {notesText}{recurringText}", "סגור");
        }
        else if (action == cancelActionText)
        {
            await HandleStudentCancellation(lesson);
        }
        else if (action == "📝 הוסף/ערוך הערה למורה")
        {
            await HandleAddEditNote(lesson);
        }
    }

    private async Task HandleStudentCancellation(ScheduleEntry lesson)
    {
        string promptMsg = lesson.IsRecurring
            ? "האם אתה בטוח שברצונך לבטל את השיעור הקבוע רק עבור השבוע הזה?"
            : "האם אתה בטוח שברצונך לבטל את השיעור הזה?";

        bool confirm = await Popups.ShowConfirm("ביטול שיעור", promptMsg, "כן, בטל", "לא, חזור");
        if (!confirm) return;

        try
        {
            if (lesson.IsRecurring)
            {
                var newCancel = new CancelledRecurringLesson
                {
                    DateString = lesson.DateString,
                    StartTime = lesson.StartTimeString,
                    StudentEmail = _studentEmail
                };
                await FirebaseService.Db.Child("CancelledRecurringLessons").PostAsync(newCancel);
                await SendNotificationEmail($"ביטול שיעור קבוע: {_studentName}", $"התלמיד/ה {_studentName} ביטל/ה באופן נקודתי את השיעור הקבוע שנקבע לתאריך {lesson.DateString} בשעה {lesson.StartTimeString}.");
            }
            else if (!string.IsNullOrEmpty(lesson.Id))
            {
                await FirebaseService.Db.Child("Lessons").Child(lesson.Id).DeleteAsync();
                await SendNotificationEmail($"ביטול שיעור: {_studentName}", $"התלמיד/ה {_studentName} ביטל/ה שיעור רגיל בתאריך {lesson.DateString} בשעה {lesson.StartTimeString}.");
            }

            await LoadLessonsFromCloud();
            await Popups.ShowAlert("בוטל", "השיעור בוטל בהצלחה.", "אישור");
        }
        catch (Exception ex)
        {
            AppLog.Error("HandleStudentCancellation", ex);
            await Popups.ShowAlert("שגיאה", "שגיאה בביטול השיעור.", "אישור");
        }
    }

    private async Task HandleAddEditNote(ScheduleEntry lesson)
    {
        string? newNote = await Popups.ShowPrompt("הערה למורה", "מה תרצה לכתוב לאופק? (למשל: נתמקד במשוואות)", "שמור", "ביטול", lesson.StudentNotes);

        if (newNote == null) return;

        try
        {
            var updateData = new Dictionary<string, object> { { "StudentNotes", newNote } };

            if (lesson.IsRecurring && !string.IsNullOrEmpty(lesson.RecurringId))
            {
                await FirebaseService.Db.Child("RecurringLessons").Child(lesson.RecurringId).PatchAsync(updateData);
            }
            else if (!string.IsNullOrEmpty(lesson.Id))
            {
                await FirebaseService.Db.Child("Lessons").Child(lesson.Id).PatchAsync(updateData);
            }

            await LoadLessonsFromCloud();
            await SendNotificationEmail($"עדכון הערה: {_studentName}", $"התלמיד/ה {_studentName} עדכן/ה את ההערה לשיעור ב-{lesson.DateString} ({lesson.StartTimeString}):\n\n\"{newNote}\"");
            await Popups.ShowAlert("הצלחה", "ההערה נשמרה בהצלחה.", "אישור");
        }
        catch (Exception ex)
        {
            AppLog.Error("HandleAddEditNote", ex);
            await Popups.ShowAlert("שגיאה", "לא הצלחנו לשמור את ההערה. אנא נסה שוב.", "סגור");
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

    // ==========================================
    // תפריט התלמיד
    // ==========================================

    private const string MenuProfile = "👤 הפרופיל שלי";
    private const string MenuFuture = "📅 שיעורים עתידיים";
    private const string MenuPast = "🕰️ היסטוריית שיעורים";
    private const string MenuContact = "📞 צור קשר עם המורה";

    private async void OnMenuClicked(object sender, EventArgs e)
    {
        string? choice = await Popups.ShowActionSheet("תפריט", "סגור", null, MenuProfile, MenuFuture, MenuPast, MenuContact);

        switch (choice)
        {
            case MenuProfile:
                await Navigation.PushAsync(new StudentProfilePage(_studentEmail));
                break;
            case MenuFuture:
                await ShowFutureLessons();
                break;
            case MenuPast:
                await ShowPastLessons();
                break;
            case MenuContact:
                await ShowContactOptions();
                break;
        }
    }

    private async Task ShowContactOptions()
    {
        const string whatsapp = "💬 שלח הודעת WhatsApp";
        const string call = "📞 חיוג למספר";
        const string copy = "📋 העתק מספר טלפון";

        string? choice = await Popups.ShowActionSheet("צור קשר עם אופק", "חזור",
            new PopupAction(whatsapp, Color.FromArgb("#25D366"), Colors.White),
            new PopupAction(call, Color.FromArgb("#3B82F6"), Colors.White),
            new PopupAction(copy, Color.FromArgb("#6B7280"), Colors.White));

        switch (choice)
        {
            case whatsapp:
                try
                {
                    await Launcher.OpenAsync($"https://wa.me/972{TEACHER_PHONE_NUMBER.Substring(1)}");
                }
                catch (Exception ex)
                {
                    AppLog.Error("Contact/WhatsApp", ex);
                    await Popups.ShowAlert("שגיאה", "לא הצלחנו לפתוח את WhatsApp", "סגור");
                }
                break;

            case call:
                try
                {
                    PhoneDialer.Open(TEACHER_PHONE_NUMBER);
                }
                catch (Exception ex)
                {
                    // למשל במחשב, שאין בו חייגן
                    AppLog.Error("Contact/PhoneDialer", ex);
                    await Popups.ShowAlert("לא זמין", $"לא ניתן לחייג מהמכשיר הזה.\nמספר הטלפון: {TEACHER_PHONE_NUMBER}", "סגור");
                }
                break;

            case copy:
                await Clipboard.SetTextAsync(TEACHER_PHONE_NUMBER);
                await Popups.ShowAlert("הועתק", "מספר הטלפון הועתק ללוח.", "אישור");
                break;

            case null:
                // "חזור" - חוזרים לתפריט הראשי
                OnMenuClicked(this, EventArgs.Empty);
                break;
        }
    }

    private static string FormatLesson(ScheduleEntry l) =>
        $"• {DateTime.Parse(l.DateString):dd/MM/yyyy} ב-{l.StartTimeString} ({(l.IsRecurring ? "קבוע - " : "")}{l.Subject})";

    private async Task ShowFutureLessons()
    {
        DateTime today = IsraelTime.Today;
        List<ScheduleEntry> mine;
        try
        {
            var result = await CloudFunctions.GetSchedule(today, today.AddDays(14));
            mine = result.Days.Values.SelectMany(d => d).Where(l => l.IsMine).ToList();
        }
        catch (Exception ex)
        {
            AppLog.Error("ShowFutureLessons", ex);
            await Popups.ShowAlert("שגיאה", "לא הצלחנו לטעון את השיעורים.", "סגור");
            return;
        }

        if (mine.Count == 0)
        {
            await Popups.ShowAlert("שיעורים עתידיים", "אין לך שיעורים מתוכננים בשבועיים הקרובים.", "סגור");
            return;
        }

        // ממיינים לפי תאריך ושעה (yyyy-MM-dd + HH:mm ממוינים נכון גם כטקסט)
        string list = string.Join("\n\n", mine.OrderBy(l => l.DateString + l.StartTimeString).Select(FormatLesson));
        await Popups.ShowAlert("השיעורים הקרובים שלך", list, "סגור");
    }

    private async Task ShowPastLessons()
    {
        DateTime today = IsraelTime.Today;
        List<ScheduleEntry> history;
        try
        {
            var result = await CloudFunctions.GetSchedule(today, today, includeHistory: true);
            history = result.History ?? new List<ScheduleEntry>();
        }
        catch (Exception ex)
        {
            AppLog.Error("ShowPastLessons", ex);
            await Popups.ShowAlert("שגיאה", "לא הצלחנו לטעון את ההיסטוריה.", "סגור");
            return;
        }

        if (history.Count == 0)
        {
            await Popups.ShowAlert("היסטוריית שיעורים", "עדיין אין לך היסטוריית שיעורים במערכת.", "סגור");
            return;
        }

        string list = string.Join("\n\n", history.Select(FormatLesson));
        await Popups.ShowAlert("10 השיעורים האחרונים", list, "סגור");
    }
}

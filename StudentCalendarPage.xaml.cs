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
    private List<LessonSession> _scheduledLessons = new List<LessonSession>();
    private List<RecurringBlock> _recurringBlocks = new List<RecurringBlock>(); 
    private List<RecurringLesson> _recurringLessons = new List<RecurringLesson>(); 
    private List<CancelledRecurringLesson> _cancelledRecurringLessons = new List<CancelledRecurringLesson>(); 
    private string _studentName;
    private string _studentEmail;

    
    private const string TEACHER_PHONE_NUMBER = "0558824368";



    public StudentCalendarPage(string studentName, string studentEmail)
    {
        InitializeComponent();
        _studentName = studentName;
        _studentEmail = studentEmail; 
        
        _currentSelectedDate = DateTime.Today;
        UpdateWeekDisplay();
        GenerateDaysBar();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadLessonsFromCloud();
    }

    private async Task LoadLessonsFromCloud()
    {
        try
        {
            var lessons = await FirebaseService.Db.Child("Lessons").OnceAsync<LessonSession>();
            var rBlocks = await FirebaseService.Db.Child("RecurringBlocks").OnceAsync<RecurringBlock>();
            var rLessons = await FirebaseService.Db.Child("RecurringLessons").OnceAsync<RecurringLesson>();
            var cLessons = await FirebaseService.Db.Child("CancelledRecurringLessons").OnceAsync<CancelledRecurringLesson>();

            string uid = FirebaseService.CurrentUid;
            var updatedStudent = uid == null ? null : await FirebaseService.Db.Child("Students").Child(uid).OnceSingleAsync<StudentModel>();
            if (updatedStudent != null)
            {
                _studentName = updatedStudent.FullName;
            }

            _scheduledLessons.Clear();
            foreach (var item in lessons) _scheduledLessons.Add(item.Object);

            _recurringBlocks.Clear();
            foreach (var item in rBlocks) _recurringBlocks.Add(item.Object);

            _recurringLessons.Clear();
            foreach (var item in rLessons) _recurringLessons.Add(item.Object);

            _cancelledRecurringLessons.Clear();
            foreach (var item in cLessons) _cancelledRecurringLessons.Add(item.Object);

            GenerateTimeSlots();
        }
        catch (Exception ex)
        {
            AppLog.Error("StudentCalendar.LoadLessonsFromCloud", ex);
            await Popups.ShowAlert("שגיאה", "לא הצלחנו לטעון את היומן.", "סגור");
        }
    }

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
        GenerateTimeSlots(); 
    }

    private void GenerateTimeSlots()
    {
        TimeSlotsLayout.Children.Clear();

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Saturday)
        {
            TimeSlotsLayout.Children.Add(new Label { Text = "שבת מנוחה! אין שיעורים היום 🌴", HorizontalOptions = LayoutOptions.Center, FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#2B0B98"), Margin = new Thickness(0, 80, 0, 0) });
            return; 
        }

        TimeSpan startTime = new TimeSpan(10, 0, 0);
        TimeSpan endTime = new TimeSpan(21, 0, 0);

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Friday) endTime = new TimeSpan(13, 45, 0); 

        DateTime targetDate = _currentSelectedDate.Date;
        string targetDateStr = targetDate.ToString("yyyy-MM-dd");
        int currentDayInt = (int)targetDate.DayOfWeek;
        
        var todaysLessons = _scheduledLessons.Where(l => l.DateString == targetDateStr).ToList();
        
        foreach (var rb in _recurringBlocks.Where(r => r.DayOfWeek == currentDayInt))
        {
            if (!string.IsNullOrEmpty(rb.ValidFromDateString) && DateTime.TryParse(rb.ValidFromDateString, out DateTime dtFrom) && targetDate < dtFrom.Date) continue;
            if (!string.IsNullOrEmpty(rb.ValidUntilDateString) && DateTime.TryParse(rb.ValidUntilDateString, out DateTime dtUntil) && targetDate > dtUntil.Date) continue;

            int blockDuration = (int)(TimeSpan.Parse(rb.EndTime) - TimeSpan.Parse(rb.StartTime)).TotalMinutes;
            int actualDuration = blockDuration - 15;
            if (actualDuration < 0) actualDuration = 0;

            todaysLessons.Add(new LessonSession { DateString = targetDateStr, StartTimeString = rb.StartTime, StudentEmail = "BlockedRecurring", DurationMinutes = actualDuration });        
        }

        foreach (var rl in _recurringLessons.Where(r => r.DayOfWeek == currentDayInt))
        {
            if (!string.IsNullOrEmpty(rl.ValidFromDateString) && DateTime.TryParse(rl.ValidFromDateString, out DateTime dtFrom) && targetDate < dtFrom.Date) continue;
            if (!string.IsNullOrEmpty(rl.ValidUntilDateString) && DateTime.TryParse(rl.ValidUntilDateString, out DateTime dtUntil) && targetDate > dtUntil.Date) continue;

            bool isCancelledThisWeek = _cancelledRecurringLessons.Any(c => c.DateString == targetDateStr && c.StartTime == rl.StartTime && !string.IsNullOrEmpty(c.StudentEmail) && c.StudentEmail == rl.StudentEmail);            
            if (!isCancelledThisWeek)
            {
                todaysLessons.Add(new LessonSession { DateString = targetDateStr, StartTimeString = rl.StartTime, StudentName = rl.StudentName, StudentEmail = rl.StudentEmail, Subject = rl.Subject, DurationMinutes = rl.DurationMinutes, IsRecurring = true });
            }
        }

        bool hasLessonToday = todaysLessons.Any(l => l.StudentEmail == _studentEmail);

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
                bool isMyLesson = currentLesson.StudentEmail == _studentEmail;

                if (isMyLesson)
                {
                    string prefix = currentLesson.IsRecurring ? "🔁 השיעור הקבוע שלי" : "📚 השיעור שלי";
                    slotFrame.BackgroundColor = Color.FromArgb("#E0E7FF"); 
                    slotFrame.BorderColor = Color.FromArgb("#818CF8");
                    slotFrame.Content = new Label { Text = $"{prefix}\n{currentLesson.DurationMinutes} דקות", TextColor = Color.FromArgb("#3730A3"), FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };

                    tapGesture.Tapped += (s, e) => OnLessonTapped(currentLesson, true);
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
                bool isPastSlot = _currentSelectedDate.Date < DateTime.Today || 
                  (_currentSelectedDate.Date == DateTime.Today && startTime < DateTime.Now.TimeOfDay.Add(TimeSpan.FromMinutes(60))) ||
                  _currentSelectedDate.Date > DateTime.Today.AddDays(14); 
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

    private async void OnFreeSlotTapped(string slotTimeStr)
    {
        if (_currentSelectedDate.Date < DateTime.Today) { await Popups.ShowAlert("תאריך לא חוקי", "לא ניתן לקבוע שיעורים בתאריכים שכבר עברו.", "הבנתי"); return; }
        TimeSpan selectedTime = TimeSpan.Parse(slotTimeStr);
        if (_currentSelectedDate.Date == DateTime.Today && selectedTime < DateTime.Now.TimeOfDay) { await Popups.ShowAlert("שעה לא חוקית", "השעה הזו כבר עברה.", "הבנתי"); return; }
        if (_currentSelectedDate.Date > DateTime.Today.AddDays(14))
        {
            await Popups.ShowAlert("התראה", "לא ניתן לקבוע שיעור יותר משבועיים מראש.", "הבנתי");
            return;
        }

        DateTime targetDate = _currentSelectedDate.Date;
        string targetDateStr = targetDate.ToString("yyyy-MM-dd");
        int currentDayInt = (int)targetDate.DayOfWeek;
        
        bool hasLessonToday = _scheduledLessons.Any(l => l.DateString == targetDateStr && l.StudentEmail == _studentEmail) || 
                              _recurringLessons.Any(r => r.DayOfWeek == currentDayInt && r.StudentEmail == _studentEmail && 
                              (string.IsNullOrEmpty(r.ValidFromDateString) || (DateTime.TryParse(r.ValidFromDateString, out DateTime dtf) && targetDate >= dtf.Date)) &&
                              (string.IsNullOrEmpty(r.ValidUntilDateString) || (DateTime.TryParse(r.ValidUntilDateString, out DateTime dtu) && targetDate <= dtu.Date)) &&
                              !_cancelledRecurringLessons.Any(c => c.DateString == targetDateStr && c.StartTime == r.StartTime && !string.IsNullOrEmpty(c.StudentEmail) && c.StudentEmail == _studentEmail));
            
        if (hasLessonToday)
        {
            await Popups.ShowAlert("הגבלת שיעורים", "ניתן לקבוע רק שיעור אחד ביום.", "הבנתי");
            return;
        }

        string durationAction = await Popups.ShowActionSheet($"קביעת שיעור לשעה {slotTimeStr}\nבחר משך שיעור:", "ביטול", null, "שיעור רגיל (שעה)", "שיעור כפול (שעתיים)");
        if (durationAction == "ביטול" || string.IsNullOrEmpty(durationAction)) return;
        int duration = durationAction.Contains("שעתיים") ? 120 : 60;

        var todaysLessons = _scheduledLessons.Where(l => l.DateString == targetDateStr).ToList();
        
        foreach (var rb in _recurringBlocks.Where(r => r.DayOfWeek == currentDayInt))
        {
            if (!string.IsNullOrEmpty(rb.ValidFromDateString) && DateTime.TryParse(rb.ValidFromDateString, out DateTime dtFrom) && targetDate < dtFrom.Date) continue;
            if (!string.IsNullOrEmpty(rb.ValidUntilDateString) && DateTime.TryParse(rb.ValidUntilDateString, out DateTime dtUntil) && targetDate > dtUntil.Date) continue;

            int blockDuration = (int)(TimeSpan.Parse(rb.EndTime) - TimeSpan.Parse(rb.StartTime)).TotalMinutes;
            todaysLessons.Add(new LessonSession { DateString = targetDateStr, StartTimeString = rb.StartTime, DurationMinutes = blockDuration - 15 });        
        }
        
        foreach (var rl in _recurringLessons.Where(r => r.DayOfWeek == currentDayInt))
        {
            if (!string.IsNullOrEmpty(rl.ValidFromDateString) && DateTime.TryParse(rl.ValidFromDateString, out DateTime dtFrom) && targetDate < dtFrom.Date) continue;
            if (!string.IsNullOrEmpty(rl.ValidUntilDateString) && DateTime.TryParse(rl.ValidUntilDateString, out DateTime dtUntil) && targetDate > dtUntil.Date) continue;

            if (!_cancelledRecurringLessons.Any(c => c.DateString == targetDateStr && c.StartTime == rl.StartTime && !string.IsNullOrEmpty(c.StudentEmail) && c.StudentEmail == rl.StudentEmail))
            {
                todaysLessons.Add(new LessonSession { DateString = targetDateStr, StartTimeString = rl.StartTime, DurationMinutes = rl.DurationMinutes });
            }
        }

        TimeSpan requestedStartTime = TimeSpan.Parse(slotTimeStr);
        TimeSpan requestedEndTime = requestedStartTime.Add(TimeSpan.FromMinutes(duration + 15)); 

        bool hasConflict = false;
        foreach (var existingLesson in todaysLessons)
        {
            if (TimeSpan.TryParse(existingLesson.StartTimeString, out TimeSpan existingStart))
            {
                TimeSpan existingEnd = existingStart.Add(TimeSpan.FromMinutes(existingLesson.TotalBlockedMinutes));
                if (requestedStartTime < existingEnd && requestedEndTime > existingStart) { hasConflict = true; break; }
            }
        }

        if (hasConflict) { await Popups.ShowAlert("זמן חופף", "הזמן מתנגש לזמן של שיעור אחר או זמן חסום.", "הבנתי"); return; }
        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Friday && requestedEndTime > new TimeSpan(14, 0, 0)) { await Popups.ShowAlert("שגיאה", "בשישי לא ניתן לסיים אחרי 14:00.", "הבנתי"); return; }

        string subjectAction = await Popups.ShowActionSheet("בחר מקצוע:", "ביטול", null, "מתמטיקה", "מדעי המחשב");
        if (subjectAction == "ביטול" || string.IsNullOrEmpty(subjectAction)) return;

        string notes = await Popups.ShowPrompt("הערות לשיעור (אופציונלי)", "יש חומר ספציפי שתרצה שנעבור עליו?", "אישור", "דלג");

        var newLesson = new LessonSession { DateString = targetDateStr, StartTimeString = slotTimeStr, StudentName = _studentName, StudentEmail = _studentEmail, Subject = subjectAction, DurationMinutes = duration, StudentNotes = notes ?? "" };
        
        try
        {
            await FirebaseService.Db.Child("Lessons").PostAsync(newLesson);
            AppLog.Info($"Lesson saved: {targetDateStr} {slotTimeStr} for {_studentEmail}");
        }
        catch (Exception ex)
        {
            AppLog.Error("OnFreeSlotTapped/PostAsync", ex);
            await Popups.ShowAlert("שגיאה", $"השיעור לא נשמר. נסה שוב.\n\n({ex.GetType().Name}: {ex.Message})", "סגור");
            return;
        }

        await SendNotificationEmail($"שיעור חדש נקבע: {_studentName}", $"התלמיד/ה {_studentName} קבע/ה שיעור ב{subjectAction} לתאריך {targetDateStr} ב-{slotTimeStr} למשך {duration} דקות.\nהערות: {notes}");

        await LoadLessonsFromCloud();
    }

    private async void OnLessonTapped(LessonSession lesson, bool isMyLesson)
    {
        if (!isMyLesson) return;

        TimeSpan lessonTime = TimeSpan.Parse(lesson.StartTimeString);

        if (_currentSelectedDate.Date < DateTime.Today || 
            (_currentSelectedDate.Date == DateTime.Today && lessonTime < DateTime.Now.TimeOfDay))
        {
            await Popups.ShowAlert("שיעור שהסתיים", "השיעור הזה כבר עבר ולכן אי אפשר לערוך או לבטל אותו.", "הבנתי");
            return; 
        }

        string actionTitle = lesson.IsRecurring ? $"השיעור הקבוע שלי ({lesson.StartTimeString})" : $"השיעור שלי ({lesson.StartTimeString})";
        string cancelActionText = lesson.IsRecurring ? "❌ בטל שיעור רק לשבוע זה" : "❌ בטל שיעור";

        string action = await Popups.ShowActionSheet(actionTitle, "סגור", null, cancelActionText, "📝 הוסף/ערוך הערה למורה", "ℹ️ צפה בפרטים מלאים");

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

    private async Task HandleStudentCancellation(LessonSession lesson)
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
            else
            {
                var lessons = await FirebaseService.Db.Child("Lessons").OnceAsync<LessonSession>();
                var lessonToDelete = lessons.FirstOrDefault(l => l.Object.DateString == lesson.DateString && l.Object.StartTimeString == lesson.StartTimeString && l.Object.StudentEmail == _studentEmail);

                if (lessonToDelete != null)
                {
                    await FirebaseService.Db.Child("Lessons").Child(lessonToDelete.Key).DeleteAsync();
                    await SendNotificationEmail($"ביטול שיעור: {_studentName}", $"התלמיד/ה {_studentName} ביטל/ה שיעור רגיל בתאריך {lesson.DateString} בשעה {lesson.StartTimeString}.");
                }
            }

            await LoadLessonsFromCloud();
            await Popups.ShowAlert("בוטל", "השיעור בוטל בהצלחה.", "אישור");
        }
        catch (Exception ex)
        {
            await Popups.ShowAlert("שגיאה", "שגיאה בביטול השיעור.", "אישור");
        }
    }

    private async Task HandleAddEditNote(LessonSession lesson)
    {
        string newNote = await Popups.ShowPrompt("הערה למורה", "מה תרצה לכתוב לאופק? (למשל: נתמקד במשוואות)", "שמור", "ביטול", lesson.StudentNotes);

        if (newNote == null) return; 

        try
        {
            if (lesson.IsRecurring)
            {
                DateTime targetDate = _currentSelectedDate.Date;
                var rLessons = await FirebaseService.Db.Child("RecurringLessons").OnceAsync<RecurringLesson>();
                var rLessonToUpdate = rLessons.FirstOrDefault(r => 
                    r.Object.StartTime == lesson.StartTimeString && 
                    r.Object.StudentEmail == lesson.StudentEmail && 
                    r.Object.DayOfWeek == (int)targetDate.DayOfWeek &&
                    (string.IsNullOrEmpty(r.Object.ValidUntilDateString) || (DateTime.TryParse(r.Object.ValidUntilDateString, out DateTime vu) && targetDate <= vu.Date)));

                if (rLessonToUpdate != null)
                {
                    var updateData = new Dictionary<string, object> { { "StudentNotes", newNote } };
                    await FirebaseService.Db.Child("RecurringLessons").Child(rLessonToUpdate.Key).PatchAsync(updateData);
                }
            }
            else
            {
                var lessons = await FirebaseService.Db.Child("Lessons").OnceAsync<LessonSession>();
                var lessonToUpdate = lessons.FirstOrDefault(l => 
                    l.Object.DateString == lesson.DateString && 
                    l.Object.StartTimeString == lesson.StartTimeString && 
                    l.Object.StudentEmail == lesson.StudentEmail);

                if (lessonToUpdate != null)
                {
                    var updateData = new Dictionary<string, object> { { "StudentNotes", newNote } };
                    await FirebaseService.Db.Child("Lessons").Child(lessonToUpdate.Key).PatchAsync(updateData);
                }
            }

            await LoadLessonsFromCloud(); 
            await SendNotificationEmail($"עדכון הערה: {_studentName}", $"התלמיד/ה {_studentName} עדכן/ה את ההערה לשיעור ב-{lesson.DateString} ({lesson.StartTimeString}):\n\n\"{newNote}\"");
            await Popups.ShowAlert("הצלחה", "ההערה נשמרה בהצלחה.", "אישור");
        }
        catch (Exception ex)
        {
            await Popups.ShowAlert("שגיאה", "לא הצלחנו לשמור את ההערה. אנא נסה שוב.", "סגור");
        }
    }

    private void OnPreviousWeekClicked(object? sender, EventArgs e)
    {
        _currentSelectedDate = _currentSelectedDate.AddDays(-7);
        UpdateWeekDisplay();
        GenerateDaysBar();
        GenerateTimeSlots();
    }

    private void OnNextWeekClicked(object? sender, EventArgs e)
    {
        _currentSelectedDate = _currentSelectedDate.AddDays(7);
        UpdateWeekDisplay();
        GenerateDaysBar();
        GenerateTimeSlots();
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

    private Task ShowFutureLessons()
    {
        DateTime today = DateTime.Today;
        DateTime twoWeeksFromNow = today.AddDays(14);
        var futureLessons = new List<(DateTime Date, string Text)>();

        foreach (var lesson in _scheduledLessons.Where(l => l.StudentEmail == _studentEmail))
        {
            if (DateTime.TryParse(lesson.DateString, out DateTime lessonDate) && lessonDate >= today && lessonDate <= twoWeeksFromNow)
            {
                futureLessons.Add((lessonDate + TimeSpan.Parse(lesson.StartTimeString), $"• {lessonDate:dd/MM/yyyy} ב-{lesson.StartTimeString} ({lesson.Subject})"));
            }
        }

        foreach (var rLesson in _recurringLessons.Where(r => r.StudentEmail == _studentEmail))
        {
            for (int i = 0; i <= 14; i++)
            {
                DateTime checkDate = today.AddDays(i);
                if ((int)checkDate.DayOfWeek != rLesson.DayOfWeek) continue;

                string checkDateStr = checkDate.ToString("yyyy-MM-dd");
                if (!string.IsNullOrEmpty(rLesson.ValidFromDateString) && DateTime.TryParse(rLesson.ValidFromDateString, out DateTime dtFrom) && checkDate < dtFrom.Date) continue;
                if (!string.IsNullOrEmpty(rLesson.ValidUntilDateString) && DateTime.TryParse(rLesson.ValidUntilDateString, out DateTime dtUntil) && checkDate > dtUntil.Date) continue;

                if (!_cancelledRecurringLessons.Any(c => c.DateString == checkDateStr && c.StartTime == rLesson.StartTime && c.StudentEmail == _studentEmail))
                {
                    futureLessons.Add((checkDate + TimeSpan.Parse(rLesson.StartTime), $"• {checkDate:dd/MM/yyyy} ב-{rLesson.StartTime} (קבוע - {rLesson.Subject})"));
                }
            }
        }

        if (futureLessons.Count == 0)
            return Popups.ShowAlert("שיעורים עתידיים", "אין לך שיעורים מתוכננים בשבועיים הקרובים.", "סגור");

        // ממיינים לפי תאריך אמיתי (מיון לפי הטקסט dd/MM היה מסדר לא נכון בין חודשים)
        string list = string.Join("\n\n", futureLessons.OrderBy(x => x.Date).Select(x => x.Text));
        return Popups.ShowAlert("השיעורים הקרובים שלך", list, "סגור");
    }

    private Task ShowPastLessons()
    {
        DateTime today = DateTime.Today;
        var pastLessons = new List<(DateTime Date, string Text)>();

        foreach (var lesson in _scheduledLessons.Where(l => l.StudentEmail == _studentEmail))
        {
            if (DateTime.TryParse(lesson.DateString, out DateTime lessonDate) && lessonDate < today)
            {
                pastLessons.Add((lessonDate + TimeSpan.Parse(lesson.StartTimeString), $"• {lessonDate:dd/MM/yyyy} ב-{lesson.StartTimeString} ({lesson.Subject})"));
            }
        }

        if (pastLessons.Count == 0)
            return Popups.ShowAlert("היסטוריית שיעורים", "עדיין אין לך היסטוריית שיעורים במערכת.", "סגור");

        string list = string.Join("\n\n", pastLessons.OrderByDescending(x => x.Date).Take(10).Select(x => x.Text));
        return Popups.ShowAlert("10 השיעורים האחרונים", list, "סגור");
    }
}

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
    private List<LessonSession> _scheduledLessons = new List<LessonSession>();
    private List<RecurringBlock> _recurringBlocks = new List<RecurringBlock>(); 
    private List<RecurringLesson> _recurringLessons = new List<RecurringLesson>(); 
    private List<CancelledRecurringLesson> _cancelledRecurringLessons = new List<CancelledRecurringLesson>(); 
    
    private FirebaseClient firebaseClient = new FirebaseClient("https://ofeks-app-default-rtdb.europe-west1.firebasedatabase.app/");

    // ==========================================
    // מנוע החלונות המעוצבים (Popups Engine)
    // ==========================================
    private TaskCompletionSource<bool> _alertTcs;
    private TaskCompletionSource<bool> _confirmTcs;
    private TaskCompletionSource<string> _actionSheetTcs;
    private TaskCompletionSource<string> _promptTcs;

    private void CloseAllPopups_Tapped(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false;
        CustomAlertPopup.IsVisible = false;
        CustomConfirmPopup.IsVisible = false;
        CustomPromptPopup.IsVisible = false;
        CustomActionSheetPopup.IsVisible = false;
        
        _alertTcs?.TrySetResult(true);
        _confirmTcs?.TrySetResult(false);
        _actionSheetTcs?.TrySetResult(null);
        _promptTcs?.TrySetResult(null);
    }

    private Task ShowCustomAlert(string title, string message, string cancel = "אישור")
    {
        AlertTitleLabel.Text = title;
        AlertMessageLabel.Text = message;
        AlertOkButton.Text = cancel;
        
        OverlayBackground.IsVisible = true;
        CustomAlertPopup.IsVisible = true;
        
        _alertTcs = new TaskCompletionSource<bool>();
        return _alertTcs.Task;
    }

    private void AlertOk_Clicked(object sender, EventArgs e) { CloseAllPopups_Tapped(null, null); }

    private Task<bool> ShowCustomConfirm(string title, string message, string accept = "כן", string cancel = "לא")
    {
        ConfirmTitleLabel.Text = title;
        ConfirmMessageLabel.Text = message;
        ConfirmOkButton.Text = accept;
        ConfirmCancelButton.Text = cancel;
        
        OverlayBackground.IsVisible = true;
        CustomConfirmPopup.IsVisible = true;
        
        _confirmTcs = new TaskCompletionSource<bool>();
        return _confirmTcs.Task;
    }

    private void ConfirmCancel_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomConfirmPopup.IsVisible = false;
        _confirmTcs?.TrySetResult(false);
    }

    private void ConfirmOk_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomConfirmPopup.IsVisible = false;
        _confirmTcs?.TrySetResult(true);
    }

    private Task<string> ShowCustomPrompt(string title, string message, string accept = "אישור", string cancel = "ביטול")
    {
        PromptTitleLabel.Text = title;
        PromptMessageLabel.Text = message;
        PromptOkButton.Text = accept;
        PromptCancelButton.Text = cancel;
        PromptEntry.Text = ""; 
        
        OverlayBackground.IsVisible = true;
        CustomPromptPopup.IsVisible = true;
        
        _promptTcs = new TaskCompletionSource<string>();
        return _promptTcs.Task;
    }

    private void PromptCancel_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomPromptPopup.IsVisible = false;
        _promptTcs?.TrySetResult(null); 
    }

    private void PromptOk_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomPromptPopup.IsVisible = false;
        _promptTcs?.TrySetResult(PromptEntry.Text);
    }

    private Task<string> ShowCustomActionSheet(string title, string cancel, string destruction, params string[] buttons)
    {
        ActionSheetTitleLabel.Text = title;
        ActionSheetCancelButton.Text = cancel;
        ActionSheetButtonsContainer.Children.Clear();
        
        _actionSheetTcs = new TaskCompletionSource<string>();

        if (!string.IsNullOrEmpty(destruction))
        {
            var btn = new Button { Text = destruction, BackgroundColor = Color.FromArgb("#FEE2E2"), TextColor = Color.FromArgb("#EF4444"), CornerRadius = 10, FontAttributes = FontAttributes.Bold };
            btn.Clicked += (s, e) => { OverlayBackground.IsVisible = false; CustomActionSheetPopup.IsVisible = false; _actionSheetTcs.TrySetResult(destruction); };
            ActionSheetButtonsContainer.Children.Add(btn);
        }

        if (buttons != null)
        {
            foreach (var bText in buttons)
            {
                var btn = new Button { Text = bText, BackgroundColor = Color.FromArgb("#F3F4F6"), TextColor = Color.FromArgb("#333333"), CornerRadius = 10, FontAttributes = FontAttributes.Bold };
                btn.Clicked += (s, e) => { OverlayBackground.IsVisible = false; CustomActionSheetPopup.IsVisible = false; _actionSheetTcs.TrySetResult(bText); };
                ActionSheetButtonsContainer.Children.Add(btn);
            }
        }

        OverlayBackground.IsVisible = true;
        CustomActionSheetPopup.IsVisible = true;
        
        return _actionSheetTcs.Task;
    }

    private void ActionSheetCancel_Clicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false; CustomActionSheetPopup.IsVisible = false;
        _actionSheetTcs?.TrySetResult(ActionSheetCancelButton.Text); 
    }
    // ==========================================


    public AdminDashboardPage()
    {
        InitializeComponent();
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
            var lessons = await firebaseClient.Child("Lessons").OnceAsync<LessonSession>();
            var rBlocks = await firebaseClient.Child("RecurringBlocks").OnceAsync<RecurringBlock>(); 
            var rLessons = await firebaseClient.Child("RecurringLessons").OnceAsync<RecurringLesson>(); 
            var cLessons = await firebaseClient.Child("CancelledRecurringLessons").OnceAsync<CancelledRecurringLesson>(); 

            var studentsData = await firebaseClient.Child("Students").OnceAsync<StudentModel>();
            
            var studentNamesMap = new Dictionary<string, string>();
            foreach (var s in studentsData)
            {
                if (!string.IsNullOrEmpty(s.Object.Email) && !studentNamesMap.ContainsKey(s.Object.Email))
                {
                    studentNamesMap[s.Object.Email] = s.Object.FullName;
                }
            }

            _scheduledLessons.Clear();
            foreach (var item in lessons)
            {
                var lesson = item.Object;
                if (!string.IsNullOrEmpty(lesson.StudentEmail) && studentNamesMap.ContainsKey(lesson.StudentEmail))
                {
                    lesson.StudentName = studentNamesMap[lesson.StudentEmail];
                }
                _scheduledLessons.Add(lesson);
            }

            _recurringBlocks.Clear();
            foreach (var item in rBlocks) _recurringBlocks.Add(item.Object);

            _recurringLessons.Clear();
            foreach (var item in rLessons)
            {
                var rLesson = item.Object;
                if (!string.IsNullOrEmpty(rLesson.StudentEmail) && studentNamesMap.ContainsKey(rLesson.StudentEmail))
                {
                    rLesson.StudentName = studentNamesMap[rLesson.StudentEmail];
                }
                _recurringLessons.Add(rLesson);
            }

            _cancelledRecurringLessons.Clear();
            foreach (var item in cLessons) _cancelledRecurringLessons.Add(item.Object);
            
            GenerateTimeSlots();
        }
        catch (Exception ex)
        {
            await ShowCustomAlert("שגיאת תקשורת", "לא הצלחנו לטעון נתונים מהענן.", "סגור");
        }
    }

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

        TimeSpan startTime = new TimeSpan(10, 0, 0);
        TimeSpan endTime = new TimeSpan(21, 0, 0);

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Friday)
        {
            endTime = new TimeSpan(13, 45, 0); 
        }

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

            todaysLessons.Add(new LessonSession {
                DateString = targetDateStr,
                StartTimeString = rb.StartTime,
                StudentName = $"חסימה קבועה עד {rb.EndTime}",
                StudentEmail = "BlockedRecurring",
                Subject = "-",
                DurationMinutes = actualDuration,
                StudentNotes = ""
            });
        }

        foreach (var rl in _recurringLessons.Where(r => r.DayOfWeek == currentDayInt))
        {
            if (!string.IsNullOrEmpty(rl.ValidFromDateString) && DateTime.TryParse(rl.ValidFromDateString, out DateTime dtFrom) && targetDate < dtFrom.Date) continue;
            if (!string.IsNullOrEmpty(rl.ValidUntilDateString) && DateTime.TryParse(rl.ValidUntilDateString, out DateTime dtUntil) && targetDate > dtUntil.Date) continue;

            bool isCancelledThisWeek = _cancelledRecurringLessons.Any(c => c.DateString == targetDateStr && c.StartTime == rl.StartTime && !string.IsNullOrEmpty(c.StudentEmail) && c.StudentEmail == rl.StudentEmail);
            if (!isCancelledThisWeek)
            {
                todaysLessons.Add(new LessonSession {
                    DateString = targetDateStr,
                    StartTimeString = rl.StartTime,
                    StudentName = rl.StudentName,
                    StudentEmail = rl.StudentEmail,
                    Subject = rl.Subject,
                    DurationMinutes = rl.DurationMinutes,
                    StudentNotes = "שיעור קבוע",
                    IsRecurring = true
                });
            }
        }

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
                bool isBlocked = currentLesson.StudentEmail == "Blocked" || currentLesson.StudentEmail == "BlockedRecurring";
                bool isRecurringAction = currentLesson.StudentEmail == "BlockedRecurring" || currentLesson.IsRecurring;

                slotFrame.BackgroundColor = isBlocked ? Color.FromArgb("#FEE2E2") : Color.FromArgb("#E0E7FF"); 
                slotFrame.BorderColor = isBlocked ? Color.FromArgb("#F87171") : Color.FromArgb("#818CF8");
                slotFrame.HeightRequest = currentLesson.DurationMinutes > 60 ? (currentLesson.DurationMinutes / 60.0) * 50 : 60;

                string prefixText = isRecurringAction ? "🔁" : (isBlocked ? "⛔" : "📚");

                slotFrame.Content = new Label
                {
                    Text = isBlocked ? $"{prefixText} {currentLesson.StudentName}" : $"{prefixText} {currentLesson.StudentName} ({currentLesson.Subject})\n{currentLesson.DurationMinutes} דקות",
                    TextColor = isBlocked ? Color.FromArgb("#991B1B") : Color.FromArgb("#3730A3"),
                    FontAttributes = FontAttributes.Bold,
                    VerticalOptions = LayoutOptions.Center
                };

                tapGesture.Tapped += (s, e) => OnLessonTapped(currentLesson);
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

    private async void OnFreeSlotTapped(string slotTimeStr)
    {
        string durationAction = await ShowCustomActionSheet(
            $"פעולה לשעה {slotTimeStr}:", 
            "ביטול", null, 
            "קבע שיעור רגיל (שעה)", "קבע שיעור רגיל (שעתיים)", 
            "🔁 קבע שיעור קבוע (שעה)", "🔁 קבע שיעור קבוע (שעתיים)",
            "⛔ חסימה חד-פעמית", "🔁 חסימה קבועה (כל שבוע)");
        
        if (durationAction == "ביטול" || string.IsNullOrEmpty(durationAction)) return;

        DateTime targetDate = _currentSelectedDate.Date;
        string targetDateStr = targetDate.ToString("yyyy-MM-dd");
        int currentDayInt = (int)targetDate.DayOfWeek;

        var todaysLessons = _scheduledLessons.Where(l => l.DateString == targetDateStr).ToList();
        
        foreach (var rb in _recurringBlocks.Where(r => r.DayOfWeek == currentDayInt))
        {
            if (!string.IsNullOrEmpty(rb.ValidFromDateString) && DateTime.TryParse(rb.ValidFromDateString, out DateTime dtFrom) && targetDate < dtFrom.Date) continue;
            if (!string.IsNullOrEmpty(rb.ValidUntilDateString) && DateTime.TryParse(rb.ValidUntilDateString, out DateTime dtUntil) && targetDate > dtUntil.Date) continue;
            
            int blockDuration = (int)(TimeSpan.Parse(rb.EndTime) - TimeSpan.Parse(rb.StartTime)).TotalMinutes;
            int actualDb = blockDuration - 15;
            if (actualDb < 0) actualDb = 0;
            todaysLessons.Add(new LessonSession { DateString = targetDateStr, StartTimeString = rb.StartTime, DurationMinutes = actualDb });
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

        if (durationAction == "🔁 חסימה קבועה (כל שבוע)")
        {
            string endTimeAction = await ShowCustomPrompt("חסימה קבועה", $"הגדרת חסימה קבועה לכל יום בשבוע זה\nהחל מ-{slotTimeStr}\nעד איזו שעה?", "אישור", "ביטול");
            if (string.IsNullOrWhiteSpace(endTimeAction)) return;

            if (TimeSpan.TryParse(endTimeAction, out TimeSpan endTime) && TimeSpan.TryParse(slotTimeStr, out TimeSpan startTime))
            {
                if (endTime <= startTime) { await ShowCustomAlert("שגיאה", "שעת הסיום חייבת להיות מאוחרת מההתחלה.", "הבנתי"); return; }
                
                bool hasConflict = false;
                foreach (var existingLesson in todaysLessons)
                {
                    if (TimeSpan.TryParse(existingLesson.StartTimeString, out TimeSpan lessonStart))
                    {
                        TimeSpan lessonEnd = lessonStart.Add(TimeSpan.FromMinutes(existingLesson.TotalBlockedMinutes));
                        if (startTime < lessonEnd && endTime > lessonStart) { hasConflict = true; break; }
                    }
                }

                if (hasConflict) 
                { 
                    await ShowCustomAlert("חסימה נדחתה", "לא ניתן לחסום זמן זה באופן קבוע, כיוון שכבר קיים בו שיעור (רגיל או קבוע). אנא פנה את המשבצת קודם.", "הבנתי"); 
                    return; 
                }

                var newRecurring = new RecurringBlock { 
                    DayOfWeek = currentDayInt, 
                    StartTime = slotTimeStr, 
                    EndTime = endTimeAction,
                    ValidFromDateString = targetDateStr 
                };
                await firebaseClient.Child("RecurringBlocks").PostAsync(newRecurring);
                await LoadLessonsFromCloud();
            }
            return;
        }

        if (durationAction == "⛔ חסימה חד-פעמית")
        {
            string endTimeAction = await ShowCustomPrompt("חסימת שעות", $"החל מ-{slotTimeStr}\nעד איזו שעה ברצונך לחסום?", "אישור", "ביטול");
            if (string.IsNullOrWhiteSpace(endTimeAction)) return;

            if (TimeSpan.TryParse(endTimeAction, out TimeSpan endTime) && TimeSpan.TryParse(slotTimeStr, out TimeSpan startTime))
            {
                if (endTime <= startTime) { await ShowCustomAlert("שגיאה", "שעת הסיום חייבת להיות מאוחרת מההתחלה.", "הבנתי"); return; }

                bool hasConflict = false;
                foreach (var existingLesson in todaysLessons)
                {
                    if (TimeSpan.TryParse(existingLesson.StartTimeString, out TimeSpan lessonStart))
                    {
                        TimeSpan lessonEnd = lessonStart.Add(TimeSpan.FromMinutes(existingLesson.TotalBlockedMinutes));
                        if (startTime < lessonEnd && endTime > lessonStart) { hasConflict = true; break; }
                    }
                }

                if (hasConflict) { await ShowCustomAlert("חסימה נדחתה", "לא ניתן לחסום זמן זה כיוון שקיים בו שיעור.", "הבנתי"); return; }

                int totalMinutesToBlock = (int)(endTime - startTime).TotalMinutes;
                int actualDurationForDb = totalMinutesToBlock - 15;
                if (actualDurationForDb < 0) actualDurationForDb = 0;

                var blockedLesson = new LessonSession { DateString = targetDateStr, StartTimeString = slotTimeStr, StudentName = $"זמן חסום עד {endTimeAction}", StudentEmail = "Blocked", Subject = "-", DurationMinutes = actualDurationForDb, StudentNotes = "" };
                await firebaseClient.Child("Lessons").PostAsync(blockedLesson);
                await LoadLessonsFromCloud(); 
            }
            return; 
        }

        bool isRecurringLesson = durationAction.Contains("שיעור קבוע");
        int duration = durationAction.Contains("שעתיים") ? 120 : 60;
        TimeSpan requestedStartTime = TimeSpan.Parse(slotTimeStr);
        TimeSpan requestedEndTime = requestedStartTime.Add(TimeSpan.FromMinutes(duration + 15)); 

        bool hasLessonConflict = false;
        foreach (var existingLesson in todaysLessons)
        {
            if (TimeSpan.TryParse(existingLesson.StartTimeString, out TimeSpan existingStart))
            {
                TimeSpan existingEnd = existingStart.Add(TimeSpan.FromMinutes(existingLesson.TotalBlockedMinutes));
                if (requestedStartTime < existingEnd && requestedEndTime > existingStart) { hasLessonConflict = true; break; }
            }
        }

        if (hasLessonConflict)
        {
            await ShowCustomAlert("זמן חופף", "לא ניתן לקבוע את השיעור מכיוון שהוא מתנגש עם שיעור קיים או חסימה.", "הבנתי");
            return; 
        }

        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Friday && requestedEndTime > new TimeSpan(14, 0, 0))
        {
            await ShowCustomAlert("שגיאה", "בימי שישי לא ניתן לסיים שיעור אחרי השעה 14:00.", "הבנתי");
            return;
        }

        string subjectAction = await ShowCustomActionSheet("בחר מקצוע:", "ביטול", null, "מתמטיקה", "מדעי המחשב");
        if (subjectAction == "ביטול" || string.IsNullOrEmpty(subjectAction)) return;

        var studentsData = await firebaseClient.Child("Students").OnceAsync<StudentModel>();
        var studentNames = studentsData.Select(s => s.Object.FullName).ToArray();
        if (studentNames.Length == 0) return;

        string studentAction = await ShowCustomActionSheet("בחר תלמיד:", "ביטול", null, studentNames);
        if (studentAction == "ביטול" || string.IsNullOrEmpty(studentAction)) return;

        string selectedStudentEmail = studentsData.FirstOrDefault(s => s.Object.FullName == studentAction)?.Object.Email ?? "";

        if (isRecurringLesson)
        {
            var newRL = new RecurringLesson 
            {
                DayOfWeek = currentDayInt,
                StartTime = slotTimeStr,
                StudentName = studentAction,
                StudentEmail = selectedStudentEmail,
                Subject = subjectAction,
                DurationMinutes = duration,
                ValidFromDateString = targetDateStr 
            };
            await firebaseClient.Child("RecurringLessons").PostAsync(newRL);
        }
        else
        {
            var newLesson = new LessonSession { DateString = targetDateStr, StartTimeString = slotTimeStr, StudentName = studentAction, StudentEmail = selectedStudentEmail, Subject = subjectAction, DurationMinutes = duration, StudentNotes = "" };
            await firebaseClient.Child("Lessons").PostAsync(newLesson);
        }
        
        await LoadLessonsFromCloud(); 
    }

    private async void OnLessonTapped(LessonSession lesson)
    {
        if (lesson.IsRecurring)
        {
            string actionRL = await ShowCustomActionSheet($"שיעור קבוע: {lesson.StudentName}", "סגור", "🛑 הפסק שיעור קבוע מכאן והלאה", "צפה בפרטים", "❌ בטל שיעור רק לשבוע זה");
            
            if (actionRL == "❌ בטל שיעור רק לשבוע זה")
            {
                var newCancel = new CancelledRecurringLesson 
                { 
                    DateString = lesson.DateString, 
                    StartTime = lesson.StartTimeString,
                    StudentEmail = lesson.StudentEmail 
                };
                await firebaseClient.Child("CancelledRecurringLessons").PostAsync(newCancel);
                await LoadLessonsFromCloud();
            }
            else if (actionRL == "🛑 הפסק שיעור קבוע מכאן והלאה")
            {
                bool confirm = await ShowCustomConfirm("הפסקת שיעור קבוע", "פעולה זו תבטל את השיעור מהשבוע הזה והלאה. היסטוריית השיעורים בעבר תישמר. להמשיך?", "כן, הפסק", "חזור");
                if (confirm)
                {
                    DateTime targetDate = _currentSelectedDate.Date;
                    var rLessons = await firebaseClient.Child("RecurringLessons").OnceAsync<RecurringLesson>();
                    
                    var lessonToUpdate = rLessons.FirstOrDefault(r => 
                        r.Object.DayOfWeek == (int)targetDate.DayOfWeek && 
                        r.Object.StartTime == lesson.StartTimeString && 
                        r.Object.StudentEmail == lesson.StudentEmail &&
                        (string.IsNullOrEmpty(r.Object.ValidUntilDateString) || (DateTime.TryParse(r.Object.ValidUntilDateString, out DateTime vu) && targetDate <= vu.Date)));
                    
                    if (lessonToUpdate != null)
                    {
                        var updateData = new Dictionary<string, object> { { "ValidUntilDateString", targetDate.AddDays(-1).ToString("yyyy-MM-dd") } };
                        await firebaseClient.Child("RecurringLessons").Child(lessonToUpdate.Key).PatchAsync(updateData);
                        await LoadLessonsFromCloud();
                    }
                }
            }
            else if (actionRL == "צפה בפרטים")
            {
                await ShowLessonDetails(lesson);
            }
            return;
        }

        if (lesson.StudentEmail == "BlockedRecurring")
        {
            bool unblock = await ShowCustomConfirm("ביטול חסימה קבועה", "האם תרצה לבטל את החסימה מהשבוע הזה והלאה? (היסטוריית החסימות תישמר)", "כן, בטל", "חזור");
            if (unblock)
            {
                DateTime targetDate = _currentSelectedDate.Date;
                var blocks = await firebaseClient.Child("RecurringBlocks").OnceAsync<RecurringBlock>();
                
                var blockToUpdate = blocks.FirstOrDefault(b => 
                    b.Object.DayOfWeek == (int)targetDate.DayOfWeek && 
                    b.Object.StartTime == lesson.StartTimeString &&
                    (string.IsNullOrEmpty(b.Object.ValidUntilDateString) || (DateTime.TryParse(b.Object.ValidUntilDateString, out DateTime vu) && targetDate <= vu.Date)));
                
                if (blockToUpdate != null)
                {
                    var updateData = new Dictionary<string, object> { { "ValidUntilDateString", targetDate.AddDays(-1).ToString("yyyy-MM-dd") } };
                    await firebaseClient.Child("RecurringBlocks").Child(blockToUpdate.Key).PatchAsync(updateData);
                    await LoadLessonsFromCloud();
                }
            }
            return;
        }

        if (lesson.StudentEmail == "Blocked")
        {
            bool unblock = await ShowCustomConfirm("שחרור חסימה", "האם תרצה לפנות את המשבצת הזו בחזרה?", "כן, שחרר", "ביטול");
            if (unblock)
            {
                var lessons = await firebaseClient.Child("Lessons").OnceAsync<LessonSession>();
                var lessonToDelete = lessons.FirstOrDefault(l => l.Object.DateString == lesson.DateString && l.Object.StartTimeString == lesson.StartTimeString && l.Object.StudentEmail == "Blocked");
                if (lessonToDelete != null)
                {
                    await firebaseClient.Child("Lessons").Child(lessonToDelete.Key).DeleteAsync();
                    await LoadLessonsFromCloud();
                }
            }
            return;
        }

        string action = await ShowCustomActionSheet($"שיעור עם {lesson.StudentName} ({lesson.StartTimeString})", "סגור", "מחק שיעור", "צפה בפרטים מלאים");

        if (action == "צפה בפרטים מלאים")
        {
            await ShowLessonDetails(lesson);
        }
        else if (action == "מחק שיעור")
        {
            bool confirm = await ShowCustomConfirm("ביטול שיעור", $"האם אתה בטוח שברצונך למחוק את השיעור של {lesson.StudentName}?", "כן, מחק", "ביטול");
            if (confirm)
            {
                var lessons = await firebaseClient.Child("Lessons").OnceAsync<LessonSession>();
                var lessonToDelete = lessons.FirstOrDefault(l => l.Object.DateString == lesson.DateString && l.Object.StartTimeString == lesson.StartTimeString && l.Object.StudentEmail == lesson.StudentEmail);

                if (lessonToDelete != null)
                {
                    await firebaseClient.Child("Lessons").Child(lessonToDelete.Key).DeleteAsync();
                    await LoadLessonsFromCloud();
                }
            }
        }
    }

    private async Task ShowLessonDetails(LessonSession lesson)
    {
        var studentsData = await firebaseClient.Child("Students").OnceAsync<StudentModel>();
        var studentInfo = studentsData.FirstOrDefault(s => s.Object.Email == lesson.StudentEmail)?.Object;
        
        string studentDetailsText = "לא נמצאו פרטים נוספים";
        if (studentInfo != null) studentDetailsText = $"טלפון: {studentInfo.Phone}\nכיתה: {studentInfo.Grade}\nיחידות לימוד: {studentInfo.Units}";

        string notesText = string.IsNullOrWhiteSpace(lesson.StudentNotes) ? "אין הערות" : lesson.StudentNotes;
        await ShowCustomAlert("פרטי שיעור ותלמיד", $"שם תלמיד: {lesson.StudentName}\nנושא השיעור: {lesson.Subject}\nשעת התחלה: {lesson.StartTimeString}\nמשך השיעור: {lesson.DurationMinutes} דקות\nהערת התלמיד: {notesText}\n\n--- פרטי התלמיד ---\n{studentDetailsText}", "סגור");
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

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool confirm = await ShowCustomConfirm("התנתקות", "האם ברצונך להתנתק ממערכת הניהול?", "כן", "ביטול");
        if (confirm)
        {
            SecureStorage.Default.Remove("saved_email");
            SecureStorage.Default.Remove("saved_password");
            
            Application.Current.MainPage = new NavigationPage(new LoginPage());
        }
    }
}
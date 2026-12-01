using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Net;
using System.Net.Mail;
using Firebase.Database;
using Firebase.Database.Query;
using Microsoft.Maui.ApplicationModel.Communication;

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

    private FirebaseClient firebaseClient = new FirebaseClient("https://ofeks-app-default-rtdb.europe-west1.firebasedatabase.app/");
    
    private const string TEACHER_PHONE_NUMBER = "0558824368";

    // ==========================================
    // מנוע החלונות המעוצבים (Popups Engine)
    // ==========================================
    private TaskCompletionSource<bool> _alertTcs;
    private TaskCompletionSource<bool> _confirmTcs;
    private TaskCompletionSource<string> _actionSheetTcs;
    private TaskCompletionSource<string> _promptTcs;

    private void ClosePopups_Tapped(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = false;
        MenuPopup.IsVisible = false;
        ContactPopup.IsVisible = false;
        ListAlertPopup.IsVisible = false;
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

    private void AlertOk_Clicked(object sender, EventArgs e) { ClosePopups_Tapped(null, null); }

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

    private Task<string> ShowCustomPrompt(string title, string message, string accept = "אישור", string cancel = "ביטול", string initialValue = "")
    {
        PromptTitleLabel.Text = title;
        PromptMessageLabel.Text = message;
        PromptOkButton.Text = accept;
        PromptCancelButton.Text = cancel;
        PromptEntry.Text = initialValue; 
        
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
            var lessons = await firebaseClient.Child("Lessons").OnceAsync<LessonSession>();
            var rBlocks = await firebaseClient.Child("RecurringBlocks").OnceAsync<RecurringBlock>();
            var rLessons = await firebaseClient.Child("RecurringLessons").OnceAsync<RecurringLesson>();
            var cLessons = await firebaseClient.Child("CancelledRecurringLessons").OnceAsync<CancelledRecurringLesson>();

            var studentsData = await firebaseClient.Child("Students").OnceAsync<StudentModel>();
            var updatedStudent = studentsData.FirstOrDefault(s => s.Object.Email == _studentEmail);
            if (updatedStudent != null)
            {
                _studentName = updatedStudent.Object.FullName;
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
            await ShowCustomAlert("שגיאה", "לא הצלחנו לטעון את היומן.", "סגור");
        }
    }

    private async Task SendNotificationEmail(string subject, string body)
    {
        try
        {
            await Task.Run(() =>
            {
                var smtpClient = new SmtpClient("smtp.gmail.com")
                {
                    Port = 587,
                    Credentials = new NetworkCredential("ofekiko89@gmail.com", "kbjc riww rvkc qbop"),
                    EnableSsl = true,
                };
                smtpClient.Send("ofekiko89@gmail.com", "ofekiko89@gmail.com", subject, body);
            });
        }
        catch (Exception) { }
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

                    tapGesture.Tapped += async (s, e) => await ShowCustomAlert("תפוס", "המשבצת הזו כבר תפוסה או לא זמינה.", "הבנתי");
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
        if (_currentSelectedDate.Date < DateTime.Today) { await ShowCustomAlert("תאריך לא חוקי", "לא ניתן לקבוע שיעורים בתאריכים שכבר עברו.", "הבנתי"); return; }
        TimeSpan selectedTime = TimeSpan.Parse(slotTimeStr);
        if (_currentSelectedDate.Date == DateTime.Today && selectedTime < DateTime.Now.TimeOfDay) { await ShowCustomAlert("שעה לא חוקית", "השעה הזו כבר עברה.", "הבנתי"); return; }
        if (_currentSelectedDate.Date > DateTime.Today.AddDays(14))
        {
            await ShowCustomAlert("התראה", "לא ניתן לקבוע שיעור יותר משבועיים מראש.", "הבנתי");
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
            await ShowCustomAlert("הגבלת שיעורים", "ניתן לקבוע רק שיעור אחד ביום.", "הבנתי");
            return;
        }

        string durationAction = await ShowCustomActionSheet($"קביעת שיעור לשעה {slotTimeStr}\nבחר משך שיעור:", "ביטול", null, "שיעור רגיל (שעה)", "שיעור כפול (שעתיים)");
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

        if (hasConflict) { await ShowCustomAlert("זמן חופף", "הזמן מתנגש לזמן של שיעור אחר או זמן חסום.", "הבנתי"); return; }
        if (_currentSelectedDate.DayOfWeek == DayOfWeek.Friday && requestedEndTime > new TimeSpan(14, 0, 0)) { await ShowCustomAlert("שגיאה", "בשישי לא ניתן לסיים אחרי 14:00.", "הבנתי"); return; }

        string subjectAction = await ShowCustomActionSheet("בחר מקצוע:", "ביטול", null, "מתמטיקה", "מדעי המחשב");
        if (subjectAction == "ביטול" || string.IsNullOrEmpty(subjectAction)) return;

        string notes = await ShowCustomPrompt("הערות לשיעור (אופציונלי)", "יש חומר ספציפי שתרצה שנעבור עליו?", "אישור", "דלג");

        var newLesson = new LessonSession { DateString = targetDateStr, StartTimeString = slotTimeStr, StudentName = _studentName, StudentEmail = _studentEmail, Subject = subjectAction, DurationMinutes = duration, StudentNotes = notes ?? "" };
        
        await firebaseClient.Child("Lessons").PostAsync(newLesson);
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
            await ShowCustomAlert("שיעור שהסתיים", "השיעור הזה כבר עבר ולכן אי אפשר לערוך או לבטל אותו.", "הבנתי");
            return; 
        }

        string actionTitle = lesson.IsRecurring ? $"השיעור הקבוע שלי ({lesson.StartTimeString})" : $"השיעור שלי ({lesson.StartTimeString})";
        string cancelActionText = lesson.IsRecurring ? "❌ בטל שיעור רק לשבוע זה" : "❌ בטל שיעור";

        string action = await ShowCustomActionSheet(actionTitle, "סגור", null, cancelActionText, "📝 הוסף/ערוך הערה למורה", "ℹ️ צפה בפרטים מלאים");

        if (action == "ℹ️ צפה בפרטים מלאים")
        {
            string notesText = string.IsNullOrWhiteSpace(lesson.StudentNotes) ? "אין הערות" : lesson.StudentNotes;
            string recurringText = lesson.IsRecurring ? "\n* זהו שיעור קבוע שחוזר כל שבוע." : "";
            await ShowCustomAlert("פרטי השיעור", $"נושא: {lesson.Subject}\nשעת התחלה: {lesson.StartTimeString}\nמשך: {lesson.DurationMinutes} דקות\nהערות: {notesText}{recurringText}", "סגור");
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

        bool confirm = await ShowCustomConfirm("ביטול שיעור", promptMsg, "כן, בטל", "לא, חזור");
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
                await firebaseClient.Child("CancelledRecurringLessons").PostAsync(newCancel);
                await SendNotificationEmail($"ביטול שיעור קבוע: {_studentName}", $"התלמיד/ה {_studentName} ביטל/ה באופן נקודתי את השיעור הקבוע שנקבע לתאריך {lesson.DateString} בשעה {lesson.StartTimeString}.");
            }
            else
            {
                var lessons = await firebaseClient.Child("Lessons").OnceAsync<LessonSession>();
                var lessonToDelete = lessons.FirstOrDefault(l => l.Object.DateString == lesson.DateString && l.Object.StartTimeString == lesson.StartTimeString && l.Object.StudentEmail == _studentEmail);

                if (lessonToDelete != null)
                {
                    await firebaseClient.Child("Lessons").Child(lessonToDelete.Key).DeleteAsync();
                    await SendNotificationEmail($"ביטול שיעור: {_studentName}", $"התלמיד/ה {_studentName} ביטל/ה שיעור רגיל בתאריך {lesson.DateString} בשעה {lesson.StartTimeString}.");
                }
            }

            await LoadLessonsFromCloud();
            await ShowCustomAlert("בוטל", "השיעור בוטל בהצלחה.", "אישור");
        }
        catch (Exception ex)
        {
            await ShowCustomAlert("שגיאה", "שגיאה בביטול השיעור.", "אישור");
        }
    }

    private async Task HandleAddEditNote(LessonSession lesson)
    {
        string newNote = await ShowCustomPrompt("הערה למורה", "מה תרצה לכתוב לאופק? (למשל: נתמקד במשוואות)", "שמור", "ביטול", lesson.StudentNotes);

        if (newNote == null) return; 

        try
        {
            if (lesson.IsRecurring)
            {
                DateTime targetDate = _currentSelectedDate.Date;
                var rLessons = await firebaseClient.Child("RecurringLessons").OnceAsync<RecurringLesson>();
                var rLessonToUpdate = rLessons.FirstOrDefault(r => 
                    r.Object.StartTime == lesson.StartTimeString && 
                    r.Object.StudentEmail == lesson.StudentEmail && 
                    r.Object.DayOfWeek == (int)targetDate.DayOfWeek &&
                    (string.IsNullOrEmpty(r.Object.ValidUntilDateString) || (DateTime.TryParse(r.Object.ValidUntilDateString, out DateTime vu) && targetDate <= vu.Date)));

                if (rLessonToUpdate != null)
                {
                    var updateData = new Dictionary<string, object> { { "StudentNotes", newNote } };
                    await firebaseClient.Child("RecurringLessons").Child(rLessonToUpdate.Key).PatchAsync(updateData);
                }
            }
            else
            {
                var lessons = await firebaseClient.Child("Lessons").OnceAsync<LessonSession>();
                var lessonToUpdate = lessons.FirstOrDefault(l => 
                    l.Object.DateString == lesson.DateString && 
                    l.Object.StartTimeString == lesson.StartTimeString && 
                    l.Object.StudentEmail == lesson.StudentEmail);

                if (lessonToUpdate != null)
                {
                    var updateData = new Dictionary<string, object> { { "StudentNotes", newNote } };
                    await firebaseClient.Child("Lessons").Child(lessonToUpdate.Key).PatchAsync(updateData);
                }
            }

            await LoadLessonsFromCloud(); 
            await SendNotificationEmail($"עדכון הערה: {_studentName}", $"התלמיד/ה {_studentName} עדכן/ה את ההערה לשיעור ב-{lesson.DateString} ({lesson.StartTimeString}):\n\n\"{newNote}\"");
            await ShowCustomAlert("הצלחה", "ההערה נשמרה בהצלחה.", "אישור");
        }
        catch (Exception ex)
        {
            await ShowCustomAlert("שגיאה", "לא הצלחנו לשמור את ההערה. אנא נסה שוב.", "סגור");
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

    private void BackToMenu_Tapped(object sender, EventArgs e)
    {
        ContactPopup.IsVisible = false;
        MenuPopup.IsVisible = true;
    }

    private void OnMenuClicked(object sender, EventArgs e)
    {
        OverlayBackground.IsVisible = true;
        MenuPopup.IsVisible = true;
    }

    private async void MenuProfile_Clicked(object sender, EventArgs e)
    {
        ClosePopups_Tapped(null, null);
        await Navigation.PushAsync(new StudentProfilePage(_studentEmail));
    }

    private void MenuFuture_Clicked(object sender, EventArgs e)
    {
        MenuPopup.IsVisible = false;
        ShowFutureLessons();
    }

    private void MenuPast_Clicked(object sender, EventArgs e)
    {
        MenuPopup.IsVisible = false;
        ShowPastLessons();
    }

    private void MenuContact_Clicked(object sender, EventArgs e)
    {
        MenuPopup.IsVisible = false;
        ContactPopup.IsVisible = true;
    }

    private void ShowFutureLessons()
    {
        DateTime today = DateTime.Today;
        DateTime twoWeeksFromNow = today.AddDays(14);
        List<string> futureLessonsList = new List<string>();

        foreach (var lesson in _scheduledLessons.Where(l => l.StudentEmail == _studentEmail))
        {
            if (DateTime.TryParse(lesson.DateString, out DateTime lessonDate))
            {
                if (lessonDate >= today && lessonDate <= twoWeeksFromNow)
                {
                    futureLessonsList.Add($"• {lessonDate.ToString("dd/MM/yyyy")} ב-{lesson.StartTimeString} ({lesson.Subject})");
                }
            }
        }

        foreach (var rLesson in _recurringLessons.Where(r => r.StudentEmail == _studentEmail))
        {
            for (int i = 0; i <= 14; i++)
            {
                DateTime checkDate = today.AddDays(i);
                if ((int)checkDate.DayOfWeek == rLesson.DayOfWeek)
                {
                    string checkDateStr = checkDate.ToString("yyyy-MM-dd");
                    
                    if (!string.IsNullOrEmpty(rLesson.ValidFromDateString) && DateTime.TryParse(rLesson.ValidFromDateString, out DateTime dtFrom) && checkDate < dtFrom.Date) continue;
                    if (!string.IsNullOrEmpty(rLesson.ValidUntilDateString) && DateTime.TryParse(rLesson.ValidUntilDateString, out DateTime dtUntil) && checkDate > dtUntil.Date) continue;
                    
                    if (!_cancelledRecurringLessons.Any(c => c.DateString == checkDateStr && c.StartTime == rLesson.StartTime && c.StudentEmail == _studentEmail))
                    {
                        futureLessonsList.Add($"• {checkDate.ToString("dd/MM/yyyy")} ב-{rLesson.StartTime} (קבוע - {rLesson.Subject})");
                    }
                }
            }
        }

        if (futureLessonsList.Count == 0)
        {
            ListAlertTitle.Text = "שיעורים עתידיים";
            ListAlertMessage.Text = "אין לך שיעורים מתוכננים בשבועיים הקרובים.";
        }
        else
        {
            ListAlertTitle.Text = "השיעורים הקרובים שלך";
            ListAlertMessage.Text = string.Join("\n\n", futureLessonsList.OrderBy(x => x)); 
        }
        
        ListAlertPopup.IsVisible = true;
    }

    private void ShowPastLessons()
    {
        DateTime today = DateTime.Today;
        List<string> pastLessonsList = new List<string>();

        foreach (var lesson in _scheduledLessons.Where(l => l.StudentEmail == _studentEmail))
        {
            if (DateTime.TryParse(lesson.DateString, out DateTime lessonDate))
            {
                if (lessonDate < today)
                {
                    pastLessonsList.Add($"• {lessonDate.ToString("dd/MM/yyyy")} ב-{lesson.StartTimeString} ({lesson.Subject})");
                }
            }
        }

        if (pastLessonsList.Count == 0)
        {
            ListAlertTitle.Text = "היסטוריית שיעורים";
            ListAlertMessage.Text = "עדיין אין לך היסטוריית שיעורים במערכת.";
        }
        else
        {
            var sortedPast = pastLessonsList.OrderByDescending(x => x).Take(10);
            ListAlertTitle.Text = "10 השיעורים האחרונים";
            ListAlertMessage.Text = string.Join("\n\n", sortedPast);
        }

        ListAlertPopup.IsVisible = true;
    }

    private async void ContactWhatsapp_Clicked(object sender, EventArgs e)
    {
        ClosePopups_Tapped(null, null);
        try 
        {
            string url = $"https://wa.me/972{TEACHER_PHONE_NUMBER.Substring(1)}";
            await Launcher.OpenAsync(url);
        } 
        catch 
        { 
            await ShowCustomAlert("שגיאה", "לא הצלחנו לפתוח את WhatsApp", "סגור"); 
        }
    }

    private void ContactCall_Clicked(object sender, EventArgs e)
    {
        ClosePopups_Tapped(null, null);
        PhoneDialer.Open(TEACHER_PHONE_NUMBER);
    }

    private async void ContactCopy_Clicked(object sender, EventArgs e)
    {
        await Clipboard.SetTextAsync(TEACHER_PHONE_NUMBER);
        ClosePopups_Tapped(null, null);
        await ShowCustomAlert("הועתק", "מספר הטלפון הועתק ללוח.", "אישור");
    }
}
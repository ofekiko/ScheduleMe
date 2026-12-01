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
        }
        foreach (var date in result.WaitlistDates ?? new List<string>()) _waitlistDates.Add(date);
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

        // שעות היומן והגבלות הקביעה לפי ההגדרות של המורה (מגיעות מהשרת עם היומן)
        var rules = ScheduleRules.Current;
        TimeSpan startTime = rules.FirstSlot;
        TimeSpan endTime = rules.LastSlot(_currentSelectedDate.DayOfWeek);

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

        if (_waitlistDates.Contains(_currentSelectedDate.ToString("yyyy-MM-dd")))
        {
            var waitBanner = new Frame
            {
                CornerRadius = 10, HasShadow = false, Padding = new Thickness(12, 8), Margin = new Thickness(0, 0, 0, 8),
                BackgroundColor = Color.FromArgb("#FEF3C7"), BorderColor = Color.FromArgb("#F59E0B"),
                Content = new Label
                {
                    Text = "🔔 את/ה ברשימת ההמתנה ליום הזה - נודיע לך אם יתפנה מקום. (לחיצה להסרה)",
                    FontSize = 14, TextColor = Color.FromArgb("#92400E")
                }
            };
            var leaveTap = new TapGestureRecognizer();
            DateTime waitDate = _currentSelectedDate.Date;
            leaveTap.Tapped += async (s, e) => await LeaveWaitlist(waitDate);
            waitBanner.GestureRecognizers.Add(leaveTap);
            TimeSlotsLayout.Children.Add(waitBanner);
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
                if (currentLesson.IsMine)
                {
                    string prefix = (currentLesson.IsOnline ? "💻 " : "") + LessonTitle(currentLesson);
                    slotFrame.BackgroundColor = Color.FromArgb("#E0E7FF");
                    slotFrame.BorderColor = Color.FromArgb("#818CF8");
                    string clip = currentLesson.FileCount > 0 ? $"  📎{currentLesson.FileCount}" : "";
                    slotFrame.Content = new Label { Text = $"{prefix}\n{currentLesson.DurationMinutes} דקות{clip}", TextColor = Color.FromArgb("#3730A3"), FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };

                    var lessonForTap = currentLesson;
                    tapGesture.Tapped += (s, e) => OnLessonTapped(lessonForTap);
                    slotFrame.GestureRecognizers.Add(tapGesture);
                }
                else
                {
                    slotFrame.BackgroundColor = Color.FromArgb("#F3F4F6");
                    slotFrame.BorderColor = Color.FromArgb("#E5E7EB");
                    slotFrame.Content = new Label { Text = "🔒 תפוס / לא זמין", TextColor = Color.FromArgb("#9CA3AF"), VerticalOptions = LayoutOptions.Center };

                    tapGesture.Tapped += async (s, e) => await OnBusySlotTapped();
                    slotFrame.GestureRecognizers.Add(tapGesture);
                }

                slotFrame.HeightRequest = currentLesson.DurationMinutes > 60 ? (currentLesson.DurationMinutes / 60.0) * 50 : 60;
                startTime = startTime.Add(TimeSpan.FromMinutes(currentLesson.TotalBlockedMinutes));
            }
            else
            {
                bool isPastSlot = _currentSelectedDate.Date < today ||
                  (_currentSelectedDate.Date == today && startTime < nowTime.Add(TimeSpan.FromMinutes(rules.MinMinutesAhead))) ||
                  _currentSelectedDate.Date > today.AddDays(rules.MaxDaysAhead);
                bool isCurrentPlace = currentSlotTimeStr == movingFrom;
                bool isUnavailable = isPastSlot || hasLessonToday || isCurrentPlace;
                bool moveTarget = _moving != null && !isUnavailable;

                slotFrame.BackgroundColor = moveTarget ? Color.FromArgb("#ECFDF5") : isUnavailable ? Color.FromArgb("#F3F4F6") : Color.FromArgb("#F9FAFB");
                slotFrame.BorderColor = moveTarget ? Color.FromArgb("#34D399") : isUnavailable ? Color.FromArgb("#E5E7EB") : Color.FromArgb("#D1D5DB");

                string slotText = isCurrentPlace ? "📍 כאן השיעור עכשיו" : isUnavailable ? "לא זמין" : moveTarget ? "➡️ העבר לכאן" : "+ קבע שיעור";
                slotFrame.Content = new Label { Text = slotText, TextColor = moveTarget ? Color.FromArgb("#047857") : isCurrentPlace ? Color.FromArgb("#92400E") : isUnavailable ? Color.FromArgb("#D1D5DB") : Color.FromArgb("#9CA3AF"), VerticalOptions = LayoutOptions.Center };

                if (!isUnavailable)
                {
                    string capturedTimeStr = currentSlotTimeStr;
                    tapGesture.Tapped += (s, e) => { if (_moving != null) OnMoveTargetTapped(capturedTimeStr); else OnFreeSlotTapped(capturedTimeStr); };
                    slotFrame.GestureRecognizers.Add(tapGesture);
                }

                startTime = startTime.Add(TimeSpan.FromMinutes(rules.SlotMinutes));
            }

            slotGrid.Add(slotFrame, 1, 0);
            TimeSlotsLayout.Children.Add(slotGrid);
        }
    }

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

    private async void OnFreeSlotTapped(string slotTimeStr)
    {
        DateTime targetDate = _currentSelectedDate.Date;
        string targetDateStr = targetDate.ToString("yyyy-MM-dd");

        var (kidOk, kidId, kidName) = await PickKid(targetDate);
        if (!kidOk) return;

        string? durationAction = await Popups.ShowActionSheet($"קביעת שיעור לשעה {slotTimeStr}\nבחר משך שיעור:", "ביטול", null, "שיעור רגיל (שעה)", "שיעור כפול (שעתיים)");
        if (string.IsNullOrEmpty(durationAction)) return;
        int duration = durationAction.Contains("שעתיים") ? 120 : 60;

        Task<string?> availabilityCheck = CheckSlotAvailable(targetDate, slotTimeStr, duration, kidId);

        string? subjectAction = await Popups.ShowActionSheet("בחר מקצוע:", "ביטול", null, "מתמטיקה", "מדעי המחשב");
        if (string.IsNullOrEmpty(subjectAction)) return;

        bool online = false;
        if (ScheduleRules.Current.OnlineEnabled)
        {
            const string atHome = "🏠 פרונטלי (אופק מגיע אליך)";
            const string remote = "💻 אונליין (בזום / מיט)";
            string? where = await Popups.ShowActionSheet("איפה השיעור?", "ביטול", null, atHome, remote);
            if (string.IsNullOrEmpty(where)) return;
            online = where == remote;
        }

        string? unavailableReason = await availabilityCheck;
        if (unavailableReason != null)
        {
            await Popups.ShowAlert("לא ניתן לקבוע", unavailableReason, "הבנתי");
            return;
        }

        string? notes = await Popups.ShowPrompt("הערות לשיעור (אופציונלי)", "יש חומר ספציפי שתרצה שנעבור עליו?", "אישור", "דלג");

        string? newLessonId;
        try
        {
            newLessonId = await CloudFunctions.BookLesson(targetDate, slotTimeStr, duration, subjectAction, notes ?? "", kidId, online: online);
            AppLog.Info($"Lesson booked: {targetDateStr} {slotTimeStr} for {_studentEmail}");
        }
        catch (CloudFunctionException ex)
        {
            // למשל אם מישהו אחר תפס את המשבצת בזמן שמילאת את הפרטים
            await Popups.ShowAlert("השיעור לא נקבע", ex.Message, "סגור");
            await ReloadSchedule();
            return;
        }

        // היומן מתעדכן ברקע בזמן שהודעת האישור מוצגת
        Task reload = ReloadSchedule();
        string whose = kidName != null ? $"של {kidName} " : "";
        bool attach = await Popups.ShowConfirm("נקבע!",
            $"השיעור {whose}נקבע ל-{targetDate:dd/MM} בשעה {slotTimeStr}.\n\nיש דף עבודה שתרצה שנעבור עליו, או שאלה? אפשר לצרף קובץ לשיעור.",
            "📎 צרף קובץ", "לא עכשיו");
        await reload;
        if (attach && newLessonId != null)
        {
            var booked = new ScheduleEntry
            {
                DateString = targetDateStr, StartTimeString = slotTimeStr, DurationMinutes = duration,
                IsMine = true, Id = newLessonId, Subject = subjectAction, KidId = kidId, StudentName = kidName
            };
            await Navigation.PushAsync(new LessonAttachmentsPage(booked, editable: true, $"{LessonTitle(booked, withIcon: false)} · {subjectAction}"));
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

    /// <summary>האם נשארו פחות מ-_cancelMinHours שעות עד השיעור (השרת בודק את זה שוב).</summary>
    private bool TooLateToCancel(ScheduleEntry lesson)
    {
        DateTime lessonStart = DateTime.Parse(lesson.DateString).Add(TimeSpan.Parse(lesson.StartTimeString));
        return lessonStart - IsraelTime.Now < TimeSpan.FromHours(_cancelMinHours);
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

        string filesAction = lesson.FileCount > 0 ? $"📎 קבצים לשיעור ({lesson.FileCount})" : "📎 צרף קובץ לשיעור";
        var actions = new List<string>();
        if (lesson.IsOnline && !string.IsNullOrEmpty(lesson.OnlineLink)) actions.Add(JoinAction);
        actions.AddRange(new[] { MoveAction, cancelActionText, "📝 הוסף/ערוך הערה למורה", filesAction });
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
        else if (action == "📝 הוסף/ערוך הערה למורה")
        {
            await HandleAddEditNote(lesson);
        }
        else if (action == JoinAction)
        {
            await OpenLink(lesson.OnlineLink!);
        }
        else if (action == ToOnlineAction || action == ToHomeAction)
        {
            await SwitchOnline(lesson, action == ToOnlineAction);
        }
        else if (action == filesAction)
        {
            await Navigation.PushAsync(new LessonAttachmentsPage(lesson, editable: true, $"{LessonTitle(lesson, withIcon: false)} · {lesson.Subject}"));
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

    // ==========================================
    // רשימת המתנה: לחיצה על משבצת תפוסה -> "הודע לי אם יתפנה מקום ביום הזה"
    // ==========================================

    private async Task OnBusySlotTapped()
    {
        DateTime date = _currentSelectedDate.Date;
        var rules = ScheduleRules.Current;
        bool canWait = date >= IsraelTime.Today && date <= IsraelTime.Today.AddDays(rules.MaxDaysAhead) && _moving == null;
        if (!canWait)
        {
            await Popups.ShowAlert("תפוס", "המשבצת הזו כבר תפוסה או לא זמינה.", "הבנתי");
            return;
        }
        if (_waitlistDates.Contains(date.ToString("yyyy-MM-dd")))
        {
            await Popups.ShowAlert("תפוס", "המשבצת תפוסה. את/ה כבר ברשימת ההמתנה ליום הזה - נודיע לך אם יתפנה מקום.", "הבנתי");
            return;
        }

        if (!await Popups.ShowConfirm("תפוס",
                $"המשבצת הזו תפוסה.\nרוצה שנודיע לך אם יתפנה מקום ב-{date:dd/MM}?\n(ההודעה נשלחת לכל מי שברשימה - מי שקובע ראשון מקבל את המקום)",
                "🔔 הודיעו לי", "לא תודה"))
            return;
        try
        {
            await CloudFunctions.JoinWaitlist(date);
            _waitlistDates.Add(date.ToString("yyyy-MM-dd"));
            GenerateTimeSlots();
            await Popups.ShowAlert("נרשמת", "נשלח לך התראה ומייל אם יתפנה מקום ביום הזה.", "מעולה");
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("לא נרשמת", ex.Message, "סגור");
        }
    }

    private async Task LeaveWaitlist(DateTime date)
    {
        if (!await Popups.ShowConfirm("רשימת המתנה", $"להסיר אותך מרשימת ההמתנה ל-{date:dd/MM}?", "כן, הסר", "לא")) return;
        try
        {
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
        MoveBannerLabel.Text = $"🔀 בחר/י זמן חדש ל{LessonTitle(lesson, withIcon: false)}{recurring} מ-{DateTime.Parse(lesson.DateString):dd/MM} {lesson.StartTimeString}. אפשר לעבור בין ימים ושבועות.";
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

    private async void OnMoveTargetTapped(string slotTimeStr)
    {
        var lesson = _moving;
        if (lesson == null) return;
        DateTime targetDate = _currentSelectedDate.Date;

        if (!await Popups.ShowConfirm("העברת שיעור",
                $"להעביר את {LessonTitle(lesson, withIcon: false)}\nמ-{DateTime.Parse(lesson.DateString):dd/MM} בשעה {lesson.StartTimeString}\nל-{targetDate:dd/MM} בשעה {slotTimeStr}?",
                "כן, העבר", "לא"))
            return;

        try
        {
            await CloudFunctions.MoveLesson(lesson, targetDate, slotTimeStr);
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("השיעור לא הועבר", ex.Message, "סגור");
            await ReloadSchedule();
            return;
        }

        _moving = null;
        MoveBanner.IsVisible = false;
        Task reload = ReloadSchedule();
        await Popups.ShowAlert("הועבר!", $"השיעור הועבר ל-{targetDate:dd/MM} בשעה {slotTimeStr}.", "מעולה");
        await reload;
    }

    private async Task HandleStudentCancellation(ScheduleEntry lesson)
    {
        string promptMsg = lesson.IsRecurring
            ? "האם אתה בטוח שברצונך לבטל את השיעור הקבוע רק עבור השבוע הזה?"
            : "האם אתה בטוח שברצונך לבטל את השיעור הזה?";

        bool confirm = await Popups.ShowConfirm("ביטול שיעור", promptMsg, "כן, בטל", "לא, חזור");
        if (!confirm) return;

        // הביטול עובר דרך השרת (cancelLesson), שבודק את מגבלת השעות ושולח מייל למורה
        try
        {
            await CloudFunctions.CancelLesson(lesson);
        }
        catch (CloudFunctionException ex)
        {
            await Popups.ShowAlert("השיעור לא בוטל", ex.Message, "סגור");
            await ReloadSchedule();
            return;
        }

        Task reload = ReloadSchedule();
        await Popups.ShowAlert("בוטל", "השיעור בוטל בהצלחה.", "אישור");
        await reload;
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

            Task reload = ReloadSchedule();
            string who = lesson.KidId != null ? $"{lesson.StudentName} ({_studentName})" : _studentName;
            await SendNotificationEmail($"עדכון הערה: {who}", $"התלמיד/ה {who} עדכן/ה את ההערה לשיעור ב-{lesson.DateString} ({lesson.StartTimeString}):\n\n\"{newNote}\"");
            await Popups.ShowAlert("הצלחה", "ההערה נשמרה בהצלחה.", "אישור");
            await reload;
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
    private const string MenuNotes = "📝 סיכומים ושיעורי בית";
    private const string MenuContact = "📞 צור קשר עם המורה";
    private const string MenuPrivacy = "🔒 מדיניות פרטיות";
    private const string MenuLogout = "🚪 התנתקות";

    private async void OnMenuClicked(object sender, EventArgs e)
    {
        string? choice = await Popups.ShowActionSheet("תפריט", "סגור", null, MenuProfile, MenuFuture, MenuPast, MenuNotes, MenuContact, MenuPrivacy, MenuLogout);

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
            case MenuNotes:
                await Navigation.PushAsync(new LessonNotesPage());
                break;
            case MenuContact:
                await ShowContactOptions();
                break;
            case MenuPrivacy:
                await Navigation.PushAsync(new PrivacyPolicyPage());
                break;
            case MenuLogout:
                await Logout();
                break;
        }
    }

    private async Task Logout()
    {
        if (!await Popups.ShowConfirm("התנתקות", "האם אתה בטוח שברצונך להתנתק?", "כן, התנתק", "ביטול")) return;

        FirebaseService.SignOut();
        Application.Current!.Windows[0].Page = new NavigationPage(new LoginPage());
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
        $"• {DateTime.Parse(l.DateString):dd/MM/yyyy} ב-{l.StartTimeString} ({(l.KidId != null ? l.StudentName + " - " : "")}{(l.IsRecurring ? "קבוע - " : "")}{(l.IsOnline ? "💻 אונליין - " : "")}{l.Subject})";

    private async Task ShowFutureLessons()
    {
        DateTime today = IsraelTime.Today;
        List<ScheduleEntry> mine;
        try
        {
            var result = await CloudFunctions.GetSchedule(today, today.AddDays(Math.Min(ScheduleRules.Current.MaxDaysAhead, 21)));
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
            await Popups.ShowAlert("שיעורים עתידיים", "אין לך שיעורים מתוכננים בימים הקרובים.", "סגור");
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

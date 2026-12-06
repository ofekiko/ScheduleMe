using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// הגדרות - חופשות: רשימת החופשות (מחיקה ב-✕), והוספת חופשה.
/// כשיש כבר שיעורים בתקופה - המורה בוחר לבטל אותם (התלמידים מקבלים הודעה) או להשאיר.
/// הכל נשמר מיד בשרת (vacations.js), בלי כפתור "שמור הגדרות".
/// </summary>
public partial class SettingsPage
{
    private static readonly Color VacationText = Color.FromArgb("#92400E");
    private readonly VerticalStackLayout _vacationsList = new() { Spacing = 8 };

    private View VacationsSection()
    {
        var add = new Border
        {
            Stroke = Color.FromArgb("#A5B4FC"),
            StrokeThickness = 1.5,
            StrokeDashArray = new DoubleCollection { 4, 3 },
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(0, 11),
            Content = new Label { Text = "+ הוספת חופשה", FontSize = Theme.FontSmall, FontAttributes = FontAttributes.None, TextColor = Theme.PrimaryDark, HorizontalTextAlignment = TextAlignment.Center }
        };
        add.OnTap(async () => await AddVacation());

        return Section("beach_access", "חופשות",
            _vacationsList,
            add,
            new Label
            {
                Text = "בימים האלה היומן סגור לקביעות, ותלמידים רואים רק \"לא ניתן לקבוע שיעורים\" (בלי הסיבה וההערה). חופשה שעברה נמחקת לבד.",
                FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, LineBreakMode = LineBreakMode.WordWrap
            });
    }

    private async Task LoadVacations()
    {
        try
        {
            ShowVacations(await CloudFunctions.AdminVacations());
        }
        catch (Exception ex)
        {
            AppLog.Error("Settings.LoadVacations", ex);
            _vacationsList.Children.Clear();
            _vacationsList.Children.Add(new Label { Text = "לא הצלחנו לטעון את החופשות.", FontSize = Theme.FontSmall, TextColor = Theme.Danger });
        }
    }

    private void ShowVacations(List<Vacation> vacations)
    {
        _vacationsList.Children.Clear();
        if (vacations.Count == 0)
        {
            _vacationsList.Children.Add(new Label { Text = "אין חופשות מתוכננות.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted });
            return;
        }
        foreach (var v in vacations)
        {
            int days = (v.ToDate - v.FromDate).Days + 1;
            var remove = new Border
            {
                WidthRequest = 30, HeightRequest = 30, StrokeThickness = 0, BackgroundColor = Colors.White,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(), VerticalOptions = LayoutOptions.Center,
                Content = Theme.Icon("close", VacationText, 18)
            };
            var vacation = v;
            remove.OnTap(async () => await DeleteVacation(vacation));

            var row = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 10 };
            row.Add(new VerticalStackLayout
            {
                Spacing = 2,
                Children =
                {
                    new Label { Text = v.RangeText, FontSize = 15, FontAttributes = FontAttributes.None, TextColor = VacationText },
                    new Label { Text = string.IsNullOrWhiteSpace(v.Note) ? (days == 1 ? "יום אחד" : $"{days} ימים") : v.Note, FontSize = Theme.FontCaption, TextColor = VacationText }
                }
            }, 0, 0);
            row.Add(remove, 1, 0);
            _vacationsList.Children.Add(new Border
            {
                BackgroundColor = Theme.WarningSoft, StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                Padding = new Thickness(12, 10),
                Content = row
            });
        }
    }

    private async Task AddVacation()
    {
        DateTime today = IsraelTime.Today;
        var from = new DatePicker { Format = "dd/MM/yyyy", Date = today, MinimumDate = today, TextColor = Theme.Text, FontSize = Theme.FontBody };
        var to = new DatePicker { Format = "dd/MM/yyyy", Date = today, MinimumDate = today, TextColor = Theme.Text, FontSize = Theme.FontBody };
        // תאריך סיום לא יכול להיות לפני ההתחלה
        from.DateSelected += (_, e) => { to.MinimumDate = e.NewDate; if (to.Date < e.NewDate) to.Date = e.NewDate; };
        var note = new Entry { Placeholder = "למשל: חופשת חנוכה", MaxLength = 100, TextColor = Theme.Text, PlaceholderColor = Theme.TextFaint, FontSize = Theme.FontBody, BackgroundColor = Colors.Transparent };

        var form = new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                Row(Field("מתאריך", "event", from), Field("עד תאריך (כולל)", "event", to)),
                Field("הערה (לא חובה)", "edit_note", note, "התלמידים יראו אותה כשהשיעור שלהם מבוטל.")
            }
        };

        const string save = "שמירת החופשה";
        string? action = await _popups.ShowDetailsSheet("הוספת חופשה", form, "ביטול", new PopupAction(save, Theme.Primary, Theme.OnPrimary, "beach_access"));
        if (action != save) return;

        DateTime start = (from.Date ?? today).Date, end = (to.Date ?? today).Date;
        if (end < start) (start, end) = (end, start);
        string noteText = (note.Text ?? "").Trim();

        // שיעורים שכבר קבועים בתקופה: לבטל או להשאיר?
        bool cancel = false;
        try
        {
            List<VacationLesson> lessons;
            using (_popups.Busy("בודק אם יש שיעורים בתקופה..."))
                lessons = await CloudFunctions.AdminVacationPreview(start, end);
            if (lessons.Count > 0)
            {
                var list = new VerticalStackLayout { Spacing = 4 };
                foreach (var l in lessons)
                {
                    var d = DateTime.Parse(l.DateString);
                    var line = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
                    line.Add(new Label { Text = l.StudentName + (l.IsRecurring ? " (קבוע)" : ""), FontSize = Theme.FontSmall, TextColor = Theme.Block }, 0, 0);
                    line.Add(new Label { Text = $"{d.Day}.{d.Month} · {l.StartTimeString}", FontSize = Theme.FontSmall, TextColor = Theme.Block }, 1, 0);
                    list.Children.Add(line);
                }
                var box = new Border
                {
                    BackgroundColor = Theme.BlockSoft, StrokeThickness = 0,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                    Padding = new Thickness(12, 10), Content = list
                };
                const string cancelThem = "לבטל ולהודיע להם", keep = "להשאיר אותם";
                string? choice = await _popups.ShowDetailsSheet(
                    lessons.Count == 1 ? "יש שיעור אחד בתקופה הזו" : $"יש {lessons.Count} שיעורים בתקופה הזו",
                    box, "ביטול",
                    new PopupAction(cancelThem, Theme.DangerSoft, Theme.Danger, "event_busy"),
                    new PopupAction(keep, null, null, "event_available"));
                if (choice == null) return;
                cancel = choice == cancelThem;
            }

            int cancelled;
            using (_popups.Busy(cancel ? "שומר ומבטל את השיעורים..." : "שומר את החופשה..."))
                cancelled = await CloudFunctions.AdminAddVacation(start, end, noteText, cancel);
            await LoadVacations();
            if (cancelled > 0)
                await _popups.ShowAlert("החופשה נשמרה", cancelled == 1 ? "שיעור אחד בוטל והתלמיד קיבל הודעה." : $"{cancelled} שיעורים בוטלו והתלמידים קיבלו הודעה.", "מעולה");
        }
        catch (CloudFunctionException ex)
        {
            await _popups.ShowAlert("החופשה לא נשמרה", ex.Message, "סגור");
        }
    }

    private async Task DeleteVacation(Vacation v)
    {
        if (v.Id == null) return;
        if (!await _popups.ShowConfirm("מחיקת חופשה", $"למחוק את החופשה {v.RangeText}?\nהיומן ייפתח שוב לקביעות בימים האלה. שיעורים שבוטלו לא יחזרו.", "כן, מחק", "ביטול")) return;
        try
        {
            using (_popups.Busy("מוחק..."))
                await CloudFunctions.AdminDeleteVacation(v.Id);
            await LoadVacations();
        }
        catch (CloudFunctionException ex)
        {
            await _popups.ShowAlert("שגיאה", ex.Message, "סגור");
        }
    }
}

namespace OfekTutor.Controls;

/// <summary>
/// בחירת יום מלוח חודשי (כפתור לוח השנה שליד שם החודש ביומן - אצל התלמיד ואצל המורה).
/// היום מסומן במסגרת, היום הנבחר בכחול. canPick קובע אילו ימים לחיצים (השאר באפור).
/// לחיצה על יום סוגרת את החלון ומחזירה אותו; סגירה בלי בחירה מחזירה null.
/// </summary>
public static class DayPickerSheet
{
    private static readonly System.Globalization.CultureInfo Hebrew = new("he-IL");

    public static async Task<DateTime?> Pick(PopupHost popups, DateTime selected, Func<DateTime, bool> canPick)
    {
        DateTime today = IsraelTime.Today;
        DateTime month = new(selected.Year, selected.Month, 1);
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
                bool off = !canPick(date);
                bool isToday = date == today, isSelected = date == selected.Date;
                var dayView = new Border
                {
                    HeightRequest = 38, WidthRequest = 38, HorizontalOptions = LayoutOptions.Center,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
                    StrokeThickness = isToday && !isSelected ? 1.5 : 0,
                    Stroke = Theme.Primary,
                    BackgroundColor = isSelected ? Theme.Primary : Colors.Transparent,
                    Content = new Label
                    {
                        Text = d.ToString(), FontSize = 15,
                        FontAttributes = isToday || isSelected ? FontAttributes.Bold : FontAttributes.None,
                        TextColor = isSelected ? Theme.OnPrimary : off ? Color.FromArgb("#CBD5E1") : isToday ? Theme.Primary : Theme.Text,
                        HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center
                    }
                };
                if (!off) dayView.OnTap(() => { picked = date; popups.Dismiss(); });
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

        await popups.ShowDetailsSheet("בחירת יום", new VerticalStackLayout { Children = { head, grid } }, "סגור");
        return picked;
    }
}

using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// "משוב" בתפריט של המורה: כל מה שתלמידים והורים שלחו מ"משוב" בתפריט שלהם (באפליקציה ובאתר), החדש למעלה.
/// נכתב רק בשרת (submitFeedback, שגם שולח מייל). המורה יכול למחוק.
/// </summary>
public class FeedbackPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly VerticalStackLayout _list = new() { Spacing = 10 };

    private class FeedbackModel
    {
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Role { get; set; }
        public string? Text { get; set; }
        public long At { get; set; }
    }

    public FeedbackPage()
    {
        Title = "משוב";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;
        Content = new Grid
        {
            Children =
            {
                new ScrollView
                {
                    Content = new VerticalStackLayout
                    {
                        Padding = new Thickness(16, 14, 16, 24), Spacing = 10,
                        Children = { Theme.SectionLabel("מה תלמידים והורים כתבו (מגיע גם במייל)"), _list }
                    }
                },
                _popups
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    private async Task Load()
    {
        try
        {
            var all = await FirebaseService.Db.Child("Feedback").OnceAsync<FeedbackModel>();
            var items = all.Where(i => i.Object != null).OrderByDescending(i => i.Object.At).ToList();
            _list.Children.Clear();
            if (items.Count == 0)
                _list.Children.Add(new Label { Text = "עוד לא התקבל משוב.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted });
            foreach (var item in items) _list.Children.Add(Row(item.Key, item.Object));
        }
        catch (Exception ex)
        {
            AppLog.Error("Feedback.Load", ex);
            _list.Children.Clear();
            _list.Children.Add(new Label { Text = "לא הצלחנו לטעון את המשוב.", FontSize = Theme.FontSmall, TextColor = Theme.Danger });
        }
    }

    private View Row(string key, FeedbackModel m)
    {
        var remove = new Border
        {
            WidthRequest = 34, HeightRequest = 34, StrokeThickness = 0, BackgroundColor = Theme.DangerSoft,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 }, VerticalOptions = LayoutOptions.Start,
            Content = Theme.Icon("delete", Theme.Danger, 18)
        };
        remove.OnTap(async () =>
        {
            if (!await _popups.ShowConfirm("מחיקת משוב", "למחוק את המשוב מהרשימה? (המייל שכבר נשלח נשאר אצלך)", "כן, מחק", "ביטול")) return;
            try
            {
                using (_popups.Busy()) await FirebaseService.Db.Child("Feedback").Child(key).DeleteAsync();
                await Load();
            }
            catch (Exception ex)
            {
                AppLog.Error("Feedback.Delete", ex);
                await _popups.ShowAlert("המשוב לא נמחק", "נסה שוב.", "סגירה");
            }
        });

        string who = string.IsNullOrWhiteSpace(m.Name) ? (m.Email ?? "") : m.Name!;
        if (!string.IsNullOrWhiteSpace(m.Role)) who += $" · {m.Role}";
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10 };
        grid.Add(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label { Text = MessagesPage.When(m.At), FontSize = 12, TextColor = Theme.TextMuted },
                new HorizontalStackLayout
                {
                    Spacing = 4,
                    Children =
                    {
                        Theme.Icon("person", Theme.PrimaryText, 15),
                        new Label { Text = who, FontSize = 12, TextColor = Theme.PrimaryText, VerticalOptions = LayoutOptions.Center }
                    }
                },
                new Label { Text = m.Text ?? "", FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.WordWrap }
            }
        }, 0, 0);
        grid.Add(remove, 1, 0);
        return Theme.Card(grid, new Thickness(14, 12));
    }
}

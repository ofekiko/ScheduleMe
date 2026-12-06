using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "הודעות" של המורה: כתיבת הודעה לכל התלמידים, והרשימה של מה שנשלח (עם מחיקה).
/// ההודעה נשמרת ב-/Broadcasts, והשרת (onBroadcastCreated) שולח לכל תלמיד פוש - או מייל למי שאין לו התראות.
/// הודעות נמחקות לבד אחרי חודש.
/// </summary>
public class TeacherMessagesPage : ContentPage
{
    private readonly PopupHost _popups = new();
    private readonly Editor _editor = new()
    {
        Placeholder = "למשל: בחנוכה (14-18.12) לא יתקיימו שיעורים. חג שמח!",
        PlaceholderColor = Theme.TextFaint, TextColor = Theme.Text, FontSize = Theme.FontBody,
        MaxLength = 1000, AutoSize = EditorAutoSizeOption.TextChanges, MinimumHeightRequest = 110, BackgroundColor = Colors.Transparent
    };
    private readonly VerticalStackLayout _sent = new() { Spacing = 10 };

    private class BroadcastModel { public string? Text { get; set; } public long At { get; set; } }

    public TeacherMessagesPage()
    {
        Title = "הודעות";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;

        var send = Theme.PrimaryButton("שליחה לכל התלמידים");
        send.Clicked += async (s, e) => await Send();

        var compose = Theme.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                Theme.Meta("campaign", "הודעה חדשה לכל התלמידים", Theme.Slate),
                new Border { Stroke = Theme.Line, StrokeThickness = 1, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 }, Padding = new Thickness(8, 2), Content = _editor },
                new Label { Text = "כל תלמיד יקבל התראה (או מייל, אם אין לו התראות), וההודעה תופיע אצלו ב\"הודעות\".", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted },
                send
            }
        }, new Thickness(14, 12));

        Content = new Grid
        {
            Children =
            {
                new ScrollView
                {
                    Content = new VerticalStackLayout
                    {
                        Padding = new Thickness(16, 14, 16, 24), Spacing = 10,
                        Children = { compose, Theme.SectionLabel("הודעות שנשלחו (נמחקות אחרי חודש)"), _sent }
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
            var items = (await FirebaseService.Db.Child("Broadcasts").OnceAsync<BroadcastModel>())
                .Where(i => i.Object != null).OrderByDescending(i => i.Object.At).ToList();
            _sent.Children.Clear();
            if (items.Count == 0)
                _sent.Children.Add(new Label { Text = "עוד לא נשלחו הודעות.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted });
            foreach (var item in items) _sent.Children.Add(Row(item.Key, item.Object));
        }
        catch (Exception ex)
        {
            AppLog.Error("TeacherMessages.Load", ex);
            _sent.Children.Clear();
            _sent.Children.Add(new Label { Text = "לא הצלחנו לטעון את ההודעות.", FontSize = Theme.FontSmall, TextColor = Theme.Danger });
        }
    }

    private View Row(string key, BroadcastModel m)
    {
        var remove = new Border
        {
            WidthRequest = 34, HeightRequest = 34, StrokeThickness = 0, BackgroundColor = Theme.DangerSoft,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 }, VerticalOptions = LayoutOptions.Start,
            Content = Theme.Icon("delete", Theme.Danger, 18)
        };
        remove.OnTap(async () =>
        {
            if (!await _popups.ShowConfirm("מחיקת הודעה", "למחוק את ההודעה? היא תיעלם אצל כל התלמידים (התראות שכבר נשלחו לא חוזרות).", "כן, מחק", "ביטול")) return;
            try
            {
                using (_popups.Busy()) await FirebaseService.Db.Child("Broadcasts").Child(key).DeleteAsync();
                await Load();
            }
            catch (Exception ex)
            {
                AppLog.Error("TeacherMessages.Delete", ex);
                await _popups.ShowAlert("שגיאה", "ההודעה לא נמחקה. נסו שוב.", "סגור");
            }
        });
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10 };
        grid.Add(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label { Text = MessagesPage.When(m.At), FontSize = 12, TextColor = Theme.TextMuted },
                new Label { Text = m.Text ?? "", FontSize = Theme.FontBody, TextColor = Theme.Text, LineBreakMode = LineBreakMode.WordWrap }
            }
        }, 0, 0);
        grid.Add(remove, 1, 0);
        return Theme.Card(grid, new Thickness(14, 12));
    }

    private async Task Send()
    {
        string text = (_editor.Text ?? "").Trim();
        if (text.Length == 0) { await _popups.ShowAlert("הודעה ריקה", "כתבו קודם את ההודעה.", "הבנתי"); return; }
        if (!await _popups.ShowConfirm("שליחה לכל התלמידים", $"לשלוח לכל התלמידים?\n\n\"{text}\"", "כן, שלח", "ביטול")) return;
        try
        {
            using (_popups.Busy())
                await FirebaseService.Db.Child("Broadcasts").PostAsync(new Dictionary<string, object> { ["Text"] = text, ["At"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
            _editor.Text = "";
            await Load();
            await _popups.ShowAlert("נשלח", "ההודעה נשלחה לכל התלמידים.", "מעולה");
        }
        catch (Exception ex)
        {
            AppLog.Error("TeacherMessages.Send", ex);
            await _popups.ShowAlert("שגיאה", "ההודעה לא נשלחה. נסו שוב.", "סגור");
        }
    }
}

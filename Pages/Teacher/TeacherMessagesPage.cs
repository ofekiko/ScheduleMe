using Firebase.Database.Query;
using OfekTutor.Controls;

namespace OfekTutor;

/// <summary>
/// טאב "הודעות" של המורה: כתיבת הודעה לכל התלמידים או לתלמידים מסוימים, והרשימה של מה שנשלח (עם מחיקה).
/// לכולם: נשמרת ב-/Broadcasts, והשרת (onBroadcastCreated) שולח לכל תלמיד פוש - או מייל למי שאין לו התראות.
/// לתלמידים מסוימים: נשמרת ב-/DirectMessages עם הנמענים, והשרת (onDirectMessageCreated) מכניס אותה ל"הודעות" של כל אחד מהם.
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
    private readonly VerticalStackLayout _recipients = new() { Spacing = 8 };
    private readonly Label _hint = new() { FontSize = Theme.FontCaption, TextColor = Theme.TextMuted };
    private readonly Button _send = Theme.PrimaryButton("שליחה לכל התלמידים");

    private bool _toAll = true;
    /// <summary>הנמענים שנבחרו: uid -> שם.</summary>
    private readonly Dictionary<string, string> _chosen = new();
    private List<(string Uid, string Name, string? Kids)>? _students;

    private class BroadcastModel { public string? Text { get; set; } public long At { get; set; } public Dictionary<string, string>? To { get; set; } }

    private static readonly StringComparer HebrewOrder = StringComparer.Create(new System.Globalization.CultureInfo("he-IL"), true);

    public TeacherMessagesPage()
    {
        Title = "הודעות";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Theme.Page;

        _send.Clicked += async (s, e) => await Send();

        var compose = Theme.Card(new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                Theme.Meta("campaign", "הודעה חדשה", Theme.Slate),
                StudentCalendarPage.ChoiceRow(new[] { ("כל התלמידים", true), ("תלמידים מסוימים", false) }, () => _toAll, v => { _toAll = v; Refresh(); }),
                _recipients,
                new Border { Stroke = Theme.Line, StrokeThickness = 1, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 }, Padding = new Thickness(8, 2), Content = _editor },
                _hint,
                _send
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
        Refresh();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    /// <summary>מעדכן את אזור הנמענים, ההסבר והכפתור לפי הבחירה.</summary>
    private void Refresh()
    {
        _recipients.Children.Clear();
        _recipients.IsVisible = !_toAll;
        if (_toAll)
        {
            _hint.Text = "כל תלמיד יקבל התראה (או מייל, אם אין לו התראות), וההודעה תופיע אצלו ב\"הודעות\".";
            _send.Text = "שליחה לכל התלמידים";
            return;
        }

        var pick = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8 };
        pick.Add(Theme.Icon("group", Theme.ButtonText, 20), 0, 0);
        pick.Add(new Label
        {
            Text = _chosen.Count == 0 ? "בחירת תלמידים" : _chosen.Count == 1 ? "תלמיד אחד נבחר" : $"{_chosen.Count} תלמידים נבחרו",
            FontSize = Theme.FontSmall, TextColor = Theme.ButtonText, VerticalOptions = LayoutOptions.Center
        }, 1, 0);
        pick.Add(Theme.Icon("chevron_left", Theme.TextFaint, 20), 2, 0);
        _recipients.Children.Add(new Border
        {
            Stroke = Theme.ChipBorder, StrokeThickness = 1, BackgroundColor = Colors.Transparent,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 }, Padding = new Thickness(12, 10),
            Content = pick
        }.OnTap(async () => await PickStudents()));

        if (_chosen.Count > 0)
        {
            var chips = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
            foreach (var name in _chosen.Values.OrderBy(n => n, HebrewOrder))
                chips.Children.Add(new Border
                {
                    BackgroundColor = Theme.PrimarySoft, StrokeThickness = 0, Margin = new Thickness(0, 0, 6, 6),
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 999 }, Padding = new Thickness(10, 4),
                    Content = new Label { Text = name, FontSize = Theme.FontCaption, TextColor = Theme.PrimaryText }
                });
            _recipients.Children.Add(chips);
        }

        _hint.Text = "רק התלמידים שבחרת יקבלו את ההודעה: התראה (או מייל, אם אין להם התראות), והיא תופיע אצלם ב\"הודעות\".";
        _send.Text = _chosen.Count == 0 ? "שליחה" : _chosen.Count == 1 ? "שליחה לתלמיד אחד" : $"שליחה ל-{_chosen.Count} תלמידים";
    }

    /// <summary>כל התלמידים (בלי המורה), לפי שם. בחשבון משפחתי - שם ההורה ושמות הילדים.</summary>
    private async Task<List<(string Uid, string Name, string? Kids)>> Students()
    {
        if (_students != null) return _students;
        var all = await FirebaseService.Db.Child("Students").OnceAsync<StudentModel>();
        _students = all.Where(s => s.Object != null && !string.IsNullOrWhiteSpace(s.Object.Email) && !FirebaseService.IsAdmin(s.Object.Email))
            .Select(s =>
            {
                var kids = s.Object.KidList;
                return (s.Key, string.IsNullOrWhiteSpace(s.Object.FullName) ? s.Object.Email : s.Object.FullName,
                        kids.Count > 0 ? string.Join(", ", kids.Select(k => k.Value.FullName)) : (string?)null);
            })
            .OrderBy(s => s.Item2, HebrewOrder).ToList();
        return _students;
    }

    /// <summary>רשימת כל התלמידים עם חיפוש ו"בחירת הכל". ביטול משאיר את הבחירה הקודמת.</summary>
    private async Task PickStudents()
    {
        List<(string Uid, string Name, string? Kids)> students;
        try { using (_popups.Busy()) students = await Students(); }
        catch (Exception ex)
        {
            AppLog.Error("TeacherMessages.Students", ex);
            await _popups.ShowAlert("שגיאה", "לא הצלחנו לטעון את התלמידים.", "סגור");
            return;
        }
        if (students.Count == 0) { await _popups.ShowAlert("אין תלמידים", "עוד אין תלמידים רשומים.", "הבנתי"); return; }

        var picked = new Dictionary<string, string>(_chosen);
        var rows = new VerticalStackLayout { Spacing = 0 };
        var count = new Label { FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, VerticalOptions = LayoutOptions.Center };
        var toggleAll = new Label { FontSize = Theme.FontCaption, TextColor = Theme.PrimaryText, VerticalOptions = LayoutOptions.Center };
        var search = new Entry { Placeholder = "חיפוש לפי שם", PlaceholderColor = Theme.TextFaint, TextColor = Theme.Text, FontSize = Theme.FontSmall, BackgroundColor = Colors.Transparent };
        var boxes = new List<(string Uid, string Name, string? Kids, Border Box, View Row)>();

        void Paint()
        {
            foreach (var b in boxes)
            {
                bool on = picked.ContainsKey(b.Uid);
                b.Box.BackgroundColor = on ? Theme.Primary : Colors.Transparent;
                b.Box.Stroke = on ? Theme.Primary : Theme.TextFaint;
                b.Box.Content = on ? Theme.Icon("check", Theme.OnPrimary, 16) : null;
            }
            count.Text = picked.Count == 0 ? "לא נבחרו תלמידים" : $"{picked.Count} נבחרו";
            toggleAll.Text = picked.Count == students.Count ? "ביטול הבחירה" : "בחירת הכל";
        }

        foreach (var s in students)
        {
            var box = new Border
            {
                WidthRequest = 22, HeightRequest = 22, StrokeThickness = 2, VerticalOptions = LayoutOptions.Center,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 7 }
            };
            var text = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center, Children = { new Label { Text = s.Name, FontSize = Theme.FontBody, TextColor = Theme.Text } } };
            if (s.Kids != null) text.Children.Add(new Label { Text = s.Kids, FontSize = Theme.FontCaption, TextColor = Theme.TextMuted });
            var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12, Padding = new Thickness(4, 10) };
            row.Add(box, 0, 0);
            row.Add(text, 1, 0);
            var captured = s;
            row.OnTap(() =>
            {
                if (!picked.Remove(captured.Uid)) picked[captured.Uid] = captured.Name;
                Paint();
            });
            boxes.Add((s.Uid, s.Name, s.Kids, box, row));
            rows.Children.Add(row);
            rows.Children.Add(new BoxView { HeightRequest = 1, Color = Theme.Line });
        }

        toggleAll.OnTap(() =>
        {
            if (picked.Count == students.Count) picked.Clear();
            else foreach (var s in students) picked[s.Uid] = s.Name;
            Paint();
        });
        search.TextChanged += (s, e) =>
        {
            string q = (e.NewTextValue ?? "").Trim();
            foreach (var b in boxes)
                b.Row.IsVisible = q.Length == 0 || b.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || (b.Kids?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
        };
        Paint();

        var top = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, Margin = new Thickness(2, 4, 2, 4) };
        top.Add(count, 0, 0);
        top.Add(toggleAll, 1, 0);
        var searchRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 6 };
        searchRow.Add(Theme.Icon("search", Theme.TextFaint, 20), 0, 0);
        searchRow.Add(search, 1, 0);
        var content = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Border { Stroke = Theme.Line, StrokeThickness = 1, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 }, Padding = new Thickness(10, 0), Content = searchRow },
                top,
                new ScrollView { MaximumHeightRequest = 360, Content = rows }
            }
        };

        const string ok = "אישור";
        if (await _popups.ShowDetailsSheet("בחירת תלמידים", content, "ביטול", new PopupAction(ok, Theme.Primary, Colors.White)) != ok) return;
        _chosen.Clear();
        foreach (var p in picked) _chosen[p.Key] = p.Value;
        Refresh();
    }

    private async Task Load()
    {
        try
        {
            var broadcasts = FirebaseService.Db.Child("Broadcasts").OnceAsync<BroadcastModel>();
            var direct = FirebaseService.Db.Child("DirectMessages").OnceAsync<BroadcastModel>();
            await Task.WhenAll(broadcasts, direct);
            var items = broadcasts.Result.Where(i => i.Object != null).Select(i => (i.Key, Direct: false, i.Object))
                .Concat(direct.Result.Where(i => i.Object != null).Select(i => (i.Key, Direct: true, i.Object)))
                .OrderByDescending(i => i.Object.At).ToList();
            _sent.Children.Clear();
            if (items.Count == 0)
                _sent.Children.Add(new Label { Text = "עוד לא נשלחו הודעות.", FontSize = Theme.FontSmall, TextColor = Theme.TextMuted });
            foreach (var item in items) _sent.Children.Add(Row(item.Key, item.Direct, item.Object));
        }
        catch (Exception ex)
        {
            AppLog.Error("TeacherMessages.Load", ex);
            _sent.Children.Clear();
            _sent.Children.Add(new Label { Text = "לא הצלחנו לטעון את ההודעות.", FontSize = Theme.FontSmall, TextColor = Theme.Danger });
        }
    }

    private View Row(string key, bool direct, BroadcastModel m)
    {
        string node = direct ? "DirectMessages" : "Broadcasts";
        var remove = new Border
        {
            WidthRequest = 34, HeightRequest = 34, StrokeThickness = 0, BackgroundColor = Theme.DangerSoft,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 }, VerticalOptions = LayoutOptions.Start,
            Content = Theme.Icon("delete", Theme.Danger, 18)
        };
        remove.OnTap(async () =>
        {
            string who = direct ? "אצל מי שקיבל אותה" : "אצל כל התלמידים";
            if (!await _popups.ShowConfirm("מחיקת הודעה", $"למחוק את ההודעה? היא תיעלם {who} (התראות שכבר נשלחו לא חוזרות).", "כן, מחק", "ביטול")) return;
            try
            {
                using (_popups.Busy()) await FirebaseService.Db.Child(node).Child(key).DeleteAsync();
                await Load();
            }
            catch (Exception ex)
            {
                AppLog.Error("TeacherMessages.Delete", ex);
                await _popups.ShowAlert("שגיאה", "ההודעה לא נמחקה. נסו שוב.", "סגור");
            }
        });

        var names = direct ? (m.To?.Values ?? Enumerable.Empty<string>()).OrderBy(n => n, HebrewOrder).ToList() : new List<string>();
        var to = new HorizontalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Theme.Icon(direct ? "group" : "campaign", Theme.PrimaryText, 15),
                new Label { Text = direct ? string.Join(", ", names) : "כל התלמידים", FontSize = 12, TextColor = Theme.PrimaryText, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.WordWrap }
            }
        };
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10 };
        grid.Add(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label { Text = MessagesPage.When(m.At), FontSize = 12, TextColor = Theme.TextMuted },
                to,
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
        if (!_toAll && _chosen.Count == 0) { await _popups.ShowAlert("לא נבחרו תלמידים", "בחרו למי לשלוח את ההודעה.", "הבנתי"); return; }

        string who = _toAll ? "לכל התלמידים" : _chosen.Count == 1 ? $"ל{_chosen.Values.First()}" : $"ל-{_chosen.Count} תלמידים";
        if (!await _popups.ShowConfirm("שליחת הודעה", $"לשלוח {who}?\n\n\"{text}\"", "כן, שלח", "ביטול")) return;
        try
        {
            var data = new Dictionary<string, object> { ["Text"] = text, ["At"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
            using (_popups.Busy())
            {
                if (_toAll) await FirebaseService.Db.Child("Broadcasts").PostAsync(data);
                else
                {
                    data["To"] = new Dictionary<string, string>(_chosen);
                    await FirebaseService.Db.Child("DirectMessages").PostAsync(data);
                }
            }
            _editor.Text = "";
            _chosen.Clear();
            Refresh();
            await Load();
            await _popups.ShowAlert("נשלח", $"ההודעה נשלחה {who}.", "מעולה");
        }
        catch (Exception ex)
        {
            AppLog.Error("TeacherMessages.Send", ex);
            await _popups.ShowAlert("שגיאה", "ההודעה לא נשלחה. נסו שוב.", "סגור");
        }
    }
}

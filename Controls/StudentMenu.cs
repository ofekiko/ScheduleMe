using Firebase.Database.Query;

namespace OfekTutor.Controls;

/// <summary>
/// התלמיד: הסרגל העליון (☰ + כותרת) בכל המסכים, ותפריט הצד שנפתח ממנו:
/// הודעות · פרופיל · צור קשר · פרטיות ואבטחה · התנתקות.
/// התפריט נפתח מעל המסך (נכנס לגריד הראשי של הדף) ונסגר בלחיצה על הרקע.
/// </summary>
public static class StudentMenu
{
    public const string TeacherPhone = "0558824368";
    private const double PanelWidth = 290;

    /// <summary>לכל דף עם ☰ - החלון הקופץ שלו (כדי לפתוח שוב את התפריט אחרי מעבר בין בהיר לכהה).</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContentPage, PopupHost> _hosts = new();

    /// <summary>האם תפריט הצד פתוח עכשיו.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>אחרי מעבר בין בהיר לכהה: פותח מיד (בלי אנימציה) את התפריט בדף החדש. false אם אין בדף ☰.</summary>
    public static bool ReopenOn(Page? page)
    {
        if (page is not ContentPage cp || !_hosts.TryGetValue(cp, out var popups)) return false;
        IsOpen = true;
        // מחכים שהדף ייטען ויצויר - אחרת מה שמאחורי התפריט עוד לא קיים ונראה שחור
        _ = ReopenWhenLoaded(cp, popups);
        return true;
    }

    private static async Task ReopenWhenLoaded(ContentPage cp, PopupHost popups)
    {
        for (int i = 0; i < 40 && !(cp.IsLoaded && cp.Width > 0); i++) await Task.Delay(25);
        await Task.Delay(16);
        Open(cp, popups, instant: true);
    }

    /// <summary>הסרגל העליון: ☰ (עם נקודה אדומה כשיש הודעה חדשה) והכותרת.</summary>
    public static View TopBar(ContentPage page, string title, PopupHost popups)
    {
        // ☰ מימין, הכותרת באמצע, ואייקון הפרופיל משמאל (פותח את הפרופיל)
        return Theme.FloatingBar(Burger(page, popups), title, ProfileButton(page));
    }

    /// <summary>אייקון הפרופיל (צד שמאל של הסרגל העליון, גם ביומן) - פותח את הפרופיל.</summary>
    public static View ProfileButton(ContentPage page)
    {
        var avatarHost = new ContentView { HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Center, Content = Theme.Avatar() };
        avatarHost.OnTap(async () =>
        {
            try { await page.Navigation.PushAsync(new StudentProfilePage(FirebaseService.CurrentEmail ?? "")); }
            catch (Exception ex) { AppLog.Error("StudentMenu.Avatar", ex); }
        });
        return avatarHost;
    }

    /// <summary>כפתור ☰ לבד (ביומן הוא יושב בשורה של החודש).</summary>
    public static View Burger(ContentPage page, PopupHost popups)
    {
        _hosts.AddOrUpdate(page, popups);
        var dot = new Border
        {
            WidthRequest = 10, HeightRequest = 10, StrokeThickness = 0, BackgroundColor = Theme.Danger,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
            HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(0, -3, -3, 0),
            IsVisible = MessagesState.Unread > 0
        };
        // ☰ על אריח אינדיגו בהיר, הנקודה האדומה בפינה
        var burger = new Grid
        {
            WidthRequest = 36, HeightRequest = 36, VerticalOptions = LayoutOptions.Center,
            Children = { Theme.BarTile("menu"), dot }
        };
        burger.OnTap(() => Open(page, popups));
        void Sync() => dot.IsVisible = MessagesState.Unread > 0;
        MessagesState.Changed += Sync;
        burger.HorizontalOptions = LayoutOptions.Start;
        return burger;
    }

    /// <summary>פותח את תפריט הצד מעל הדף (צריך שה-Content של הדף יהיה Grid).</summary>
    public static void Open(ContentPage page, PopupHost popups, bool instant = false) => OpenPanel(page, instant, go =>
    {
        string name = MessagesState.StudentName;
        var unread = MessagesState.Unread;
        return new List<View>
        {
            Head(name, name.Length > 0 ? $"שלום, {FirstName(name)}" : "שלום"),
            Line(),
            Item("forum", "הודעות", () => go(() => page.Navigation.PushAsync(new MessagesPage())), badge: unread),
            Item("person", "פרופיל", () => go(() => page.Navigation.PushAsync(new StudentProfilePage(FirebaseService.CurrentEmail ?? "")))),
            Line(),
            new VerticalStackLayout
            {
                Spacing = 6, Padding = new Thickness(18, 6, 18, 8),
                Children = { new Label { Text = "מראה", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted }, Appearance.Picker() }
            },
            Line(),
            Item("help", "איך זה עובד", () => go(() => StudentGuide.Show(popups))),
            Item("support_agent", "צור קשר", () => go(() => ShowContact(popups))),
            Item("gavel", "תקנון", () => go(() => page.Navigation.PushAsync(new TermsPage()))),
            Item("shield", "פרטיות ואבטחה", () => go(() => page.Navigation.PushAsync(new PrivacyPolicyPage()))),
            Line(),
            Item("logout", "התנתקות", () => go(() => Logout(popups)), Theme.Danger)
        };
    });

    /// <summary>
    /// תפריט צד כללי (גם של המורה, Controls/TeacherMenu): נפתח מעל הדף מימין ונסגר בלחיצה על הרקע.
    /// build מקבל go(action) - סוגר את התפריט ואז מריץ את הפעולה - ומחזיר את השורות.
    /// </summary>
    public static void OpenPanel(ContentPage page, Func<Action<Func<Task>>, IList<View>> build) => OpenPanel(page, false, build);

    /// <summary>instant = בלי אנימציית כניסה (כשהתפריט נפתח מחדש אחרי מעבר בין בהיר לכהה).</summary>
    public static async void OpenPanel(ContentPage page, bool instant, Func<Action<Func<Task>>, IList<View>> build)
    {
        if (page.Content is not Grid root) return;
        PopupHost.DismissAll();

        var dim = new BoxView { Color = Theme.Dim, Opacity = 0 };
        var panel = new Border
        {
            WidthRequest = PanelWidth, HorizontalOptions = LayoutOptions.Start, // RTL: מימין
            BackgroundColor = Theme.Surface, StrokeThickness = 0,
        };
        var overlay = new Grid { Children = { dim, panel } };
        Grid.SetRowSpan(overlay, Math.Max(1, root.RowDefinitions.Count));
        Grid.SetColumnSpan(overlay, Math.Max(1, root.ColumnDefinitions.Count));

        bool closing = false;
        async Task Close()
        {
            if (closing) return;
            closing = true;
            IsOpen = false;
            await Task.WhenAll(panel.TranslateToAsync(Shift(), 0, 180, Easing.CubicIn), dim.FadeToAsync(0, 180));
            root.Children.Remove(overlay);
        }
        // RTL: התפריט בצד ימין, ונכנס מימין (ב-Windows ההיפוך לא תמיד חל על ההזזה, אז לפי הכיוון בפועל)
        double Shift() => page.FlowDirection == FlowDirection.RightToLeft ? PanelWidth : -PanelWidth;

        dim.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await Close()) });

        async void Go(Func<Task> action)
        {
            await Close();
            try { await action(); }
            catch (Exception ex) { AppLog.Error("StudentMenu.Go", ex); }
        }

        var items = new VerticalStackLayout { Spacing = 0 };
        foreach (var v in build(Go)) items.Children.Add(v);
        panel.Content = new ScrollView { Content = items };

        root.Children.Add(overlay);
        IsOpen = true;
        // בפתיחה מיידית: הפאנל במקום מיד, והרקע מגיע לשקיפות בדהייה קצרה (שקיפות שנקבעת ישירות לפני הציור יוצאת אטומה באנדרואיד)
        if (instant) { panel.TranslationX = 0; await dim.FadeToAsync(0.4, 90); return; }
        panel.TranslationX = Shift();
        await Task.WhenAll(panel.TranslateToAsync(0, 0, 220, Easing.CubicOut), dim.FadeToAsync(0.4, 220));
    }

    /// <summary>ראש התפריט: עיגול עם האות הראשונה, ברכה והאימייל.</summary>
    public static View Head(string name, string hello)
    {
        var avatar = new Border
        {
            WidthRequest = 46, HeightRequest = 46, StrokeThickness = 0, BackgroundColor = Theme.PrimarySoft,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
            Content = name.Length > 0
                ? new Label { Text = name[..1], FontSize = 20, FontAttributes = FontAttributes.None, TextColor = Theme.ButtonText, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
                : Theme.Icon("person", Theme.Primary, 26)
        };
        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12, Padding = new Thickness(18, 46, 18, 18) };
        head.Add(avatar, 0, 0);
        head.Add(new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center, Spacing = 0,
            Children =
            {
                new Label { Text = hello, FontSize = 17, FontAttributes = FontAttributes.None, TextColor = Theme.Text },
                new Label { Text = FirebaseService.CurrentEmail ?? "", FontSize = Theme.FontCaption, TextColor = Theme.TextMuted, LineBreakMode = LineBreakMode.TailTruncation }
            }
        }, 1, 0);
        return head;
    }

    public static string FirstName(string full) => (full ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

    public static View Line() => new BoxView { HeightRequest = 1, Color = Theme.Line, Margin = new Thickness(0, 6) };

    public static View Item(string icon, string text, Action onTap, Color? color = null, int badge = 0)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(36)), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            Padding = new Thickness(18, 13)
        };
        grid.Add(Theme.Icon(icon, color ?? Theme.Slate, 22), 0, 0);
        grid.Add(new Label { Text = text, FontSize = Theme.FontBody, TextColor = color ?? Theme.Text, VerticalOptions = LayoutOptions.Center }, 1, 0);
        if (badge > 0)
            grid.Add(new Border
            {
                BackgroundColor = Theme.Danger, StrokeThickness = 0, Padding = new Thickness(7, 1),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 }, VerticalOptions = LayoutOptions.Center,
                Content = new Label { Text = badge > 9 ? "9+" : badge.ToString(), FontSize = 12, FontAttributes = FontAttributes.None, TextColor = Colors.White }
            }, 2, 0);
        grid.OnTap(onTap);
        return grid;
    }

    public static async Task Logout(PopupHost popups)
    {
        if (!await popups.ShowConfirm("התנתקות", "להתנתק?", "התנתקות", "ביטול")) return;
        // ההתראות ממשיכות להגיע גם אחרי התנתקות (תזכורות לשיעורים), לכן לא מוחקים את כתובת ההתראות
        FirebaseService.SignOut();
        MessagesState.Reset();
        Application.Current!.Windows[0].Page = new AppNavigationPage(new LoginPage());
    }

    public static async Task OpenWhatsApp(string? text = null)
    {
        string url = $"https://wa.me/972{TeacherPhone[1..]}" + (string.IsNullOrEmpty(text) ? "" : $"?text={Uri.EscapeDataString(text)}");
        await Launcher.OpenAsync(new Uri(url));
    }

    public static async Task ShowContact(PopupHost popups)
    {
        const string whatsapp = "הודעת WhatsApp";
        const string call = $"חיוג ({TeacherPhone})";
        const string copy = "העתקת מספר הטלפון";

        string? choice = await popups.ShowActionSheet("צור קשר עם אופק", "סגירה",
            new PopupAction(whatsapp, Color.FromArgb("#1F9D55"), Icon: "chat"),
            new PopupAction(call, Icon: "call"),
            new PopupAction(copy, Icon: "content_copy"));
        try
        {
            switch (choice)
            {
                case whatsapp: await OpenWhatsApp(); break;
                case call: PhoneDialer.Open(TeacherPhone); break;
                case copy:
                    await Clipboard.SetTextAsync(TeacherPhone);
                    await popups.ShowAlert("הועתק", "מספר הטלפון הועתק.", "אישור");
                    break;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error($"Contact/{choice}", ex);
            await popups.ShowAlert("לא זמין", $"לא הצלחנו לפתוח. מספר הטלפון: {TeacherPhone}", "סגירה");
        }
    }
}

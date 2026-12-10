namespace OfekTutor.Controls;

/// <summary>
/// תפריט הצד של המורה (☰ בסרגל העליון של הבית, היומן והתשלומים): תלמידים · הודעות · הגדרות · תקנון · פרטיות · התנתקות.
/// אותו פאנל כמו אצל התלמיד (StudentMenu.OpenPanel).
/// </summary>
public static class TeacherMenu
{
    /// <summary>כפתור ☰ שפותח את התפריט.</summary>
    public static View Burger(ContentPage page)
    {
        var tile = Theme.BarTile("menu");
        tile.HorizontalOptions = LayoutOptions.Start;
        tile.OnTap(() => Open(page));
        return tile;
    }

    public static void Open(ContentPage page) => StudentMenu.OpenPanel(page, go => new List<View>
    {
        StudentMenu.Head("אופק", "שלום, אופק"),
        StudentMenu.Line(),
        StudentMenu.Item("group", "תלמידים", () => go(() => page.Navigation.PushAsync(new StudentsPage()))),
        StudentMenu.Item("campaign", "הודעות", () => go(() => page.Navigation.PushAsync(new TeacherMessagesPage()))),
        StudentMenu.Item("rate_review", "משוב", () => go(() => page.Navigation.PushAsync(new FeedbackPage()))),
        StudentMenu.Item("settings", "הגדרות", () => go(() => page.Navigation.PushAsync(new SettingsPage()))),
        StudentMenu.Line(),
        StudentMenu.Item("gavel", "תקנון", () => go(() => page.Navigation.PushAsync(new TermsPage()))),
        StudentMenu.Item("shield", "פרטיות ואבטחה", () => go(() => page.Navigation.PushAsync(new PrivacyPolicyPage()))),
        StudentMenu.Line(),
        StudentMenu.Item("logout", "התנתקות", () => go(() => Logout(page)), Theme.Danger)
    });

    /// <summary>התנתקות עם אישור, בחלון של הדף (כל דף של המורה מחזיק PopupHost).</summary>
    private static async Task Logout(ContentPage page)
    {
        if (page.GetVisualTreeDescendants().OfType<PopupHost>().FirstOrDefault() is { } popups)
            await StudentMenu.Logout(popups);
        else if (await page.DisplayAlert("התנתקות", "להתנתק?", "התנתקות", "ביטול"))
        {
            FirebaseService.SignOut();
            Application.Current!.Windows[0].Page = new AppNavigationPage(new LoginPage());
        }
    }
}

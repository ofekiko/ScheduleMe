namespace OfekTutor.Controls;

/// <summary>
/// תפריט הצד של המורה (☰ בסרגל העליון של הבית, היומן והתשלומים): תלמידים · הודעות · הגדרות.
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
        StudentMenu.Item("settings", "הגדרות", () => go(() => page.Navigation.PushAsync(new SettingsPage())))
    });
}

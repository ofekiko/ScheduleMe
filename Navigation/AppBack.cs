namespace OfekTutor;

/// <summary>מסך עם שלבים פנימיים (למשל דפי עבודה: כיתה → תחום → נושא) שכפתור "חזור" של הטלפון מחזיר שלב אחד אחורה.</summary>
public interface IBackStep
{
    /// <returns>true אם חזר שלב, false אם כבר במסך הראשון.</returns>
    bool StepBack();
}

/// <summary>
/// כפתור "חזור" של הטלפון: תמיד צעד אחד אחורה.
/// חלון פתוח נסגר → מסך שנפתח מעל (למשל עריכת סיכום) נסגר → שלב פנימי במסך → טאב אחר חוזר ל"בית" → מ"בית" יוצאים מהאפליקציה.
/// </summary>
public static class AppBack
{
    /// <returns>true אם האפליקציה טיפלה בלחיצה, false = התנהגות רגילה של אנדרואיד (יציאה).</returns>
    public static bool Handle()
    {
        try
        {
            if (Controls.PopupHost.DismissOpen()) return true;
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page == null) return false;
            if (page.Navigation.ModalStack.Count > 0) { _ = page.Navigation.PopModalAsync(); return true; }
            if (page is AppTabs tabs)
            {
                if (tabs.CurrentPage is NavigationPage nav)
                {
                    if (nav.Navigation.NavigationStack.Count > 1) { _ = nav.PopAsync(); return true; }
                    if (nav.RootPage is IBackStep step && step.StepBack()) return true;
                }
                if (tabs.Children.Count > 0 && tabs.CurrentPage != tabs.Children[0]) { tabs.CurrentPage = tabs.Children[0]; return true; }
                return false;
            }
            if (page is NavigationPage root && root.Navigation.NavigationStack.Count > 1) { _ = root.PopAsync(); return true; }
        }
        catch (Exception ex) { AppLog.Error("AppBack", ex); }
        return false;
    }
}

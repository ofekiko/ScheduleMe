namespace OfekTutor;

/// <summary>
/// החלקה ביומן: החלקה על השעות מעבירה יום, החלקה על סרגל הימים למעלה מעבירה שבוע.
/// באנדרואיד ההחלקה נקלטת ב-MainActivity (לפני שהכפתורים/הגלילה "בולעים" אותה) ומגיעה לכאן.
/// בעברית הבא משמאל: החלקה ימינה (האצבע זזה ימינה) = הבא, כמו החצים בראש היומן.
/// </summary>
public static class CalendarSwipe
{
    /// <summary>startX/startY בפיקסלים של המסך; next = true כשהאצבע זזה ימינה.</summary>
    public static event Action<float, float, bool>? Swiped;

    public static void Raise(float startX, float startY, bool next) => Swiped?.Invoke(startX, startY, next);

    /// <param name="moveDays">מעביר את היומן במספר ימים (שלילי = אחורה).</param>
    public static void Attach(ContentPage page, View header, View body, Controls.PopupHost popups, Func<int, Task> moveDays)
    {
        bool busy = false;

        async void OnSwiped(float x, float y, bool next)
        {
            if (busy || popups.IsVisible) return; // חלון פתוח - ההחלקה שייכת לו
            int days;
            if (Contains(header, x, y)) days = next ? 7 : -7;
            else if (Contains(body, x, y)) days = next ? 1 : -1;
            else return;

            busy = true;
            try
            {
                // התאריך מתחלף מיד; אם צריך לטעון שבוע חדש, הטעינה ממשיכה ברקע
                var moving = moveDays(days);
                // תחושה של מעבר: התוכן נכנס בעדינות מהצד שאליו עברו (בשבוע - MoveDays מנפיש בעצמו)
                if (days is 1 or -1) await SoftIn(body, next ? 1 : -1);
                await moving;
            }
            catch (Exception ex) { AppLog.Error("CalendarSwipe", ex); }
            finally { busy = false; body.TranslationX = 0; body.Opacity = 1; }
        }

        page.Appearing += (s, e) => { Swiped -= OnSwiped; Swiped += OnSwiped; };
        page.Disappearing += (s, e) => Swiped -= OnSwiped;
    }

    /// <summary>
    /// מעבר עדין בין ימים ושבועות: התוכן החדש מופיע בדהייה ותזוזה קטנה (12 פיקסלים) מהכיוון שאליו עברו.
    /// dir = 1 קדימה (נכנס משמאל, כמו בעברית), -1 אחורה.
    /// </summary>
    public static async Task SoftIn(View view, int dir)
    {
        view.AbortAnimation("FadeTo");
        view.AbortAnimation("TranslateTo");
        view.TranslationX = dir > 0 ? -12 : 12;
        view.Opacity = 0;
        // פריים אחד להחלפת התוכן, ורק אחריו האנימציה: אחרת שניהם נופלים על אותו פריים והמעבר נתקע בהתחלה
        await Task.Delay(16);
#if ANDROID
        // בזמן האנימציה התוכן הוא תמונה אחת (שכבת חומרה): בלי זה כל פריים מצייר מחדש את כל המשבצות
        var native = view.Handler?.PlatformView as Android.Views.View;
        native?.SetLayerType(Android.Views.LayerType.Hardware, null);
#endif
        try
        {
            await Task.WhenAll(view.TranslateTo(0, 0, 200, Easing.CubicOut), view.FadeTo(1, 200, Easing.CubicOut));
        }
        finally
        {
            view.TranslationX = 0;
            view.Opacity = 1;
#if ANDROID
            native?.SetLayerType(Android.Views.LayerType.None, null);
#endif
        }
    }

    /// <summary>האם נקודה על המסך (בפיקסלים) נמצאת בתוך התחום של הרכיב.</summary>
    private static bool Contains(View view, float screenX, float screenY)
    {
#if ANDROID
        if (view.Handler?.PlatformView is not Android.Views.View v || !v.IsShown) return false;
        var loc = new int[2];
        v.GetLocationOnScreen(loc);
        return screenX >= loc[0] && screenX <= loc[0] + v.Width && screenY >= loc[1] && screenY <= loc[1] + v.Height;
#else
        return false;
#endif
    }
}

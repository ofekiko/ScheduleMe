namespace OfekTutor.Controls;

/// <summary>
/// המסגרת של הגיליון שעולה מלמטה. אפשר לגרור אותו למטה מכל מקום עליו (לא רק מהפס העליון):
/// כשהתוכן בתוכו כבר גלול עד למעלה, גרירה למטה מזיזה את הגיליון במקום את התוכן.
/// הגרירה לא עוברת למסך שמאחור (שם היא הייתה מרעננת את הדף וסוגרת את הגיליון).
/// </summary>
public class SheetBorder : Border
{
    /// <summary>כמה הגיליון נגרר למטה עד עכשיו (ביחידות של MAUI).</summary>
    public event Action<double>? Dragging;
    /// <summary>הגרירה הסתיימה, עם המרחק הסופי.</summary>
    public event Action<double>? Released;

    internal void RaiseDragging(double dy) => Dragging?.Invoke(dy);
    internal void RaiseReleased(double dy) => Released?.Invoke(dy);
}

#if ANDROID
public class SheetBorderHandler : Microsoft.Maui.Handlers.BorderHandler
{
    protected override Microsoft.Maui.Platform.ContentViewGroup CreatePlatformView() =>
        new SheetViewGroup(Context, this);

    private class SheetViewGroup : Microsoft.Maui.Platform.ContentViewGroup
    {
        private readonly SheetBorderHandler _handler;
        private readonly int _slop;
        private float _downX, _downY;
        private bool _dragging, _blocked;

        public SheetViewGroup(Android.Content.Context context, SheetBorderHandler handler) : base(context)
        {
            _handler = handler;
            _slop = Android.Views.ViewConfiguration.Get(context)?.ScaledTouchSlop ?? 16;
        }

        private float Density => Context?.Resources?.DisplayMetrics?.Density ?? 3f;

        public override bool DispatchTouchEvent(Android.Views.MotionEvent? e)
        {
            // המסך שמאחור (למשל משיכה לרענון) לא מקבל את הגרירה
            if (e?.Action == Android.Views.MotionEventActions.Down)
                Parent?.RequestDisallowInterceptTouchEvent(true);
            return base.DispatchTouchEvent(e);
        }

        public override bool OnInterceptTouchEvent(Android.Views.MotionEvent? e)
        {
            if (e == null) return false;
            switch (e.ActionMasked)
            {
                case Android.Views.MotionEventActions.Down:
                    Start(e);
                    // אם נוגעים בתוכן שעדיין גלול למטה - קודם הוא נגלל למעלה, והגיליון לא זז בגרירה הזו
                    _blocked = ScrolledAt(this, e.RawX, e.RawY);
                    return false;
                case Android.Views.MotionEventActions.Move:
                    return ShouldDrag(e);
            }
            return false;
        }

        public override bool OnTouchEvent(Android.Views.MotionEvent? e)
        {
            if (e == null) return false;
            switch (e.ActionMasked)
            {
                case Android.Views.MotionEventActions.Down:
                    // נגיעה בשטח ריק בגיליון: מקבלים את המשך הגרירה
                    Start(e);
                    _blocked = false;
                    return true;
                case Android.Views.MotionEventActions.Move:
                    if (!_dragging && !ShouldDrag(e)) return true;
                    _handler.Sheet?.RaiseDragging(Math.Max(0, e.RawY - _downY - _slop) / Density);
                    return true;
                case Android.Views.MotionEventActions.Up:
                case Android.Views.MotionEventActions.Cancel:
                    if (_dragging) _handler.Sheet?.RaiseReleased(Math.Max(0, e.RawY - _downY - _slop) / Density);
                    _dragging = false;
                    return true;
            }
            return true;
        }

        private void Start(Android.Views.MotionEvent e)
        {
            _downX = e.RawX;
            _downY = e.RawY;
            _dragging = false;
        }

        private bool ShouldDrag(Android.Views.MotionEvent e)
        {
            if (_dragging) return true;
            if (_blocked) return false;
            float dy = e.RawY - _downY, dx = e.RawX - _downX;
            if (dy > _slop && dy > Math.Abs(dx) * 1.2f) _dragging = true;
            return _dragging;
        }

        /// <summary>האם מתחת לאצבע יש תוכן שאפשר עוד לגלול למעלה.</summary>
        private static bool ScrolledAt(Android.Views.View v, float x, float y)
        {
            if (!v.IsShown) return false;
            int[] loc = new int[2];
            v.GetLocationOnScreen(loc);
            if (x < loc[0] || y < loc[1] || x > loc[0] + v.Width || y > loc[1] + v.Height) return false;
            if (v.CanScrollVertically(-1)) return true;
            if (v is Android.Views.ViewGroup g)
                for (int i = 0; i < g.ChildCount; i++)
                    if (g.GetChildAt(i) is { } child && ScrolledAt(child, x, y)) return true;
            return false;
        }
    }

    private SheetBorder? Sheet => VirtualView as SheetBorder;
}
#endif

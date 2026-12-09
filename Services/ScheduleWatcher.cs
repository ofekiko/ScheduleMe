using Firebase.Database.Query;

namespace OfekTutor;

/// <summary>
/// מאזין ל-/ScheduleStamp (השרת מעדכן אותו בכל שינוי ביומן) וקורא ל-onChange כשמשהו השתנה,
/// כדי שהמסך יתעדכן לבד - למשל כשהשיעור נקבע או בוטל בטלפון אחר.
/// מפעילים כשהמסך מופיע ומפסיקים כשהוא נעלם. הערך הראשון (מיד אחרי ההתחברות) לא נחשב שינוי.
/// </summary>
public sealed class ScheduleWatcher
{
    private IDisposable? _subscription;
    private CancellationTokenSource? _debounce;
    private long? _last;

    public void Start(Func<Task> onChange)
    {
        if (_subscription != null || FirebaseService.Auth.User == null) return;
        _last = null;
        try
        {
            _subscription = FirebaseService.Db.Child("ScheduleStamp").AsObservable<long>().Subscribe(ev =>
            {
                if (ev.Key != "At") return;
                long value = ev.Object;
                if (_last == null) { _last = value; return; } // המצב בזמן ההתחברות - המסך כבר טעון
                if (value == _last) return;
                _last = value;

                // כמה שינויים ברצף (למשל העברה) - רענון אחד
                _debounce?.Cancel();
                var cts = _debounce = new CancellationTokenSource();
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await Task.Delay(1200, cts.Token);
                        await onChange();
                    }
                    catch (TaskCanceledException) { }
                    catch (Exception ex) { AppLog.Error("ScheduleWatcher.onChange", ex); }
                });
            }, ex => AppLog.Info($"ScheduleWatcher stream stopped: {ex.Message}"));
        }
        catch (Exception ex) { AppLog.Error("ScheduleWatcher.Start", ex); }
    }

    public void Stop()
    {
        _debounce?.Cancel();
        _subscription?.Dispose();
        _subscription = null;
    }
}

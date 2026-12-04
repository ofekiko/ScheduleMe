using Firebase.Database.Query;

namespace OfekTutor;

/// <summary>
/// יומן שגיאות: לקובץ במכשיר (FileSystem.AppDataDirectory/ofektutor.log), וגם דיווח לשרת (/ClientErrors),
/// כדי שהמורה יידע על תקלות אצל תלמידים בלי שיצטרכו להסביר. כל בוקר נשלח למורה מייל סיכום (dailyErrorDigest).
/// קריסה (שגיאה שלא טופלה) נשמרת לקובץ ונשלחת בפתיחה הבאה של האפליקציה, כי באותו רגע האפליקציה נסגרת.
/// </summary>
public static class AppLog
{
    private static readonly object _lock = new();

    // לא מציפים את השרת: עד 20 דיווחים לכל הפעלה, ואותה שגיאה רק פעם אחת
    private const int MaxReportsPerSession = 20;
    private static int _reportsSent;
    private static readonly HashSet<string> _reported = new();

    public static string LogPath => Path.Combine(FileSystem.AppDataDirectory, "ofektutor.log");
    private static string PendingCrashPath => Path.Combine(FileSystem.AppDataDirectory, "pending-crash.txt");

    public static void Error(string where, Exception ex)
    {
        Write($"ERROR in {where}: {ex}");
        // שגיאות תקשורת (אין אינטרנט) ושגיאות "רגילות" מהשרת (למשל "המשבצת תפוסה") הן לא תקלות
        if (ex is CloudFunctionException || ex is HttpRequestException || ex is TaskCanceledException) return;
        _ = Report(where, ex.ToString());
    }

    public static void Info(string message) => Write(message);

    private static void Write(string message)
    {
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            System.Diagnostics.Debug.WriteLine(message);
        }
        catch
        {
            // אסור שהיומן עצמו יפיל את האפליקציה
        }
    }

    /// <summary>שולח דיווח לשרת. אם אין משתמש מחובר - לא נשלח (חוקי המסד דורשים התחברות).</summary>
    private static async Task Report(string where, string details)
    {
        try
        {
            if (FirebaseService.Auth.User == null) return;
            string key = where + "|" + details.Split('\n')[0];
            lock (_lock)
            {
                if (_reportsSent >= MaxReportsPerSession || !_reported.Add(key)) return;
                _reportsSent++;
            }

            await FirebaseService.Db.Child("ClientErrors").PostAsync(new Dictionary<string, object?>
            {
                ["At"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                ["Where"] = Trim(where, 200),
                ["Message"] = Trim(details, 4000),
                ["Platform"] = $"{DeviceInfo.Current.Platform} {DeviceInfo.Current.VersionString} ({DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model})",
                ["Version"] = AppInfo.Current.VersionString,
                ["Uid"] = FirebaseService.CurrentUid
            });
        }
        catch (Exception ex)
        {
            // לא קוראים ל-Error כאן (לולאה); רק לקובץ
            Write($"Report failed: {ex.Message}");
        }
    }

    private static string Trim(string text, int max) => text.Length <= max ? text : text[..max];

    public static void HookGlobalHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            Write($"UNHANDLED: {e.ExceptionObject}");
            SavePendingCrash($"UNHANDLED: {e.ExceptionObject}");
        };
        TaskScheduler.UnobservedTaskException += (s, e) =>
        {
            Write($"UNOBSERVED TASK: {e.Exception}");
            e.SetObserved();
            _ = Report("UnobservedTask", e.Exception.ToString());
        };
    }

    private static void SavePendingCrash(string details)
    {
        try { File.WriteAllText(PendingCrashPath, details); } catch { }
    }

    /// <summary>שולח קריסה מההפעלה הקודמת (נקרא כשהמשתמש מחובר - בכניסה ליומן).</summary>
    public static async Task FlushPendingCrash()
    {
        try
        {
            if (!File.Exists(PendingCrashPath) || FirebaseService.Auth.User == null) return;
            string details = File.ReadAllText(PendingCrashPath);
            File.Delete(PendingCrashPath);
            await Report("Crash (previous run)", details);
        }
        catch (Exception ex)
        {
            Write($"FlushPendingCrash failed: {ex.Message}");
        }
    }
}

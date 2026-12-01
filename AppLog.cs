namespace OfekTutor;

/// <summary>
/// יומן שגיאות פשוט לקובץ, כדי שאפשר יהיה לראות מה נכשל גם בלי דיבאגר.
/// הקובץ נמצא ב-FileSystem.AppDataDirectory/ofektutor.log
/// </summary>
public static class AppLog
{
    private static readonly object _lock = new();

    public static string LogPath => Path.Combine(FileSystem.AppDataDirectory, "ofektutor.log");

    public static void Error(string where, Exception ex) => Write($"ERROR in {where}: {ex}");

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

    public static void HookGlobalHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            Write($"UNHANDLED: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (s, e) =>
        {
            Write($"UNOBSERVED TASK: {e.Exception}");
            e.SetObserved();
        };
    }
}

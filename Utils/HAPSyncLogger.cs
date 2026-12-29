using System;
using System.IO;

namespace HAPSync.Utils;

/// <summary>
/// Centralized application data path resolution and file logging under %APPDATA%\HAPSync.
/// </summary>
public static class HAPSyncLogger
{
    private const string AppFolderName = "HAPSync";
    private const string LogFileName = "hapsync.log";
    private static readonly object SyncLock = new();

    public static string GetAppDataDirectory()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string dir = Path.Combine(appData, AppFolderName);
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
        return dir;
    }

    public static string GetLogFilePath() => Path.Combine(GetAppDataDirectory(), LogFileName);

    public static void LogInfo(string context, string message) => WriteEntry("INFO", context, message);

    public static void LogWarning(string context, string message) => WriteEntry("WARN", context, message);

    public static void LogError(string context, string message, Exception? ex = null)
    {
        string detail = ex != null ? $"{message} | {ex.GetType().Name}: {ex.Message}" : message;
        WriteEntry("ERROR", context, detail);
    }

    private static void WriteEntry(string level, string context, string message)
    {
        try
        {
            string logPath = GetLogFilePath();
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] [{context}] {message}{Environment.NewLine}";
            lock (SyncLock)
            {
                File.AppendAllText(logPath, line);
            }
        }
        catch
        {
            // Last-resort safeguard: logging itself must never crash Revit.
        }
    }
}

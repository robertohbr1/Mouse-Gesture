using System;
using System.IO;
using System.Text.Json;

namespace MouseKeyb;

/// <summary>
/// Writes thread-safe structured JSON log entries with automatic size rotation.
/// </summary>
public static class StructuredLogger
{
    private const long MaxLogBytes = 2 * 1024 * 1024;
    private static readonly object SyncLock = new();

    internal static string? LogDirectoryOverride { get; set; }

    public static string GetLogDirectory()
    {
        if (!string.IsNullOrWhiteSpace(LogDirectoryOverride))
        {
            return LogDirectoryOverride;
        }
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MouseKeyb", "logs");
    }

    public static string GetLogFilePath() => Path.Combine(GetLogDirectory(), "mousekeyb.log");

    /// <summary>
    /// Appends a structured JSON info log entry with timestamp, level, and message.
    /// </summary>
    public static void LogInfo(string eventMessage, bool overwrite = false)
    {
        WriteJsonEntry("INFO", eventMessage, overwrite);
    }

    /// <summary>
    /// Appends a structured JSON error log entry with timestamp, level, and message.
    /// </summary>
    public static void LogError(string errorMessage)
    {
        WriteJsonEntry("ERROR", errorMessage, false);
    }

    private static void WriteJsonEntry(string level, string message, bool overwrite)
    {
        lock (SyncLock)
        {
            try
            {
                string dir = GetLogDirectory();
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string logPath = GetLogFilePath();
                RotateIfNeeded(logPath, overwrite);

                var entry = new { timestamp = DateTime.UtcNow.ToString("O"), level, message };
                string jsonLine = JsonSerializer.Serialize(entry) + Environment.NewLine;

                if (overwrite)
                {
                    File.WriteAllText(logPath, jsonLine);
                    return;
                }
                File.AppendAllText(logPath, jsonLine);
            }
            catch
            {
                // Ignore logging I/O errors to avoid crashing background hooks
            }
        }
    }

    private static void RotateIfNeeded(string logPath, bool overwrite)
    {
        if (overwrite || !File.Exists(logPath))
        {
            return;
        }
        var info = new FileInfo(logPath);
        if (info.Length < MaxLogBytes)
        {
            return;
        }
        string backupPath = Path.Combine(Path.GetDirectoryName(logPath)!, "mousekeyb.prev.log");
        File.Move(logPath, backupPath, overwrite: true);
    }
}

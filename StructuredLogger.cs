using System;
using System.IO;
using System.Text.Json;

namespace MouseKeyb;

/// <summary>
/// Writes structured JSON log entries to debug_log.txt for observability.
/// </summary>
public static class StructuredLogger
{
    private static readonly string LogFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug_log.txt");

    /// <summary>
    /// Appends a structured JSON log entry with timestamp, level, and message.
    /// Usage example: StructuredLogger.LogInfo("Application Startup");
    /// </summary>
    public static void LogInfo(string eventMessage, bool overwrite = false)
    {
        WriteJsonEntry("INFO", eventMessage, overwrite);
    }

    /// <summary>
    /// Appends a structured JSON error log entry with timestamp, level, and message.
    /// Usage example: StructuredLogger.LogError("Simulation failed: invalid key");
    /// </summary>
    public static void LogError(string errorMessage)
    {
        WriteJsonEntry("ERROR", errorMessage, false);
    }

    private static void WriteJsonEntry(string level, string message, bool overwrite)
    {
        try
        {
            var entry = new { timestamp = DateTime.UtcNow.ToString("O"), level, message };
            string jsonLine = JsonSerializer.Serialize(entry) + Environment.NewLine;
            if (overwrite)
            {
                File.WriteAllText(LogFilePath, jsonLine);
                return;
            }
            File.AppendAllText(LogFilePath, jsonLine);
        }
        catch
        {
            // Ignore logging I/O errors to avoid crashing background hooks
        }
    }
}

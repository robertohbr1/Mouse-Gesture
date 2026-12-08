using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MouseKeyb;

/// <summary>
/// Extracts and caches WPF ImageSource icons from executable paths.
/// </summary>
public static class AppIconExtractor
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Extracts the associated icon for an executable or command line, returning null if unavailable.
    /// </summary>
    public static ImageSource? GetIcon(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        var (file, _) = CommandLineParser.ParseCommandLine(commandLine);
        if (string.IsNullOrWhiteSpace(file))
        {
            return null;
        }

        return Cache.GetOrAdd(file, ExtractCore);
    }

    private static ImageSource? ExtractCore(string file)
    {
        try
        {
            string? resolved = ResolveExecutablePath(file);
            if (resolved == null || !File.Exists(resolved))
            {
                return null;
            }

            using Icon? icon = Icon.ExtractAssociatedIcon(resolved);
            if (icon == null)
            {
                return null;
            }

            var src = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        catch
        {
            return null;
        }
    }

    private static string? ResolveExecutablePath(string file)
    {
        if (Path.IsPathRooted(file))
        {
            return file;
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv))
        {
            return null;
        }

        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(dir.Trim(), file);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
        return null;
    }
}

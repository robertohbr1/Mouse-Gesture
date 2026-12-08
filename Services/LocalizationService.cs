using System;
using System.Linq;
using System.Windows;

namespace MouseKeyb;

/// <summary>
/// Manages runtime UI language switching via WPF ResourceDictionary merged dictionaries.
/// </summary>
public static class LocalizationService
{
    private const string StringsPathPrefix = "UI/Localization/Strings.";

    public static string CurrentLanguage { get; private set; } = "pt-BR";

    /// <summary>
    /// Applies the requested language ("pt-BR" or "en-US") to Application.Current.Resources.
    /// </summary>
    public static void ApplyLanguage(string? languageCode)
    {
        string normalized = NormalizeLanguage(languageCode);
        CurrentLanguage = normalized;

        var app = System.Windows.Application.Current;
        if (app == null)
        {
            return;
        }

        var uri = new Uri($"pack://application:,,,/MouseKeyb;component/{StringsPathPrefix}{normalized}.xaml", UriKind.Absolute);
        var newDict = new ResourceDictionary { Source = uri };

        var merged = app.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d => d.Source != null && d.Source.OriginalString.Contains(StringsPathPrefix, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            merged.Remove(existing);
        }
        merged.Add(newDict);
    }

    public static string NormalizeLanguage(string? languageCode)
    {
        if (string.Equals(languageCode, "en-US", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(languageCode, "en", StringComparison.OrdinalIgnoreCase))
        {
            return "en-US";
        }
        return "pt-BR";
    }

    /// <summary>
    /// Retrieves a localized string by resource key, falling back to the provided default text.
    /// </summary>
    public static string Get(string key, string fallback = "")
    {
        var app = System.Windows.Application.Current;
        if (app != null && app.TryFindResource(key) is string value)
        {
            return value;
        }
        return string.IsNullOrEmpty(fallback) ? key : fallback;
    }

    /// <summary>
    /// Formats a localized resource string with the specified arguments.
    /// </summary>
    public static string Format(string key, string fallbackFormat, params object[] args)
    {
        string template = Get(key, fallbackFormat);
        return string.Format(template, args);
    }
}

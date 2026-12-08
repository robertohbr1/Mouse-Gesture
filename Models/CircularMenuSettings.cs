using System.Text.Json.Serialization;

namespace MouseKeyb;

/// <summary>
/// Background rendering mode for the circular quick-launch menu.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CircularMenuBackgroundMode
{
    DefaultImage = 0,
    DarkVector = 1,
    CustomImage = 2
}

/// <summary>
/// Appearance and layout configuration for the circular menu.
/// </summary>
public class CircularMenuSettings
{
    public int ButtonsPerPage { get; set; } = 6;
    public CircularMenuBackgroundMode BackgroundMode { get; set; } = CircularMenuBackgroundMode.DefaultImage;
    public string CustomBackgroundPath { get; set; } = string.Empty;
}

using System.Text.Json.Serialization;

namespace MouseKeyb;

/// <summary>
/// Supported action types triggered by a mouse gesture or circular menu button.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActionType
{
    KeyboardShortcut = 0,
    RunProgram = 1,
    OpenUrl = 2,
    PasteText = 3,
    MediaControl = 4,
    Brightness = 5
}

/// <summary>
/// Supported media and volume actions.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MediaAction
{
    VolumeUp = 0,
    VolumeDown = 1,
    VolumeMute = 2,
    PlayPause = 3,
    NextTrack = 4,
    PreviousTrack = 5,
    Stop = 6
}

/// <summary>
/// Supported best-effort screen brightness adjustments.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BrightnessAction
{
    Increase = 0,
    Decrease = 1
}

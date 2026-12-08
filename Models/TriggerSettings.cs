using System.Text.Json.Serialization;

namespace MouseKeyb;

/// <summary>
/// Mouse button used to draw gestures or trigger the circular menu.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MouseTriggerButton
{
    Right = 0,
    Middle = 1,
    XButton1 = 2,
    XButton2 = 3
}

/// <summary>
/// Modifier key required alongside the circular menu mouse button.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TriggerModifier
{
    None = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 3
}

/// <summary>
/// Configuration for mouse gesture triggers, circular menu shortcut, and global pause hotkey.
/// </summary>
public class TriggerSettings
{
    public MouseTriggerButton GestureButton { get; set; } = MouseTriggerButton.Right;
    public TriggerModifier CircularMenuModifier { get; set; } = TriggerModifier.Ctrl;
    public MouseTriggerButton CircularMenuButton { get; set; } = MouseTriggerButton.Right;
    public string TogglePauseHotkey { get; set; } = "Ctrl+Alt+P";
    public bool EnableTogglePauseHotkey { get; set; } = false;
}

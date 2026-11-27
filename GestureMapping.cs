using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace MouseKeyb;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KeyEventType
{
    Press = 0,
    Down = 1,
    Up = 2
}

/// <summary>
/// Model representing a single key capture in a keyboard shortcut.
/// </summary>
public class KeyStroke
{
    public ushort Vk { get; set; }
    public string Name { get; set; } = string.Empty;
    public KeyEventType Type { get; set; } = KeyEventType.Press;
}

/// <summary>
/// Model representing the mapping between a gesture pattern and simulated keys.
/// </summary>
public class GestureMapping : INotifyPropertyChanged
{
    private string _pattern = string.Empty;
    private string _actionName = string.Empty;
    private List<KeyStroke> _keys = new();

    public string Pattern
    {
        get => _pattern;
        set
        {
            string upper = value?.ToUpperInvariant().Trim() ?? string.Empty;
            if (_pattern == upper) return;
            _pattern = upper;
            OnPropertyChanged();
        }
    }

    public string ActionName
    {
        get => _actionName;
        set
        {
            if (_actionName == value) return;
            _actionName = value;
            OnPropertyChanged();
        }
    }

    public List<KeyStroke> Keys
    {
        get => _keys;
        set
        {
            _keys = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(KeysString));
        }
    }

    /// <summary>
    /// Gets or sets the string representation of the key strokes (e.g. &lt;Ctrl&gt;+C or C).
    /// Usage example: mapping.KeysString = "&lt;Ctrl&gt;+C";
    /// </summary>
    [JsonIgnore]
    public string KeysString
    {
        get
        {
            if (Keys == null || Keys.Count == 0) return string.Empty;
            return string.Join("+", Keys.Select(FormatKeyStroke));
        }
        set
        {
            _keys = ParseKeysString(value);
            OnPropertyChanged(nameof(Keys));
        }
    }

    private static string FormatKeyStroke(KeyStroke k)
    {
        string suffix = GetEventSuffix(k.Type);
        return IsModifier(k.Name) ? $"<{k.Name}{suffix}>" : $"{k.Name}{suffix}";
    }

    private static string GetEventSuffix(KeyEventType type)
    {
        if (type == KeyEventType.Down) return " Down";
        if (type == KeyEventType.Up) return " Up";
        return string.Empty;
    }

    private static bool IsModifier(string name)
    {
        return name == "Ctrl" || name == "Alt" || name == "Shift" || name == "Win";
    }

    /// <summary>
    /// Collapses adjacent Down and Up events of the same key into a single Press event.
    /// Usage example: var collapsed = GestureMapping.CollapseEvents(rawEvents);
    /// </summary>
    public static List<KeyStroke> CollapseEvents(List<KeyStroke> rawEvents)
    {
        var collapsed = new List<KeyStroke>();
        for (int i = 0; i < rawEvents.Count; i++)
        {
            if (IsCollapsiblePair(rawEvents, i))
            {
                collapsed.Add(new KeyStroke { Vk = rawEvents[i].Vk, Name = rawEvents[i].Name, Type = KeyEventType.Press });
                i++;
                continue;
            }
            collapsed.Add(rawEvents[i]);
        }
        return collapsed;
    }

    private static bool IsCollapsiblePair(List<KeyStroke> events, int index)
    {
        if (index >= events.Count - 1) return false;
        return events[index].Vk == events[index + 1].Vk &&
               events[index].Type == KeyEventType.Down &&
               events[index + 1].Type == KeyEventType.Up;
    }

    /// <summary>
    /// Parses a formatted shortcut string into a sequence of KeyStrokes.
    /// Usage example: var strokes = GestureMapping.ParseKeysString("&lt;Ctrl&gt;+C");
    /// </summary>
    public static List<KeyStroke> ParseKeysString(string input)
    {
        var result = new List<KeyStroke>();
        if (string.IsNullOrWhiteSpace(input)) return result;

        var activeModifiers = new List<KeyStroke>();
        foreach (var part in input.Split('+'))
        {
            ProcessKeyToken(part, result, activeModifiers);
        }
        ReleaseModifiers(result, activeModifiers);
        return result;
    }

    private static void ProcessKeyToken(string part, List<KeyStroke> result, List<KeyStroke> activeModifiers)
    {
        var (keyName, type) = ExtractKeyAndType(part);
        ushort vk = GetVkFromName(keyName);
        if (vk == 0) return;

        string normalized = NormalizeKeyName(keyName);
        bool isMod = IsModifier(normalized);
        if (isMod && type == KeyEventType.Press)
        {
            var down = new KeyStroke { Vk = vk, Name = normalized, Type = KeyEventType.Down };
            result.Add(down);
            activeModifiers.Add(down);
            return;
        }
        result.Add(new KeyStroke { Vk = vk, Name = normalized, Type = type });
        if (!isMod && type == KeyEventType.Press)
        {
            ReleaseModifiers(result, activeModifiers);
        }
    }

    private static (string KeyName, KeyEventType Type) ExtractKeyAndType(string part)
    {
        string trimmed = part.Trim().Replace("<", "").Replace(">", "");
        if (trimmed.EndsWith(" Down", StringComparison.OrdinalIgnoreCase))
        {
            return (trimmed[..^5].Trim(), KeyEventType.Down);
        }
        if (trimmed.EndsWith(" Up", StringComparison.OrdinalIgnoreCase))
        {
            return (trimmed[..^3].Trim(), KeyEventType.Up);
        }
        return (trimmed, KeyEventType.Press);
    }

    private static void ReleaseModifiers(List<KeyStroke> result, List<KeyStroke> activeModifiers)
    {
        for (int i = activeModifiers.Count - 1; i >= 0; i--)
        {
            var mod = activeModifiers[i];
            result.Add(new KeyStroke { Vk = mod.Vk, Name = mod.Name, Type = KeyEventType.Up });
        }
        activeModifiers.Clear();
    }

    private static readonly Dictionary<string, ushort> NamedVirtualKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CTRL"] = 0xA2, ["CONTROL"] = 0xA2, ["ALT"] = 0xA4, ["SHIFT"] = 0xA0,
        ["WIN"] = 0x5B, ["WINDOWS"] = 0x5B, ["LWIN"] = 0x5B, ["RWIN"] = 0x5B,
        ["ENTER"] = 0x0D, ["RETURN"] = 0x0D, ["TAB"] = 0x09, ["ESC"] = 0x1B, ["ESCAPE"] = 0x1B,
        ["SPACE"] = 0x20, ["ESPAÇO"] = 0x20, ["BACKSPACE"] = 0x08, ["BACK"] = 0x08,
        ["DEL"] = 0x2E, ["DELETE"] = 0x2E, ["INS"] = 0x2D, ["INSERT"] = 0x2D,
        ["HOME"] = 0x24, ["END"] = 0x23, ["PGUP"] = 0x21, ["PAGEUP"] = 0x21,
        ["PGDN"] = 0x22, ["PAGEDOWN"] = 0x22, ["LEFT"] = 0x25, ["ESQUERDA"] = 0x25,
        ["UP"] = 0x26, ["CIMA"] = 0x26, ["RIGHT"] = 0x27, ["DIREITA"] = 0x27, ["DOWN"] = 0x28, ["BAIXO"] = 0x28
    };

    private static ushort GetVkFromName(string name)
    {
        if (string.IsNullOrEmpty(name)) return 0;
        if (NamedVirtualKeys.TryGetValue(name, out ushort mappedVk)) return mappedVk;
        if (TryGetFunctionKeyVk(name, out ushort fVk)) return fVk;
        return GetAlphanumericVk(name);
    }

    private static bool TryGetFunctionKeyVk(string name, out ushort vk)
    {
        vk = 0;
        if (!name.StartsWith("F", StringComparison.OrdinalIgnoreCase) || name.Length <= 1) return false;
        if (!ushort.TryParse(name[1..], out ushort fNum) || fNum < 1 || fNum > 12) return false;
        vk = (ushort)(0x6F + fNum);
        return true;
    }

    private static ushort GetAlphanumericVk(string name)
    {
        if (name.Length != 1) return 0;
        char c = char.ToUpperInvariant(name[0]);
        return (c is (>= 'A' and <= 'Z') or (>= '0' and <= '9')) ? (ushort)c : (ushort)0;
    }

    private static string NormalizeKeyName(string name)
    {
        string upper = name.ToUpperInvariant();
        if (upper is "CTRL" or "CONTROL") return "Ctrl";
        if (upper == "ALT") return "Alt";
        if (upper == "SHIFT") return "Shift";
        if (upper is "WIN" or "WINDOWS") return "Win";
        return name.Length > 1 ? char.ToUpper(name[0]) + name[1..].ToLower() : upper;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

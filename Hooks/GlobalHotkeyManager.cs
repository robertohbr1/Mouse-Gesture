using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace MouseKeyb;

/// <summary>
/// Registers and listens for a global Windows hotkey using a hidden message-only HwndSource.
/// </summary>
public sealed class GlobalHotkeyManager : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const int HotkeyId = 0x4D4B;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;
    private const uint MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private HwndSource? _source;
    private bool _isRegistered;

    public event EventHandler? HotkeyPressed;

    /// <summary>
    /// Registers or updates the global hotkey. Returns false if registration failed or hotkey is invalid.
    /// </summary>
    public bool Register(string hotkeyString, bool enabled)
    {
        Unregister();
        if (!enabled || !TryParseHotkey(hotkeyString, out uint modifiers, out uint vk))
        {
            return false;
        }

        EnsureSource();
        if (_source == null)
        {
            return false;
        }

        _isRegistered = RegisterHotKey(_source.Handle, HotkeyId, modifiers | MOD_NOREPEAT, vk);
        if (!_isRegistered)
        {
            int err = Marshal.GetLastWin32Error();
            StructuredLogger.LogError($"RegisterHotKey failed for '{hotkeyString}' with error {err}.");
        }
        return _isRegistered;
    }

    public void Unregister()
    {
        if (_isRegistered && _source != null)
        {
            UnregisterHotKey(_source.Handle, HotkeyId);
            _isRegistered = false;
        }
    }

    private void EnsureSource()
    {
        if (_source != null)
        {
            return;
        }
        var parameters = new HwndSourceParameters("MouseKeybHotkeySink")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
        }
        return IntPtr.Zero;
    }

    /// <summary>
    /// Parses a hotkey string such as "Ctrl+Alt+P" into Win32 modifier flags and a virtual key code.
    /// </summary>
    public static bool TryParseHotkey(string? hotkeyString, out uint modifiers, out uint vk)
    {
        modifiers = 0;
        vk = 0;
        if (string.IsNullOrWhiteSpace(hotkeyString))
        {
            return false;
        }

        string[] parts = hotkeyString.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string rawPart in parts)
        {
            string token = rawPart.Replace("<", "").Replace(">", "").Trim();
            string upper = token.ToUpperInvariant();
            if (upper is "CTRL" or "CONTROL")
            {
                modifiers |= MOD_CONTROL;
                continue;
            }
            if (upper == "ALT")
            {
                modifiers |= MOD_ALT;
                continue;
            }
            if (upper == "SHIFT")
            {
                modifiers |= MOD_SHIFT;
                continue;
            }
            if (upper is "WIN" or "WINDOWS")
            {
                modifiers |= MOD_WIN;
                continue;
            }

            if (NamedHotkeyVks.TryGetValue(upper, out uint namedVk))
            {
                vk = namedVk;
            }
            else if (upper.StartsWith("F", StringComparison.Ordinal) && uint.TryParse(upper[1..], out uint fNum) && fNum is >= 1 and <= 24)
            {
                vk = 0x6Fu + fNum;
            }
            else if (upper.Length == 1 && upper[0] is (>= 'A' and <= 'Z') or (>= '0' and <= '9'))
            {
                vk = upper[0];
            }
        }

        return vk != 0;
    }

    private static readonly Dictionary<string, uint> NamedHotkeyVks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SPACE"] = 0x20, ["ENTER"] = 0x0D, ["TAB"] = 0x09, ["ESC"] = 0x1B,
        ["PAUSE"] = 0x13, ["HOME"] = 0x24, ["END"] = 0x23,
        ["INS"] = 0x2D, ["INSERT"] = 0x2D, ["DEL"] = 0x2E, ["DELETE"] = 0x2E,
        ["PGUP"] = 0x21, ["PGDN"] = 0x22
    };

    public void Dispose()
    {
        Unregister();
        if (_source != null)
        {
            _source.RemoveHook(WndProc);
            _source.Dispose();
            _source = null;
        }
    }
}

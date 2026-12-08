using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MouseKeyb;

/// <summary>
/// Native structures and P/Invoke wrappers for Windows input simulation.
/// </summary>
public static class NativeInput
{
    public const uint INPUT_KEYBOARD = 1;
    public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    public const uint KEYEVENTF_KEYUP = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)]
        public KEYBDINPUT ki;
        [FieldOffset(0)]
        public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint uCode, uint uMapType);
}

/// <summary>
/// Abstraction over Win32 SendInput and MapVirtualKey for testability.
/// </summary>
public interface INativeInput
{
    uint SendInput(uint nInputs, NativeInput.INPUT[] pInputs, int cbSize);
    uint MapVirtualKey(uint uCode, uint uMapType);
}

/// <summary>
/// Default Win32 implementation of INativeInput.
/// </summary>
public sealed class Win32NativeInput : INativeInput
{
    public uint SendInput(uint nInputs, NativeInput.INPUT[] pInputs, int cbSize)
        => NativeInput.SendInput(nInputs, pInputs, cbSize);

    public uint MapVirtualKey(uint uCode, uint uMapType)
        => NativeInput.MapVirtualKey(uCode, uMapType);
}

/// <summary>
/// Simulates global keyboard inputs and timed macros in Windows using SendInput API.
/// </summary>
public class KeyboardSimulator
{
    private readonly INativeInput _nativeInput;

    public KeyboardSimulator(INativeInput? nativeInput = null)
    {
        _nativeInput = nativeInput ?? new Win32NativeInput();
    }

    /// <summary>
    /// Simulates a keyboard sequence by pressing all keys in order, then releasing them in reverse order.
    /// </summary>
    public void SimulateKeys(ushort[] virtualKeys)
    {
        if (virtualKeys == null || virtualKeys.Length == 0)
        {
            return;
        }

        var strokes = new List<KeyStroke>(virtualKeys.Length * 2);
        for (int i = 0; i < virtualKeys.Length; i++)
        {
            strokes.Add(new KeyStroke { Vk = virtualKeys[i], Type = KeyEventType.Down });
        }
        for (int i = virtualKeys.Length - 1; i >= 0; i--)
        {
            strokes.Add(new KeyStroke { Vk = virtualKeys[i], Type = KeyEventType.Up });
        }

        SimulateKeys(strokes);
    }

    /// <summary>
    /// Simulates a sequence of KeyStrokes containing Down, Up, Press, and synchronous Delay steps.
    /// </summary>
    public void SimulateKeys(List<KeyStroke> keyStrokes)
    {
        if (keyStrokes == null || keyStrokes.Count == 0)
        {
            return;
        }

        var heldModifiers = new HashSet<ushort>();
        var releasedInBatch = new List<ushort>();
        var pendingBatch = new List<NativeInput.INPUT>();
        bool failed = false;

        try
        {
            foreach (var stroke in keyStrokes)
            {
                if (stroke.DelayMs > 0)
                {
                    FlushBatch(pendingBatch, heldModifiers, releasedInBatch);
                    Thread.Sleep(stroke.DelayMs);
                    continue;
                }
                AppendStrokeInputs(stroke, pendingBatch, heldModifiers, releasedInBatch);
            }
            FlushBatch(pendingBatch, heldModifiers, releasedInBatch);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            if (failed && heldModifiers.Count > 0)
            {
                ReleaseHeldModifiersBestEffort(heldModifiers);
            }
        }
    }

    /// <summary>
    /// Asynchronously simulates a sequence of KeyStrokes, honoring DelayMs steps without blocking the calling thread.
    /// </summary>
    public async Task SimulateKeysAsync(List<KeyStroke> keyStrokes, CancellationToken cancellationToken = default)
    {
        if (keyStrokes == null || keyStrokes.Count == 0)
        {
            return;
        }

        var heldModifiers = new HashSet<ushort>();
        var releasedInBatch = new List<ushort>();
        var pendingBatch = new List<NativeInput.INPUT>();
        bool failed = false;

        try
        {
            foreach (var stroke in keyStrokes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (stroke.DelayMs > 0)
                {
                    FlushBatch(pendingBatch, heldModifiers, releasedInBatch);
                    await Task.Delay(stroke.DelayMs, cancellationToken);
                    continue;
                }
                AppendStrokeInputs(stroke, pendingBatch, heldModifiers, releasedInBatch);
            }
            FlushBatch(pendingBatch, heldModifiers, releasedInBatch);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            if (failed && heldModifiers.Count > 0)
            {
                ReleaseHeldModifiersBestEffort(heldModifiers);
            }
        }
    }

    private void AppendStrokeInputs(
        KeyStroke stroke,
        List<NativeInput.INPUT> batch,
        HashSet<ushort> heldModifiers,
        List<ushort> releasedInBatch)
    {
        if (stroke.Vk == 0)
        {
            return;
        }

        if (stroke.Type == KeyEventType.Press)
        {
            batch.Add(CreateInput(stroke.Vk, 0));
            batch.Add(CreateInput(stroke.Vk, NativeInput.KEYEVENTF_KEYUP));
            return;
        }

        if (stroke.Type == KeyEventType.Down)
        {
            batch.Add(CreateInput(stroke.Vk, 0));
            if (IsModifierVk(stroke.Vk))
            {
                heldModifiers.Add(stroke.Vk);
            }
            return;
        }

        if (stroke.Type == KeyEventType.Up)
        {
            batch.Add(CreateInput(stroke.Vk, NativeInput.KEYEVENTF_KEYUP));
            if (IsModifierVk(stroke.Vk))
            {
                releasedInBatch.Add(stroke.Vk);
            }
        }
    }

    private void FlushBatch(List<NativeInput.INPUT> batch, HashSet<ushort> heldModifiers, List<ushort> releasedInBatch)
    {
        if (batch.Count == 0)
        {
            releasedInBatch.Clear();
            return;
        }
        var array = batch.ToArray();
        batch.Clear();
        SendNativeInputs(array);
        foreach (ushort vk in releasedInBatch)
        {
            heldModifiers.Remove(vk);
        }
        releasedInBatch.Clear();
    }

    private void ReleaseHeldModifiersBestEffort(HashSet<ushort> heldModifiers)
    {
        try
        {
            var releaseInputs = new List<NativeInput.INPUT>(heldModifiers.Count);
            foreach (ushort vk in heldModifiers)
            {
                releaseInputs.Add(CreateInput(vk, NativeInput.KEYEVENTF_KEYUP));
            }
            int size = Marshal.SizeOf<NativeInput.INPUT>();
            _nativeInput.SendInput((uint)releaseInputs.Count, releaseInputs.ToArray(), size);
        }
        catch
        {
            // Swallow cleanup errors to preserve original exception
        }
    }

    internal static bool IsModifierVk(ushort vk)
    {
        return vk is (>= 0x10 and <= 0x12) or (>= 0xA0 and <= 0xA5) or 0x5B or 0x5C;
    }

    internal static bool IsExtendedKey(ushort vk)
    {
        return (vk >= 0x21 && vk <= 0x28) || // PageUp..Down
               vk == 0x2C ||                 // PrintScreen
               (vk >= 0x2D && vk <= 0x2E) || // Insert, Delete
               (vk >= 0x5B && vk <= 0x5D) || // LWin, RWin, Apps
               vk == 0x6F ||                 // Divide (Numpad /)
               vk == 0x90 ||                 // NumLock
               vk == 0xA3 || vk == 0xA5 ||   // RControl, RMenu (Right Alt)
               (vk >= 0xA6 && vk <= 0xB7);   // Browser & Media keys
    }

    private NativeInput.INPUT CreateInput(ushort virtualKey, uint flags)
    {
        ushort scanCode = (ushort)_nativeInput.MapVirtualKey(virtualKey, 0);
        uint finalFlags = IsExtendedKey(virtualKey) ? (flags | NativeInput.KEYEVENTF_EXTENDEDKEY) : flags;
        return new NativeInput.INPUT
        {
            type = NativeInput.INPUT_KEYBOARD,
            U = new NativeInput.InputUnion
            {
                ki = new NativeInput.KEYBDINPUT { wVk = virtualKey, wScan = scanCode, dwFlags = finalFlags }
            }
        };
    }

    private void SendNativeInputs(NativeInput.INPUT[] inputs)
    {
        int size = Marshal.SizeOf<NativeInput.INPUT>();
        uint sent = _nativeInput.SendInput((uint)inputs.Length, inputs, size);
        if (sent != inputs.Length)
        {
            throw new InvalidOperationException($"Input simulation failed. Expected {inputs.Length} inputs, sent {sent}.");
        }
    }
}

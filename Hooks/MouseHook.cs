using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MouseKeyb;

/// <summary>
/// Represents a 2D coordinate point using integers.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct POINT
{
    public int x;
    public int y;
}

/// <summary>
/// Installs and manages a low-level global mouse hook in Windows.
/// </summary>
public class MouseHook
{
    private const int WH_MOUSE_LL = 14;
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_MBUTTONUP = 0x0208;
    private const int WM_XBUTTONDOWN = 0x020B;
    private const int WM_XBUTTONUP = 0x020C;

    private const uint INPUT_MOUSE = 0;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    private const uint MOUSEEVENTF_XDOWN = 0x0080;
    private const uint MOUSEEVENTF_XUP = 0x0100;

    private const double DragThresholdSquared = 15.0 * 15.0;
    private const double MinPointStepSquared = 5.0 * 5.0;

    internal static readonly UIntPtr SyntheticEventTag = new(0x4D4B5942); // "MKYB"

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    private LowLevelMouseProc? _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private bool _isTracking;
    private bool _isGestureActive;
    private bool _isCircularMenuClickActive;
    private long _trackingStartTick;
    private POINT _startPoint;
    private readonly List<POINT> _points = new();

    /// <summary>
    /// Mouse button used to initiate gesture drawing.
    /// </summary>
    public MouseTriggerButton TriggerButton { get; set; } = MouseTriggerButton.Right;

    /// <summary>
    /// Modifier key required to open the circular menu.
    /// </summary>
    public TriggerModifier CircularMenuModifier { get; set; } = TriggerModifier.Ctrl;

    /// <summary>
    /// Mouse button used with CircularMenuModifier to open the circular menu.
    /// </summary>
    public MouseTriggerButton CircularMenuButton { get; set; } = MouseTriggerButton.Right;

    /// <summary>
    /// Optional predicate evaluated on button-down to skip gesture interception (e.g., paused, excluded process, fullscreen).
    /// </summary>
    public Func<bool>? ShouldInterceptGesture { get; set; }

    /// <summary>
    /// Function to check if control key is pressed. Overridable for testing.
    /// </summary>
    public Func<bool> IsCtrlKeyPressed { get; set; } = () => IsVirtualKeyDown(0x11);

    /// <summary>
    /// Function to check if alt key is pressed. Overridable for testing.
    /// </summary>
    public Func<bool> IsAltKeyPressed { get; set; } = () => IsVirtualKeyDown(0x12);

    /// <summary>
    /// Function to check if shift key is pressed. Overridable for testing.
    /// </summary>
    public Func<bool> IsShiftKeyPressed { get; set; } = () => IsVirtualKeyDown(0x10);

    /// <summary>
    /// Action to open the circular menu. Overridable for testing.
    /// </summary>
    public Action OpenCircularMenuAction { get; set; } = DefaultOpenCircularMenu;

    internal Func<long> GetTickCount { get; set; } = () => Environment.TickCount64;
    internal int WatchdogTimeoutMs { get; set; } = 15_000;
    internal Action<MouseTriggerButton>? SendSyntheticClickAction { get; set; }

    public event EventHandler<POINT>? RightButtonDown;
    public event EventHandler<POINT>? GestureMove;
    public event EventHandler<List<POINT>>? GestureComplete;
    public event EventHandler<POINT>? RightButtonUp;

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll", CharSet = CharSet.Auto, ExactSpelling = true)]
    private static extern short GetKeyState(int keyCode);

    /// <summary>
    /// Starts the global mouse hook.
    /// </summary>
    public void Start()
    {
        if (_hookId != IntPtr.Zero)
        {
            return;
        }
        _proc = HookCallback;
        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        var hMod = GetModuleHandle(module?.ModuleName);
        _hookId = SetWindowsHookEx(WH_MOUSE_LL, _proc, hMod, 0);
        if (_hookId == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"SetWindowsHookEx (WH_MOUSE_LL={WH_MOUSE_LL}) failed with error code: {err}. Expected non-zero hook handle.");
        }
    }

    /// <summary>
    /// Stops the global mouse hook without throwing during shutdown.
    /// </summary>
    public void Stop()
    {
        ResetTrackingState();
        if (_hookId == IntPtr.Zero)
        {
            return;
        }
        IntPtr previousId = _hookId;
        bool result = UnhookWindowsHookEx(_hookId);
        _hookId = IntPtr.Zero;
        _proc = null;
        if (!result)
        {
            int err = Marshal.GetLastWin32Error();
            StructuredLogger.LogError($"UnhookWindowsHookEx failed for handle {previousId} (Win32 error {err}).");
        }
    }

    /// <summary>
    /// Resets any active tracking or suppression flags.
    /// </summary>
    public void ResetTrackingState()
    {
        _isTracking = false;
        _isGestureActive = false;
        _isCircularMenuClickActive = false;
        _points.Clear();
    }

    private unsafe IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && lParam != IntPtr.Zero)
        {
            var hookStruct = *(MSLLHOOKSTRUCT*)lParam;
            if (HandleMouseEvent((int)wParam, hookStruct.pt, hookStruct.mouseData, hookStruct.dwExtraInfo))
            {
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    internal bool HandleMouseEvent(int message, POINT pt)
    {
        return HandleMouseEvent(message, pt, 0, UIntPtr.Zero);
    }

    internal bool HandleMouseEvent(int message, POINT pt, uint mouseData, UIntPtr dwExtraInfo)
    {
        if (dwExtraInfo == SyntheticEventTag)
        {
            return false;
        }

        EnforceWatchdog();

        if (message == WM_MOUSEMOVE)
        {
            return _isTracking && HandleMouseMove(pt);
        }

        if (TryGetButtonDown(message, mouseData, out MouseTriggerButton downButton))
        {
            return ProcessButtonDown(downButton, pt);
        }

        if (TryGetButtonUp(message, mouseData, out MouseTriggerButton upButton))
        {
            return ProcessButtonUp(upButton, pt);
        }

        return false;
    }

    private void EnforceWatchdog()
    {
        if (_isTracking && GetTickCount() - _trackingStartTick > WatchdogTimeoutMs)
        {
            StructuredLogger.LogInfo("MouseHook watchdog reset stale gesture tracking state.");
            ResetTrackingState();
        }
    }

    private bool ProcessButtonDown(MouseTriggerButton button, POINT pt)
    {
        if (button == CircularMenuButton && IsCircularMenuModifierPressed())
        {
            _isCircularMenuClickActive = true;
            OpenCircularMenuAction();
            return true;
        }

        if (button != TriggerButton)
        {
            return false;
        }

        if (ShouldInterceptGesture != null && !ShouldInterceptGesture())
        {
            return false;
        }

        return StartGestureTracking(pt);
    }

    private bool ProcessButtonUp(MouseTriggerButton button, POINT pt)
    {
        if (_isCircularMenuClickActive && button == CircularMenuButton)
        {
            _isCircularMenuClickActive = false;
            return true;
        }

        if (_isTracking && button == TriggerButton)
        {
            return FinishGestureTracking(pt);
        }

        return false;
    }

    private bool StartGestureTracking(POINT pt)
    {
        _isTracking = true;
        _isGestureActive = false;
        _trackingStartTick = GetTickCount();
        _startPoint = pt;
        _points.Clear();
        _points.Add(pt);
        RightButtonDown?.Invoke(this, pt);
        return true;
    }

    private bool HandleMouseMove(POINT pt)
    {
        if (_points.Count > 0 && GetDistanceSquared(pt, _points[^1]) < MinPointStepSquared)
        {
            return false;
        }
        _points.Add(pt);
        if (!_isGestureActive && GetDistanceSquared(pt, _startPoint) > DragThresholdSquared)
        {
            _isGestureActive = true;
        }
        if (_isGestureActive)
        {
            GestureMove?.Invoke(this, pt);
        }
        return false; // Let the cursor move freely
    }

    private bool FinishGestureTracking(POINT pt)
    {
        _isTracking = false;
        RightButtonUp?.Invoke(this, pt);
        if (_isGestureActive)
        {
            _isGestureActive = false;
            GestureComplete?.Invoke(this, new List<POINT>(_points));
            return true;
        }
        TriggerSyntheticClick(TriggerButton);
        return true;
    }

    private void TriggerSyntheticClick(MouseTriggerButton button)
    {
        if (SendSyntheticClickAction != null)
        {
            SendSyntheticClickAction(button);
            return;
        }

        var (downFlag, upFlag, data) = GetMouseFlags(button);
        var inputs = new[]
        {
            new INPUT
            {
                type = INPUT_MOUSE,
                mi = new MOUSEINPUT { dwFlags = downFlag, mouseData = data, dwExtraInfo = SyntheticEventTag }
            },
            new INPUT
            {
                type = INPUT_MOUSE,
                mi = new MOUSEINPUT { dwFlags = upFlag, mouseData = data, dwExtraInfo = SyntheticEventTag }
            }
        };

        uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        if (sent != inputs.Length)
        {
            StructuredLogger.LogError($"Synthetic mouse SendInput sent {sent}/{inputs.Length} events for {button}.");
        }
    }

    private static (uint DownFlag, uint UpFlag, uint MouseData) GetMouseFlags(MouseTriggerButton button)
    {
        return button switch
        {
            MouseTriggerButton.Middle => (MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP, 0),
            MouseTriggerButton.XButton1 => (MOUSEEVENTF_XDOWN, MOUSEEVENTF_XUP, 1),
            MouseTriggerButton.XButton2 => (MOUSEEVENTF_XDOWN, MOUSEEVENTF_XUP, 2),
            _ => (MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP, 0)
        };
    }

    private static bool TryGetButtonDown(int message, uint mouseData, out MouseTriggerButton button)
    {
        if (message == WM_RBUTTONDOWN)
        {
            button = MouseTriggerButton.Right;
            return true;
        }
        if (message == WM_MBUTTONDOWN)
        {
            button = MouseTriggerButton.Middle;
            return true;
        }
        if (message == WM_XBUTTONDOWN)
        {
            uint xButton = (mouseData >> 16) & 0xFFFF;
            if (xButton == 1 || xButton == 2)
            {
                button = xButton == 1 ? MouseTriggerButton.XButton1 : MouseTriggerButton.XButton2;
                return true;
            }
        }
        button = default;
        return false;
    }

    private static bool TryGetButtonUp(int message, uint mouseData, out MouseTriggerButton button)
    {
        if (message == WM_RBUTTONUP)
        {
            button = MouseTriggerButton.Right;
            return true;
        }
        if (message == WM_MBUTTONUP)
        {
            button = MouseTriggerButton.Middle;
            return true;
        }
        if (message == WM_XBUTTONUP)
        {
            uint xButton = (mouseData >> 16) & 0xFFFF;
            if (xButton == 1 || xButton == 2)
            {
                button = xButton == 1 ? MouseTriggerButton.XButton1 : MouseTriggerButton.XButton2;
                return true;
            }
        }
        button = default;
        return false;
    }

    private bool IsCircularMenuModifierPressed()
    {
        return CircularMenuModifier switch
        {
            TriggerModifier.None => true,
            TriggerModifier.Ctrl => IsCtrlKeyPressed(),
            TriggerModifier.Alt => IsAltKeyPressed(),
            TriggerModifier.Shift => IsShiftKeyPressed(),
            _ => false
        };
    }

    private static double GetDistanceSquared(POINT p1, POINT p2)
    {
        double dx = p1.x - p2.x;
        double dy = p1.y - p2.y;
        return dx * dx + dy * dy;
    }

    private static bool IsVirtualKeyDown(int keyCode)
    {
        return (GetKeyState(keyCode) & 0x8000) != 0;
    }

    private static void DefaultOpenCircularMenu()
    {
    }
}

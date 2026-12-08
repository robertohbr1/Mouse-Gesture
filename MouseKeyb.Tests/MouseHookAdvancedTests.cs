using System;
using System.Collections.Generic;
using Xunit;

namespace MouseKeyb.Tests;

/// <summary>
/// Unit tests for enhanced MouseHook features: configurable buttons, synthetic event tagging, watchdog, and interception filter.
/// </summary>
public class MouseHookAdvancedTests
{
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_MBUTTONUP = 0x0208;
    private const int WM_XBUTTONDOWN = 0x020B;
    private const int WM_XBUTTONUP = 0x020C;

    [Fact]
    public void HandleMouseEvent_WhenSyntheticTagPresent_ShouldPassThroughWithoutIntercepting()
    {
        var hook = new MouseHook();
        bool downFired = false;
        hook.RightButtonDown += (_, _) => downFired = true;

        bool suppressed = hook.HandleMouseEvent(WM_RBUTTONDOWN, new POINT { x = 10, y = 10 }, 0, MouseHook.SyntheticEventTag);

        Assert.False(suppressed);
        Assert.False(downFired);
    }

    [Fact]
    public void HandleMouseEvent_MiddleButtonTrigger_ShouldRecognizeGestureAndClickSynthetically()
    {
        var hook = new MouseHook
        {
            TriggerButton = MouseTriggerButton.Middle
        };

        MouseTriggerButton? syntheticButton = null;
        hook.SendSyntheticClickAction = btn => syntheticButton = btn;

        List<POINT>? completedPoints = null;
        hook.GestureComplete += (_, pts) => completedPoints = pts;

        // Short click -> synthetic middle click
        Assert.True(hook.HandleMouseEvent(WM_MBUTTONDOWN, new POINT { x = 50, y = 50 }, 0, UIntPtr.Zero));
        Assert.True(hook.HandleMouseEvent(WM_MBUTTONUP, new POINT { x = 50, y = 50 }, 0, UIntPtr.Zero));
        Assert.Equal(MouseTriggerButton.Middle, syntheticButton);
        Assert.Null(completedPoints);

        // Drag -> completes gesture
        syntheticButton = null;
        Assert.True(hook.HandleMouseEvent(WM_MBUTTONDOWN, new POINT { x = 50, y = 50 }, 0, UIntPtr.Zero));
        hook.HandleMouseEvent(WM_MOUSEMOVE, new POINT { x = 50, y = 100 }, 0, UIntPtr.Zero);
        Assert.True(hook.HandleMouseEvent(WM_MBUTTONUP, new POINT { x = 50, y = 100 }, 0, UIntPtr.Zero));
        Assert.NotNull(completedPoints);
        Assert.Null(syntheticButton);
    }

    [Fact]
    public void HandleMouseEvent_XButton1CircularMenu_ShouldTriggerWithoutModifierWhenConfiguredNone()
    {
        var hook = new MouseHook
        {
            CircularMenuButton = MouseTriggerButton.XButton1,
            CircularMenuModifier = TriggerModifier.None
        };
        bool menuOpened = false;
        hook.OpenCircularMenuAction = () => menuOpened = true;

        uint xButton1Data = 1u << 16;
        Assert.True(hook.HandleMouseEvent(WM_XBUTTONDOWN, new POINT { x = 10, y = 10 }, xButton1Data, UIntPtr.Zero));
        Assert.True(hook.HandleMouseEvent(WM_XBUTTONUP, new POINT { x = 10, y = 10 }, xButton1Data, UIntPtr.Zero));
        Assert.True(menuOpened);
    }

    [Fact]
    public void HandleMouseEvent_WhenShouldInterceptReturnsFalse_ShouldNotSuppressDown()
    {
        var hook = new MouseHook
        {
            ShouldInterceptGesture = () => false,
            IsCtrlKeyPressed = () => false
        };

        bool suppressed = hook.HandleMouseEvent(WM_RBUTTONDOWN, new POINT { x = 20, y = 20 });

        Assert.False(suppressed);
    }

    [Fact]
    public void HandleMouseEvent_WatchdogTimeout_ShouldResetStaleTrackingState()
    {
        long now = 1000;
        var hook = new MouseHook
        {
            IsCtrlKeyPressed = () => false,
            GetTickCount = () => now,
            WatchdogTimeoutMs = 5000
        };

        Assert.True(hook.HandleMouseEvent(WM_RBUTTONDOWN, new POINT { x = 0, y = 0 }));

        now = 7000; // Exceeded 5000 ms watchdog
        bool upSuppressed = hook.HandleMouseEvent(WM_RBUTTONUP, new POINT { x = 0, y = 0 });

        Assert.False(upSuppressed);
    }
}

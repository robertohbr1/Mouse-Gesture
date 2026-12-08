using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Xunit;

namespace MouseKeyb.Tests;

/// <summary>
/// Unit tests for ActionExecutor across all supported ActionTypes with injected dependencies.
/// </summary>
public class ActionExecutorTests
{
    private sealed class RecordingNativeInput : INativeInput
    {
        public List<ushort> KeyDownVks { get; } = new();
        public uint SendInput(uint nInputs, NativeInput.INPUT[] pInputs, int cbSize)
        {
            foreach (var input in pInputs)
            {
                if ((input.U.ki.dwFlags & NativeInput.KEYEVENTF_KEYUP) == 0)
                {
                    KeyDownVks.Add(input.U.ki.wVk);
                }
            }
            return nInputs;
        }

        public uint MapVirtualKey(uint uCode, uint uMapType) => uCode;
    }

    [Fact]
    public async Task ExecuteAsync_RunProgram_ShouldSplitFileAndArguments()
    {
        ProcessStartInfo? captured = null;
        var executor = new ActionExecutor(
            new KeyboardSimulator(new RecordingNativeInput()),
            psi => captured = psi,
            _ => { },
            _ => { });

        await executor.ExecuteAsync(new GestureMapping
        {
            ActionType = ActionType.RunProgram,
            ActionPayload = "\"C:\\Tools\\app.exe\" --flag"
        });

        Assert.NotNull(captured);
        Assert.Equal("C:\\Tools\\app.exe", captured!.FileName);
        Assert.Equal("--flag", captured.Arguments);
    }

    [Fact]
    public async Task ExecuteAsync_OpenUrl_ShouldNormalizeAndStartBrowser()
    {
        ProcessStartInfo? captured = null;
        var executor = new ActionExecutor(
            new KeyboardSimulator(new RecordingNativeInput()),
            psi => captured = psi,
            _ => { },
            _ => { });

        await executor.ExecuteAsync(new GestureMapping
        {
            ActionType = ActionType.OpenUrl,
            ActionPayload = "github.com"
        });

        Assert.NotNull(captured);
        Assert.Equal("https://github.com/", captured!.FileName);
    }

    [Fact]
    public async Task ExecuteAsync_PasteText_ShouldInvokePasteDelegate()
    {
        string? pasted = null;
        var executor = new ActionExecutor(
            new KeyboardSimulator(new RecordingNativeInput()),
            _ => { },
            text => pasted = text,
            _ => { });

        await executor.ExecuteAsync(new GestureMapping
        {
            ActionType = ActionType.PasteText,
            ActionPayload = "Olá mundo"
        });

        Assert.Equal("Olá mundo", pasted);
    }

    [Fact]
    public async Task ExecuteAsync_MediaAndBrightness_ShouldDispatchExpectedCommands()
    {
        var fakeInput = new RecordingNativeInput();
        int brightnessDelta = 0;
        var executor = new ActionExecutor(
            new KeyboardSimulator(fakeInput),
            _ => { },
            _ => { },
            delta => brightnessDelta = delta);

        await executor.ExecuteAsync(new GestureMapping
        {
            ActionType = ActionType.MediaControl,
            ActionPayload = "VolumeUp"
        });
        await executor.ExecuteAsync(new GestureMapping
        {
            ActionType = ActionType.Brightness,
            ActionPayload = "Decrease"
        });

        Assert.Contains((ushort)0xAF, fakeInput.KeyDownVks);
        Assert.Equal(-10, brightnessDelta);
    }
}

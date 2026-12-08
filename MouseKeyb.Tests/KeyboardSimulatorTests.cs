using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MouseKeyb.Tests;

/// <summary>
/// Unit tests for KeyboardSimulator using an injected INativeInput fake.
/// </summary>
public class KeyboardSimulatorTests
{
    private sealed class FakeNativeInput : INativeInput
    {
        public List<NativeInput.INPUT> SentInputs { get; } = new();
        public int FailOnCallNumber { get; set; } = -1;
        public int CallCount { get; private set; }

        public uint SendInput(uint nInputs, NativeInput.INPUT[] pInputs, int cbSize)
        {
            CallCount++;
            if (CallCount == FailOnCallNumber)
            {
                return 0;
            }
            SentInputs.AddRange(pInputs);
            return nInputs;
        }

        public uint MapVirtualKey(uint uCode, uint uMapType) => uCode;
    }

    [Fact]
    public void SimulateKeys_UshortArray_ShouldPressInOrderAndReleaseInReverseOrder()
    {
        var fake = new FakeNativeInput();
        var sim = new KeyboardSimulator(fake);

        sim.SimulateKeys(new ushort[] { 0xA2, 0x43 }); // LCtrl + C

        Assert.Equal(4, fake.SentInputs.Count);
        Assert.Equal(0xA2, fake.SentInputs[0].U.ki.wVk);
        Assert.Equal(0u, fake.SentInputs[0].U.ki.dwFlags & NativeInput.KEYEVENTF_KEYUP);

        Assert.Equal(0x43, fake.SentInputs[1].U.ki.wVk);
        Assert.Equal(0u, fake.SentInputs[1].U.ki.dwFlags & NativeInput.KEYEVENTF_KEYUP);

        Assert.Equal(0x43, fake.SentInputs[2].U.ki.wVk);
        Assert.Equal(NativeInput.KEYEVENTF_KEYUP, fake.SentInputs[2].U.ki.dwFlags & NativeInput.KEYEVENTF_KEYUP);

        Assert.Equal(0xA2, fake.SentInputs[3].U.ki.wVk);
        Assert.Equal(NativeInput.KEYEVENTF_KEYUP, fake.SentInputs[3].U.ki.dwFlags & NativeInput.KEYEVENTF_KEYUP);
    }

    [Fact]
    public void SimulateKeys_ExtendedKeys_ShouldSetExtendedKeyFlag()
    {
        var fake = new FakeNativeInput();
        var sim = new KeyboardSimulator(fake);

        sim.SimulateKeys(new List<KeyStroke>
        {
            new() { Vk = 0x5C, Name = "Win", Type = KeyEventType.Press },       // RWin
            new() { Vk = 0xAF, Name = "VolumeUp", Type = KeyEventType.Press }   // Media VolumeUp
        });

        Assert.All(fake.SentInputs, input =>
        {
            Assert.True((input.U.ki.dwFlags & NativeInput.KEYEVENTF_EXTENDEDKEY) != 0);
        });
    }

    [Fact]
    public void SimulateKeys_WhenBatchFailsMidSequence_ShouldReleaseHeldModifiersInFinally()
    {
        var fake = new FakeNativeInput { FailOnCallNumber = 2 };
        var sim = new KeyboardSimulator(fake);

        var strokes = new List<KeyStroke>
        {
            new() { Vk = 0xA2, Name = "Ctrl", Type = KeyEventType.Down },
            new() { Vk = 0x00, Name = "Delay", DelayMs = 1 },
            new() { Vk = 0x43, Name = "C", Type = KeyEventType.Press },
            new() { Vk = 0xA2, Name = "Ctrl", Type = KeyEventType.Up }
        };

        Assert.Throws<InvalidOperationException>(() => sim.SimulateKeys(strokes));

        // Call 1 sent Ctrl Down; Call 2 failed; Call 3 (finally) released Ctrl Up
        Assert.Equal(3, fake.CallCount);
        var lastInput = fake.SentInputs.Last();
        Assert.Equal((ushort)0xA2, lastInput.U.ki.wVk);
        Assert.True((lastInput.U.ki.dwFlags & NativeInput.KEYEVENTF_KEYUP) != 0);
    }
}

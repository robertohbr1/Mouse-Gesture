using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MouseKeyb;

/// <summary>
/// Executes gesture and circular-menu actions across all supported ActionTypes.
/// </summary>
public class ActionExecutor
{
    private readonly KeyboardSimulator _keyboardSimulator;
    private readonly Action<ProcessStartInfo> _processStarter;
    private readonly Action<string> _pasteTextAction;
    private readonly Action<int> _brightnessAdjuster;

    public ActionExecutor(
        KeyboardSimulator? keyboardSimulator = null,
        Action<ProcessStartInfo>? processStarter = null,
        Action<string>? pasteTextAction = null,
        Action<int>? brightnessAdjuster = null)
    {
        _keyboardSimulator = keyboardSimulator ?? new KeyboardSimulator();
        _processStarter = processStarter ?? DefaultStartProcess;
        _pasteTextAction = pasteTextAction ?? DefaultPasteText;
        _brightnessAdjuster = brightnessAdjuster ?? BrightnessService.Adjust;
    }

    /// <summary>
    /// Executes a GestureMapping asynchronously.
    /// </summary>
    public Task ExecuteAsync(GestureMapping mapping)
    {
        if (mapping == null) return Task.CompletedTask;
        return ExecuteCoreAsync(mapping.ActionType, mapping.ActionPayload, mapping.Keys);
    }

    /// <summary>
    /// Executes a CircularButtonConfig asynchronously.
    /// </summary>
    public Task ExecuteAsync(CircularButtonConfig button)
    {
        if (button == null) return Task.CompletedTask;
        return ExecuteCoreAsync(button.ActionType, button.GetEffectivePayload(), button.Keys);
    }

    private async Task ExecuteCoreAsync(ActionType actionType, string payload, List<KeyStroke>? keys)
    {
        switch (actionType)
        {
            case ActionType.KeyboardShortcut:
                if (keys != null && keys.Count > 0)
                {
                    await _keyboardSimulator.SimulateKeysAsync(keys);
                }
                break;

            case ActionType.RunProgram:
                LaunchProgram(payload);
                break;

            case ActionType.OpenUrl:
                OpenUrl(payload);
                break;

            case ActionType.PasteText:
                if (!string.IsNullOrEmpty(payload))
                {
                    _pasteTextAction(payload);
                }
                break;

            case ActionType.MediaControl:
                ExecuteMediaAction(payload);
                break;

            case ActionType.Brightness:
                ExecuteBrightnessAction(payload);
                break;
        }
    }

    private void LaunchProgram(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return;
        }

        var (file, args) = CommandLineParser.ParseCommandLine(commandLine);
        if (string.IsNullOrWhiteSpace(file))
        {
            return;
        }

        try
        {
            _processStarter(new ProcessStartInfo(file) { Arguments = args, UseShellExecute = true });
        }
        catch when (file.EndsWith("notepad++.exe", StringComparison.OrdinalIgnoreCase))
        {
            _processStarter(new ProcessStartInfo("notepad.exe") { Arguments = args, UseShellExecute = true });
        }
    }

    private void OpenUrl(string rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return;
        }
        string trimmed = rawUrl.Trim();
        if (!trimmed.Contains("://", StringComparison.Ordinal) && !trimmed.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "https://" + trimmed;
        }
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeMailto))
        {
            throw new InvalidOperationException($"Invalid or unsupported URL: '{rawUrl}'.");
        }
        _processStarter(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    private void ExecuteMediaAction(string payload)
    {
        if (!Enum.TryParse<MediaAction>(payload?.Trim(), ignoreCase: true, out var mediaAction))
        {
            mediaAction = MediaAction.PlayPause;
        }

        ushort vk = mediaAction switch
        {
            MediaAction.VolumeUp => 0xAF,
            MediaAction.VolumeDown => 0xAE,
            MediaAction.VolumeMute => 0xAD,
            MediaAction.NextTrack => 0xB0,
            MediaAction.PreviousTrack => 0xB1,
            MediaAction.Stop => 0xB2,
            _ => 0xB3 // PlayPause
        };

        _keyboardSimulator.SimulateKeys(new List<KeyStroke>
        {
            new() { Vk = vk, Name = mediaAction.ToString(), Type = KeyEventType.Press }
        });
    }

    private void ExecuteBrightnessAction(string payload)
    {
        bool decrease = string.Equals(payload?.Trim(), nameof(BrightnessAction.Decrease), StringComparison.OrdinalIgnoreCase);
        _brightnessAdjuster(decrease ? -10 : 10);
    }

    private static void DefaultStartProcess(ProcessStartInfo psi)
    {
        using var proc = Process.Start(psi);
    }

    private void DefaultPasteText(string text)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            return;
        }

        dispatcher.Invoke(() =>
        {
            string? previousText = null;
            try
            {
                if (System.Windows.Clipboard.ContainsText())
                {
                    previousText = System.Windows.Clipboard.GetText();
                }
            }
            catch
            {
                // Clipboard read may transiently fail if locked by another app
            }

            System.Windows.Clipboard.SetText(text);
            _keyboardSimulator.SimulateKeys(new ushort[] { 0xA2, 0x56 }); // LCtrl + V

            if (previousText != null)
            {
                _ = RestoreClipboardAsync(dispatcher, previousText);
            }
        });
    }

    private static async Task RestoreClipboardAsync(System.Windows.Threading.Dispatcher dispatcher, string previousText)
    {
        await Task.Delay(180);
        _ = dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                System.Windows.Clipboard.SetText(previousText);
            }
            catch
            {
                // Ignore transient clipboard lock
            }
        }));
    }
}

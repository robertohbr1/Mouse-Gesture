using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MouseKeyb;

public partial class MainWindow
{
    private readonly List<KeyStroke> _recordedKeys = new();
    private readonly HashSet<ushort> _currentlyHeldVks = new();
    private GestureMapping? _mappingBeingRecorded;

    private readonly List<POINT> _drawnGesturePoints = new();
    private GestureMapping? _mappingBeingDrawn;
    private bool _isDrawingGesture;

    private void RecordKeys_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.DataContext is GestureMapping mapping)
        {
            _mappingBeingRecorded = mapping;
            _recordedKeys.Clear();
            _currentlyHeldVks.Clear();
            CapturedKeysText.Text = "Pressione as teclas...";
            RecorderOverlay.Visibility = Visibility.Visible;
            _recordHook.Start();
        }
    }

    private void SaveRecordedKeys_Click(object sender, RoutedEventArgs e)
    {
        if (_mappingBeingRecorded != null && _recordedKeys.Count > 0)
        {
            _mappingBeingRecorded.ActionType = ActionType.KeyboardShortcut;
            _mappingBeingRecorded.Keys = GestureMapping.CollapseEvents(_recordedKeys);
            MappingsListBox.Items.Refresh();
            MarkDirty();
        }
        CloseRecorderOverlay();
    }

    private void CancelRecording_Click(object sender, RoutedEventArgs e) => CloseRecorderOverlay();

    private void CloseRecorderOverlay()
    {
        _recordHook.Stop();
        _mappingBeingRecorded = null;
        _recordedKeys.Clear();
        _currentlyHeldVks.Clear();
        RecorderOverlay.Visibility = Visibility.Collapsed;
    }

    private void OnRecordKeyCallback(int msg, int vk)
    {
        ushort vkCode = (ushort)vk;
        var key = KeyInterop.KeyFromVirtualKey(vk);
        string name = GetKeyName(key);
        bool isDown = msg == 0x0100 || msg == 0x0104;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (isDown)
            {
                if (_currentlyHeldVks.Add(vkCode))
                {
                    _recordedKeys.Add(new KeyStroke { Vk = vkCode, Name = name, Type = KeyEventType.Down });
                    UpdateCapturedKeysText();
                }
            }
            else
            {
                _currentlyHeldVks.Remove(vkCode);
                _recordedKeys.Add(new KeyStroke { Vk = vkCode, Name = name, Type = KeyEventType.Up });
                UpdateCapturedKeysText();
            }
        }));
    }

    private static string GetKeyName(Key key)
    {
        if (key == Key.LeftCtrl || key == Key.RightCtrl) return "Ctrl";
        if (key == Key.LeftAlt || key == Key.RightAlt) return "Alt";
        if (key == Key.LeftShift || key == Key.RightShift) return "Shift";
        if (key == Key.LWin || key == Key.RWin) return "Win";
        return key.ToString();
    }

    private void UpdateCapturedKeysText()
    {
        var tempMapping = new GestureMapping { Keys = GestureMapping.CollapseEvents(_recordedKeys) };
        CapturedKeysText.Text = string.IsNullOrEmpty(tempMapping.KeysString) ? "..." : tempMapping.KeysString;
    }

    private void DrawGesture_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.DataContext is GestureMapping mapping)
        {
            _mappingBeingDrawn = mapping;
            _drawnGesturePoints.Clear();
            DrawPreviewPolyline.Points.Clear();
            DrawnPatternText.Text = "-";
            DrawGestureOverlay.Visibility = Visibility.Visible;
        }
    }

    private void DrawCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDrawingGesture = true;
        _drawnGesturePoints.Clear();
        DrawPreviewPolyline.Points.Clear();
        var pos = e.GetPosition(DrawCanvas);
        _drawnGesturePoints.Add(new POINT { x = (int)pos.X, y = (int)pos.Y });
        DrawPreviewPolyline.Points.Add(pos);
        DrawCanvas.CaptureMouse();
    }

    private void DrawCanvas_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDrawingGesture) return;
        var pos = e.GetPosition(DrawCanvas);
        _drawnGesturePoints.Add(new POINT { x = (int)pos.X, y = (int)pos.Y });
        DrawPreviewPolyline.Points.Add(pos);
        UpdateDrawnPatternLabel();
    }

    private void DrawCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDrawingGesture) return;
        _isDrawingGesture = false;
        DrawCanvas.ReleaseMouseCapture();
        UpdateDrawnPatternLabel();
    }

    private string UpdateDrawnPatternLabel()
    {
        var recognizer = new GestureRecognizer { SegmentThreshold = _settings.SegmentThreshold };
        string pattern = recognizer.Recognize(_drawnGesturePoints);
        DrawnPatternText.Text = string.IsNullOrEmpty(pattern) ? "-" : pattern;
        return pattern;
    }

    private void SaveDrawnGesture_Click(object sender, RoutedEventArgs e)
    {
        string pattern = UpdateDrawnPatternLabel();
        if (_mappingBeingDrawn != null && !string.IsNullOrWhiteSpace(pattern))
        {
            _mappingBeingDrawn.Pattern = pattern;
            MappingsListBox.Items.Refresh();
            MarkDirty();
        }
        CloseDrawGestureOverlay();
    }

    private void CancelDrawnGesture_Click(object sender, RoutedEventArgs e) => CloseDrawGestureOverlay();

    private void CloseDrawGestureOverlay()
    {
        _isDrawingGesture = false;
        _mappingBeingDrawn = null;
        _drawnGesturePoints.Clear();
        DrawPreviewPolyline.Points.Clear();
        DrawGestureOverlay.Visibility = Visibility.Collapsed;
    }

    private async void TestMapping_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.DataContext is not GestureMapping mapping)
        {
            return;
        }
        try
        {
            await _actionExecutor.ExecuteAsync(mapping);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Erro ao testar ação: {ex.Message}", "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MouseKeyb;

/// <summary>
/// Transparent click-through overlay window spanning all monitors to render gesture trails and live HUD feedback.
/// </summary>
public partial class OverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private readonly SettingsService _settingsService;
    private readonly GestureRecognizer _recognizer = new();
    private readonly List<POINT> _rawPhysicalPoints = new();
    private DispatcherTimer? _holdTimer;
    private DispatcherTimer? _pauseTimer;
    private System.Windows.Point _lastLocalMousePos;
    private string? _activeProcessName;

    private static readonly System.Windows.Media.Brush DefaultNormalTextBrush = CreateFrozenBrush("#FF00D2FF", "#FF00D2FF");
    private static readonly System.Windows.Media.Brush NormalBorderBrush = CreateFrozenBrush("#3000D2FF", "#3000D2FF");
    private static readonly System.Windows.Media.Brush DefaultMatchTextBrush = CreateFrozenBrush("#FF00E676", "#FF00E676");
    private static readonly System.Windows.Media.Brush GreenBorderBrush = CreateFrozenBrush("#8000E676", "#8000E676");

    private static System.Windows.Media.Brush CreateFrozenBrush(string hex, string fallbackHex)
    {
        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            var brush = new System.Windows.Media.SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
        catch
        {
            var fallback = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(fallbackHex);
            var brush = new System.Windows.Media.SolidColorBrush(fallback);
            brush.Freeze();
            return brush;
        }
    }

    private static System.Windows.Media.Color ParseColor(string hex, string fallbackHex)
    {
        try
        {
            return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(fallbackHex);
        }
    }

    public OverlayWindow() : this(new SettingsService())
    {
    }

    public OverlayWindow(SettingsService settingsService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        InitializeComponent();
        UpdateVirtualScreenBounds();
        InitializeTimers();
        SetupSizeChangedHandlers();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(UpdateVirtualScreenBounds));
    }

    private void UpdateVirtualScreenBounds()
    {
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
    }

    private void InitializeTimers()
    {
        _holdTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _holdTimer.Tick += HoldTimer_Tick;

        _pauseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _pauseTimer.Tick += PauseTimer_Tick;
    }

    private void SetupSizeChangedHandlers()
    {
        UpBorder.SizeChanged += (_, _) => ApplyTransform(UpBorder, true, false);
        DownBorder.SizeChanged += (_, _) => ApplyTransform(DownBorder, true, false);
        LeftBorder.SizeChanged += (_, _) => ApplyTransform(LeftBorder, false, true);
        RightBorder.SizeChanged += (_, _) => ApplyTransform(RightBorder, false, true);
    }

    private void HoldTimer_Tick(object? sender, EventArgs e)
    {
        _holdTimer?.Stop();
        if (_settingsService.Current.Trail.ShowDirectionHints)
        {
            ShowGestureMenu(_lastLocalMousePos, string.Empty);
        }
    }

    private void PauseTimer_Tick(object? sender, EventArgs e)
    {
        _pauseTimer?.Stop();
        if (_settingsService.Current.Trail.ShowDirectionHints)
        {
            string currentPattern = RecognizeCurrentPattern();
            ShowGestureMenu(_lastLocalMousePos, currentPattern);
        }
    }

    private string RecognizeCurrentPattern()
    {
        _recognizer.SegmentThreshold = _settingsService.Current.SegmentThreshold;
        return _recognizer.Recognize(_rawPhysicalPoints);
    }

    private void ShowGestureMenu(System.Windows.Point mousePos, string currentPattern)
    {
        var settings = _settingsService.Current;
        char lastChar = string.IsNullOrEmpty(currentPattern) ? '\0' : char.ToUpperInvariant(currentPattern[^1]);

        var up = GetMappingForDirection(settings, currentPattern, 'U', lastChar);
        var down = GetMappingForDirection(settings, currentPattern, 'D', lastChar);
        var left = GetMappingForDirection(settings, currentPattern, 'L', lastChar);
        var right = GetMappingForDirection(settings, currentPattern, 'R', lastChar);

        ConfigureLabel(UpBorder, UpLabel, up, mousePos.X, mousePos.Y, 0, -50, "↑ ", lastChar == 'U');
        ConfigureLabel(DownBorder, DownLabel, down, mousePos.X, mousePos.Y, 0, 50, "↓ ", lastChar == 'D');
        ConfigureLabel(LeftBorder, LeftLabel, left, mousePos.X, mousePos.Y, -50, 0, "← ", lastChar == 'L');
        ConfigureLabel(RightBorder, RightLabel, right, mousePos.X, mousePos.Y, 50, 0, "→ ", lastChar == 'R');
    }

    private GestureMapping? GetMappingForDirection(AppSettings settings, string currentPattern, char dir, char lastChar)
    {
        string patternToFind = (dir == lastChar) ? currentPattern : (currentPattern + dir);
        return ProfileResolver.ResolveGesture(settings, patternToFind, _activeProcessName, isFullscreen: false, isPaused: false).Mapping;
    }

    private void ConfigureLabel(Border border, TextBlock label, GestureMapping? action, double x, double y, double offsetX, double offsetY, string prefix, bool isReleaseAction)
    {
        if (action == null)
        {
            border.Visibility = Visibility.Collapsed;
            return;
        }
        var trail = _settingsService.Current.Trail;
        var normalBrush = CreateFrozenBrush(trail.ColorHex, "#FF00D2FF");
        var matchBrush = CreateFrozenBrush(trail.MatchColorHex, "#FF00E676");

        label.Text = prefix + action.ActionName;
        label.Foreground = isReleaseAction ? matchBrush : normalBrush;
        border.BorderBrush = isReleaseAction ? GreenBorderBrush : NormalBorderBrush;
        border.Visibility = Visibility.Visible;
        Canvas.SetLeft(border, x + offsetX);
        Canvas.SetTop(border, y + offsetY);
    }

    private static void ApplyTransform(FrameworkElement element, bool centerX, bool centerY)
    {
        double xOffset = 0;
        double yOffset = 0;
        if (centerX) xOffset = -element.ActualWidth / 2;
        else if (element.Name == "LeftBorder") xOffset = -element.ActualWidth;

        if (centerY) yOffset = -element.ActualHeight / 2;
        else if (element.Name == "UpBorder") yOffset = -element.ActualHeight;

        element.RenderTransform = new System.Windows.Media.TranslateTransform(xOffset, yOffset);
    }

    private void HideLabels()
    {
        UpBorder.Visibility = Visibility.Collapsed;
        DownBorder.Visibility = Visibility.Collapsed;
        LeftBorder.Visibility = Visibility.Collapsed;
        RightBorder.Visibility = Visibility.Collapsed;
        LivePreviewBorder.Visibility = Visibility.Collapsed;
    }

    private void ApplyTrailStyle()
    {
        var trail = _settingsService.Current.Trail;
        TrailPolyline.Stroke = CreateFrozenBrush(trail.ColorHex, "#FF00D2FF");
        TrailPolyline.StrokeThickness = Math.Clamp(trail.Thickness, 1.0, 20.0);
        TrailGlowEffect.Color = ParseColor(trail.ColorHex, "#FF00D2FF");
    }

    /// <summary>
    /// Starts tracking a gesture at the given physical screen coordinate.
    /// </summary>
    public void StartGesture(System.Windows.Point physicalScreenPoint, string? activeProcessName = null)
    {
        _activeProcessName = activeProcessName;
        UpdateVirtualScreenBounds();
        BeginAnimation(OpacityProperty, null);
        TrailPolyline.Points.Clear();
        _rawPhysicalPoints.Clear();
        Opacity = 1.0;
        ApplyTrailStyle();

        Show();
        var localPt = ConvertPhysicalScreenToLocal(physicalScreenPoint);
        _rawPhysicalPoints.Add(new POINT { x = (int)physicalScreenPoint.X, y = (int)physicalScreenPoint.Y });
        TrailPolyline.Points.Add(localPt);
        _lastLocalMousePos = localPt;

        HideLabels();
        _holdTimer?.Stop();
        _holdTimer?.Start();
        _pauseTimer?.Stop();
    }

    /// <summary>
    /// Appends a physical screen coordinate point to the drawn trail and updates live action preview.
    /// </summary>
    public void AddPoint(System.Windows.Point physicalScreenPoint)
    {
        _rawPhysicalPoints.Add(new POINT { x = (int)physicalScreenPoint.X, y = (int)physicalScreenPoint.Y });
        var localPt = ConvertPhysicalScreenToLocal(physicalScreenPoint);
        TrailPolyline.Points.Add(localPt);
        _lastLocalMousePos = localPt;

        UpBorder.Visibility = Visibility.Collapsed;
        DownBorder.Visibility = Visibility.Collapsed;
        LeftBorder.Visibility = Visibility.Collapsed;
        RightBorder.Visibility = Visibility.Collapsed;

        UpdateLivePreview(localPt);

        _holdTimer?.Stop();
        _pauseTimer?.Stop();
        _pauseTimer?.Start();
    }

    private void UpdateLivePreview(System.Windows.Point localPt)
    {
        var trail = _settingsService.Current.Trail;
        if (!trail.ShowLivePreview)
        {
            LivePreviewBorder.Visibility = Visibility.Collapsed;
            return;
        }

        string pattern = RecognizeCurrentPattern();
        if (string.IsNullOrEmpty(pattern))
        {
            LivePreviewBorder.Visibility = Visibility.Collapsed;
            return;
        }

        var resolution = ProfileResolver.ResolveGesture(
            _settingsService.Current,
            pattern,
            _activeProcessName,
            isFullscreen: false,
            isPaused: false);

        if (resolution.Mapping != null)
        {
            LivePreviewText.Text = $"{pattern}  →  {resolution.Mapping.ActionName}";
            LivePreviewText.Foreground = CreateFrozenBrush(trail.MatchColorHex, "#FF00E676");
            LivePreviewBorder.BorderBrush = CreateFrozenBrush(trail.MatchColorHex, "#FF00E676");
        }
        else
        {
            LivePreviewText.Text = pattern;
            LivePreviewText.Foreground = DefaultNormalTextBrush;
            LivePreviewBorder.BorderBrush = DefaultNormalTextBrush;
        }

        LivePreviewBorder.Visibility = Visibility.Visible;
        Canvas.SetLeft(LivePreviewBorder, localPt.X + 18);
        Canvas.SetTop(LivePreviewBorder, localPt.Y + 18);
    }

    /// <summary>
    /// Fades out the visual trail and hides the overlay window.
    /// </summary>
    public void FadeOutAndHide()
    {
        _holdTimer?.Stop();
        _pauseTimer?.Stop();
        HideLabels();

        int fadeMs = Math.Clamp(_settingsService.Current.Trail.FadeDurationMs, 50, 1500);
        var anim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(fadeMs));
        anim.Completed += (_, _) =>
        {
            Hide();
            TrailPolyline.Points.Clear();
            _rawPhysicalPoints.Clear();
            Opacity = 1.0;
        };
        BeginAnimation(OpacityProperty, anim);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        MakeClickThrough();
    }

    protected override void OnClosed(EventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        base.OnClosed(e);
    }

    private void MakeClickThrough()
    {
        var helper = new WindowInteropHelper(this);
        int exStyle = GetWindowLong(helper.Handle, GWL_EXSTYLE);
        SetWindowLong(helper.Handle, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
    }

    private System.Windows.Point ConvertPhysicalScreenToLocal(System.Windows.Point physicalScreenPoint)
    {
        try
        {
            if (PresentationSource.FromVisual(this) != null)
            {
                return PointFromScreen(physicalScreenPoint);
            }
        }
        catch
        {
            // Fallback below if visual source is not ready
        }
        return new System.Windows.Point(physicalScreenPoint.X - Left, physicalScreenPoint.Y - Top);
    }
}

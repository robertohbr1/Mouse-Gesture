using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MouseKeyb;

/// <summary>
/// Configurable radial launcher supporting pagination, dynamic button counts, extracted app icons, and multi-monitor positioning.
/// </summary>
public partial class CircularMenuWindow : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    private readonly SettingsService _settingsService;
    private readonly ActionExecutor _actionExecutor;
    private readonly string? _activeProcessName;
    private int _currentPage;
    private bool _isClosing;
    private bool _isConfiguring;

    public CircularMenuWindow() : this(new SettingsService(), new ActionExecutor(), null)
    {
    }

    public CircularMenuWindow(SettingsService settingsService, ActionExecutor actionExecutor, string? activeProcessName = null)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _actionExecutor = actionExecutor ?? throw new ArgumentNullException(nameof(actionExecutor));
        _activeProcessName = activeProcessName;
        InitializeComponent();
        PositionOnCursorMonitor();
        ApplyBackground();
        RenderButtonsPage();
        Loaded += (_, _) => PositionMouseAtCenter();
    }

    private void PositionOnCursorMonitor()
    {
        try
        {
            GetCursorPos(out POINT cursor);
            var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cursor.x, cursor.y));
            var area = screen.WorkingArea;

            double dpiScaleX = 1.0;
            double dpiScaleY = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget != null)
            {
                dpiScaleX = source.CompositionTarget.TransformToDevice.M11;
                dpiScaleY = source.CompositionTarget.TransformToDevice.M22;
            }

            double centerDipX = (area.Left + area.Width / 2.0) / dpiScaleX;
            double centerDipY = (area.Top + area.Height / 2.0) / dpiScaleY;
            Left = centerDipX - Width / 2.0;
            Top = centerDipY - Height / 2.0;
        }
        catch
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }

    private void PositionMouseAtCenter()
    {
        try
        {
            double cx = ActualWidth / 2;
            double cy = ActualHeight / 2;
            System.Windows.Point screenCenter = PointToScreen(new System.Windows.Point(cx, cy));
            SetCursorPos((int)screenCenter.X, (int)screenCenter.Y);
        }
        catch
        {
            PositionMouseAtPrimaryScreenCenter();
        }
    }

    private void PositionMouseAtPrimaryScreenCenter()
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget == null)
        {
            return;
        }
        var matrix = source.CompositionTarget.TransformToDevice;
        double cx = SystemParameters.PrimaryScreenWidth / 2;
        double cy = SystemParameters.PrimaryScreenHeight / 2;
        var pixelCenter = matrix.Transform(new System.Windows.Point(cx, cy));
        SetCursorPos((int)pixelCenter.X, (int)pixelCenter.Y);
    }

    private void ApplyBackground()
    {
        var menuSettings = _settingsService.Current.CircularMenu;
        if (menuSettings.BackgroundMode == CircularMenuBackgroundMode.CustomImage &&
            !string.IsNullOrWhiteSpace(menuSettings.CustomBackgroundPath) &&
            File.Exists(menuSettings.CustomBackgroundPath))
        {
            try
            {
                var bitmap = new BitmapImage(new Uri(menuSettings.CustomBackgroundPath, UriKind.Absolute));
                BackgroundCircle.Fill = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
                return;
            }
            catch
            {
                // Fall back to dark vector below
            }
        }

        if (menuSettings.BackgroundMode == CircularMenuBackgroundMode.DefaultImage)
        {
            try
            {
                var defaultUri = new Uri("pack://application:,,,/menu.jpg", UriKind.Absolute);
                BackgroundCircle.Fill = new ImageBrush(new BitmapImage(defaultUri)) { Stretch = Stretch.UniformToFill };
                return;
            }
            catch
            {
                // Fall back to dark vector below
            }
        }

        BackgroundCircle.Fill = new RadialGradientBrush
        {
            GradientStops = new GradientStopCollection
            {
                new(System.Windows.Media.Color.FromRgb(28, 32, 46), 0.0),
                new(System.Windows.Media.Color.FromRgb(12, 13, 19), 0.78),
                new(System.Windows.Media.Color.FromRgb(6, 7, 11), 1.0)
            }
        };
    }

    private void RenderButtonsPage()
    {
        ButtonsHost.Children.Clear();
        var settings = _settingsService.Current;
        var buttons = settings.CircularButtons;
        int perPage = Math.Clamp(settings.CircularMenu.ButtonsPerPage, 4, 12);
        int totalPages = Math.Max(1, (int)Math.Ceiling(buttons.Count / (double)perPage));
        _currentPage = Math.Clamp(_currentPage, 0, totalPages - 1);

        PagingPanel.Visibility = totalPages > 1 ? Visibility.Visible : Visibility.Collapsed;
        PageIndicatorText.Text = $"{_currentPage + 1}/{totalPages}";

        int start = _currentPage * perPage;
        int countOnPage = Math.Min(perPage, buttons.Count - start);
        double radius = perPage > 8 ? 148.0 : 136.0;
        double buttonDiameter = perPage >= 10 ? 74.0 : (perPage >= 8 ? 84.0 : 96.0);

        for (int i = 0; i < countOnPage; i++)
        {
            int globalIndex = start + i;
            double angleRad = -Math.PI / 2.0 + (2.0 * Math.PI * i / countOnPage);
            double offsetX = Math.Cos(angleRad) * radius;
            double offsetY = Math.Sin(angleRad) * radius;

            var btn = CreateCircularButton(buttons[globalIndex], globalIndex, buttonDiameter, offsetX, offsetY);
            ButtonsHost.Children.Add(btn);
        }
    }

    private System.Windows.Controls.Button CreateCircularButton(CircularButtonConfig config, int globalIndex, double size, double offsetX, double offsetY)
    {
        var btn = new System.Windows.Controls.Button
        {
            Style = (Style)FindResource("CircularButtonStyle"),
            Width = size,
            Height = size,
            Tag = globalIndex,
            RenderTransform = new TranslateTransform(offsetX, offsetY),
            ToolTip = string.IsNullOrWhiteSpace(config.GetEffectivePayload()) ? config.Caption : config.GetEffectivePayload()
        };

        var stack = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Vertical,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (config.ActionType == ActionType.RunProgram)
        {
            var iconSource = AppIconExtractor.GetIcon(config.GetEffectivePayload());
            if (iconSource != null)
            {
                stack.Children.Add(new System.Windows.Controls.Image
                {
                    Source = iconSource,
                    Width = 24,
                    Height = 24,
                    Margin = new Thickness(0, 0, 0, 2)
                });
            }
        }

        var textBlock = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(config.Caption) ? $"#{globalIndex + 1}" : config.Caption,
            Foreground = System.Windows.Media.Brushes.White,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxWidth = size - 16
        };

        var viewbox = new Viewbox
        {
            MaxWidth = size - 16,
            MaxHeight = size * 0.45,
            StretchDirection = StretchDirection.DownOnly,
            Child = textBlock
        };
        stack.Children.Add(viewbox);

        btn.Content = stack;
        btn.Click += Button_LeftClick;
        btn.PreviewMouseRightButtonUp += Button_MouseRightButtonUp;
        return btn;
    }

    private void CloseWindow()
    {
        if (_isClosing) return;
        _isClosing = true;
        Close();
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        if (!_isConfiguring)
        {
            CloseWindow();
        }
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseWindow();
        }
    }

    private void Window_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            CloseWindow();
        }
    }

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        int totalPages = Math.Max(1, (int)Math.Ceiling(_settingsService.Current.CircularButtons.Count / (double)Math.Clamp(_settingsService.Current.CircularMenu.ButtonsPerPage, 4, 12)));
        if (totalPages <= 1) return;

        _currentPage = e.Delta < 0
            ? (_currentPage + 1) % totalPages
            : (_currentPage - 1 + totalPages) % totalPages;
        RenderButtonsPage();
        e.Handled = true;
    }

    private void PrevPage_Click(object sender, RoutedEventArgs e)
    {
        int totalPages = Math.Max(1, (int)Math.Ceiling(_settingsService.Current.CircularButtons.Count / (double)Math.Clamp(_settingsService.Current.CircularMenu.ButtonsPerPage, 4, 12)));
        _currentPage = (_currentPage - 1 + totalPages) % totalPages;
        RenderButtonsPage();
    }

    private void NextPage_Click(object sender, RoutedEventArgs e)
    {
        int totalPages = Math.Max(1, (int)Math.Ceiling(_settingsService.Current.CircularButtons.Count / (double)Math.Clamp(_settingsService.Current.CircularMenu.ButtonsPerPage, 4, 12)));
        _currentPage = (_currentPage + 1) % totalPages;
        RenderButtonsPage();
    }

    private async void Button_LeftClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || !int.TryParse(element.Tag?.ToString(), out int index))
        {
            return;
        }
        var buttons = _settingsService.Current.CircularButtons;
        if (index < 0 || index >= buttons.Count)
        {
            return;
        }

        var config = buttons[index];
        CloseWindow();
        try
        {
            await _actionExecutor.ExecuteAsync(config);
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"Circular button execution error: {ex.Message}");
            System.Windows.MessageBox.Show($"Erro ao executar ação: {ex.Message}", "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Button_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element && int.TryParse(element.Tag?.ToString(), out int index))
        {
            OpenConfigDialog(index);
        }
        e.Handled = true;
    }

    private void OpenConfigDialog(int buttonIndex)
    {
        var settings = _settingsService.Current;
        if (buttonIndex < 0 || buttonIndex >= settings.CircularButtons.Count)
        {
            return;
        }

        _isConfiguring = true;
        var config = settings.CircularButtons[buttonIndex];
        var configWindow = new ButtonConfigWindow(config) { Owner = this };
        if (configWindow.ShowDialog() == true)
        {
            config.Caption = configWindow.ButtonCaption;
            config.ActionType = configWindow.SelectedActionType;
            config.ActionPayload = configWindow.ActionPayload;
            config.ProgramPath = configWindow.ProgramPath;
            config.Keys = configWindow.ShortcutKeys;
            _settingsService.Save(settings);
            RenderButtonsPage();
        }
        _isConfiguring = false;
    }

    /// <summary>
    /// Splits a command line string into an executable file path and its arguments.
    /// </summary>
    public static (string File, string Args) ParseCommandLine(string commandLine)
    {
        return CommandLineParser.ParseCommandLine(commandLine);
    }

    private void ListButton_Click(object sender, RoutedEventArgs e)
    {
        _isConfiguring = true;
        var listWindow = new CommandListWindow(_settingsService, _activeProcessName) { Owner = this };
        if (listWindow.ShowDialog() != true || listWindow.SelectedMapping == null)
        {
            _isConfiguring = false;
            return;
        }
        if (System.Windows.Application.Current is App app)
        {
            app.SimulateGestureMapping(listWindow.SelectedMapping);
        }
        CloseWindow();
    }

    private void ConfigButton_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.Application.Current is App app)
        {
            app.ShowMainWindow();
        }
        CloseWindow();
    }

    private void ExitButton_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.Application.Current is App app)
        {
            app.ExitApplication();
        }
        CloseWindow();
    }
}

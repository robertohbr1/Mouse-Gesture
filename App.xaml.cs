using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;

namespace MouseKeyb;

/// <summary>
/// Main application entry point and lifecycle coordinator for MouseKeyb.
/// </summary>
public partial class App : System.Windows.Application
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    public static bool IsHookSuspended { get; set; }
    public static bool IsExiting { get; set; }

    private static System.Threading.Mutex? _mutex;

    private SettingsService _settingsService = null!;
    private GestureRecognizer _recognizer = null!;
    private KeyboardSimulator _simulator = null!;
    private ActionExecutor _actionExecutor = null!;
    private MouseHook _hook = null!;
    private OverlayWindow _overlay = null!;
    private GlobalHotkeyManager? _hotkeyManager;
    private System.Windows.Forms.NotifyIcon? _notifyIcon;
    private System.Windows.Forms.ToolStripMenuItem? _pauseMenuItem;
    private System.Drawing.Icon? _activeTrayIcon;
    private System.Drawing.Icon? _pausedTrayIcon;
    private string? _lastActiveProcessName;
    private bool _isPaused;

    internal System.Windows.Forms.NotifyIcon? NotifyIcon => _notifyIcon;
    internal SettingsService SettingsService => GetOrCreateSettingsService();
    internal ActionExecutor ActionExecutor => _actionExecutor ??= new ActionExecutor(_simulator ??= new KeyboardSimulator());
    public bool IsPaused => _isPaused;

    private MainWindow? _settingsWindow;
    private CircularMenuWindow? _circularMenu;
    public new MainWindow? MainWindow
    {
        get => _settingsWindow;
        set
        {
            _settingsWindow = value;
            base.MainWindow = value;
        }
    }

    public App()
    {
        EnsureResourcesLoaded();
    }

    private void EnsureResourcesLoaded()
    {
        if (Resources.MergedDictionaries.Count > 0)
        {
            return;
        }
        try
        {
            Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/MouseKeyb;component/UI/Themes/DarkTheme.xaml", UriKind.Absolute)
            });
            Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/MouseKeyb;component/UI/Localization/Strings.pt-BR.xaml", UriKind.Absolute)
            });
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"Failed to load application resources: {ex.Message}");
        }
    }

    internal SettingsService GetOrCreateSettingsService()
    {
        if (_settingsService == null)
        {
            _settingsService = new SettingsService();
            _settingsService.SettingsChanged += OnSettingsChanged;
        }
        return _settingsService;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        if (!AcquireSingleInstanceMutex())
        {
            Shutdown();
            return;
        }
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        base.OnStartup(e);
        StructuredLogger.LogInfo("Application Startup.", overwrite: true);
        InitializeServices();
        SetupTrayIcon();
        StartHook();
    }

    private static bool AcquireSingleInstanceMutex()
    {
        const string appName = "MouseKeybSingleInstanceMutex";
        _mutex = new System.Threading.Mutex(true, appName, out bool createdNew);
        if (!createdNew)
        {
            string msg = LocalizationService.Get("Str_Tray_AlreadyRunning", "O MouseKeyb já está rodando em segundo plano. Verifique o ícone na bandeja.");
            System.Windows.MessageBox.Show(msg, "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        return createdNew;
    }

    private void InitializeServices()
    {
        var service = GetOrCreateSettingsService();
        _recognizer = new GestureRecognizer { SegmentThreshold = service.Current.SegmentThreshold };
        _simulator = new KeyboardSimulator();
        _actionExecutor = new ActionExecutor(_simulator);
        _hook = new MouseHook
        {
            OpenCircularMenuAction = ShowCircularMenu,
            ShouldInterceptGesture = CanInterceptMouseGesture
        };
        _overlay = new OverlayWindow(service);
        _hotkeyManager = new GlobalHotkeyManager();
        _hotkeyManager.HotkeyPressed += (_, _) => Dispatcher.BeginInvoke(new Action(TogglePaused));
        ApplySettings(service.Current);
    }

    private void OnSettingsChanged(object? sender, AppSettings settings)
    {
        Dispatcher.BeginInvoke(new Action(() => ApplySettings(settings)));
    }

    private void ApplySettings(AppSettings settings)
    {
        LocalizationService.ApplyLanguage(settings.Language);
        if (_recognizer != null)
        {
            _recognizer.SegmentThreshold = settings.SegmentThreshold;
        }
        if (_hook != null)
        {
            _hook.TriggerButton = settings.Triggers.GestureButton;
            _hook.CircularMenuModifier = settings.Triggers.CircularMenuModifier;
            _hook.CircularMenuButton = settings.Triggers.CircularMenuButton;
        }
        _hotkeyManager?.Register(settings.Triggers.TogglePauseHotkey, settings.Triggers.EnableTogglePauseHotkey);
        StartupService.Apply(new WindowsStartupRegistry(), settings.StartWithWindows);
        RefreshTrayMenuTexts();
    }

    private bool CanInterceptMouseGesture()
    {
        if (IsHookSuspended || _isPaused || IsActiveWindowSelf())
        {
            return false;
        }
        string? processName = WindowProcessInspector.GetForegroundProcessName();
        bool isFullscreen = WindowProcessInspector.IsForegroundWindowFullscreen();
        if (ProfileResolver.IsInteractionBlocked(SettingsService.Current, processName, isFullscreen, _isPaused))
        {
            return false;
        }
        _lastActiveProcessName = processName;
        return true;
    }

    public void TogglePaused()
    {
        _isPaused = !_isPaused;
        _hook?.ResetTrackingState();
        UpdateTrayVisualState();
        string tip = _isPaused
            ? LocalizationService.Get("Str_Tray_PausedTip", "MouseKeyb pausado.")
            : LocalizationService.Get("Str_Tray_ResumedTip", "MouseKeyb ativo.");
        _notifyIcon?.ShowBalloonTip(1500, "MouseKeyb", tip, System.Windows.Forms.ToolTipIcon.Info);
    }

    private void ShowCircularMenu()
    {
        string? activeProcess = WindowProcessInspector.IsForegroundWindowOwnedByCurrentProcess()
            ? _lastActiveProcessName
            : WindowProcessInspector.GetForegroundProcessName();
        _lastActiveProcessName = activeProcess;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            _circularMenu?.Close();
            _circularMenu = new CircularMenuWindow(SettingsService, ActionExecutor, activeProcess);
            _circularMenu.Closed += (_, _) => _circularMenu = null;
            _circularMenu.Show();
            _circularMenu.Activate();
        }));
    }

    private void SetupTrayIcon()
    {
        _activeTrayIcon = TrayIconGenerator.CreateTrayIcon(isPaused: false);
        _pausedTrayIcon = TrayIconGenerator.CreateTrayIcon(isPaused: true);

        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = _activeTrayIcon,
            Text = "MouseKeyb",
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => ShowMainWindow();
        _notifyIcon.ContextMenuStrip = CreateContextMenu();
    }

    internal System.Windows.Forms.ContextMenuStrip CreateContextMenu()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(LocalizationService.Get("Str_Tray_Settings", "Configurações"), null, (_, _) => ShowMainWindow());
        menu.Items.Add(LocalizationService.Get("Str_Tray_CircularMenu", "Menu Circular"), null, (_, _) => ShowCircularMenu());

        _pauseMenuItem = new System.Windows.Forms.ToolStripMenuItem(
            _isPaused
                ? LocalizationService.Get("Str_Tray_Resume", "Retomar MouseKeyb")
                : LocalizationService.Get("Str_Tray_Pause", "Pausar MouseKeyb"),
            null,
            (_, _) => TogglePaused());
        menu.Items.Add(_pauseMenuItem);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(LocalizationService.Get("Str_Tray_Exit", "Sair"), null, (_, _) => ExitApplication());
        return menu;
    }

    private void RefreshTrayMenuTexts()
    {
        if (_notifyIcon == null) return;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.ContextMenuStrip = CreateContextMenu();
        UpdateTrayVisualState();
    }

    private void UpdateTrayVisualState()
    {
        if (_notifyIcon != null)
        {
            _notifyIcon.Icon = _isPaused ? _pausedTrayIcon : _activeTrayIcon;
            _notifyIcon.Text = _isPaused ? "MouseKeyb (Pausado)" : "MouseKeyb";
        }
        if (_pauseMenuItem != null)
        {
            _pauseMenuItem.Text = _isPaused
                ? LocalizationService.Get("Str_Tray_Resume", "Retomar MouseKeyb")
                : LocalizationService.Get("Str_Tray_Pause", "Pausar MouseKeyb");
        }
    }

    private void StartHook()
    {
        _hook.RightButtonDown += OnRightButtonDown;
        _hook.GestureMove += OnGestureMove;
        _hook.GestureComplete += OnGestureComplete;
        _hook.RightButtonUp += OnRightButtonUp;
        _hook.Start();
    }

    private void OnRightButtonDown(object? sender, POINT pt)
    {
        if (IsHookSuspended || _isPaused) return;
        string? processSnapshot = _lastActiveProcessName;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _overlay.StartGesture(new System.Windows.Point(pt.x, pt.y), processSnapshot);
        }));
    }

    private void OnGestureMove(object? sender, POINT pt)
    {
        if (IsHookSuspended || _isPaused) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _overlay.AddPoint(new System.Windows.Point(pt.x, pt.y));
        }));
    }

    private void OnRightButtonUp(object? sender, POINT pt)
    {
        Dispatcher.BeginInvoke(new Action(() => _overlay.FadeOutAndHide()));
    }

    private void OnGestureComplete(object? sender, List<POINT> points)
    {
        string? processSnapshot = _lastActiveProcessName;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _overlay.FadeOutAndHide();
            if (IsHookSuspended || _isPaused) return;
            RecognizeAndExecuteGesture(points, processSnapshot);
        }));
    }

    private void RecognizeAndExecuteGesture(List<POINT> points, string? activeProcessName)
    {
        try
        {
            string pattern = _recognizer.Recognize(points);
            StructuredLogger.LogInfo($"Recognized gesture: '{pattern}' (process: '{activeProcessName ?? "Global"}')");
            if (!string.IsNullOrEmpty(pattern))
            {
                ExecuteGestureAction(pattern, activeProcessName);
            }
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"Error in RecognizeAndExecuteGesture: {ex.Message}");
            _notifyIcon?.ShowBalloonTip(2500, "MouseKeyb", ex.Message, System.Windows.Forms.ToolTipIcon.Error);
        }
    }

    /// <summary>
    /// Executes the action associated with a gesture mapping after a short focus-settling delay.
    /// </summary>
    public void SimulateGestureMapping(GestureMapping mapping)
    {
        if (mapping == null) return;
        _ = ExecuteMappingWithDelayAsync(mapping);
    }

    private async Task ExecuteMappingWithDelayAsync(GestureMapping mapping)
    {
        try
        {
            await Task.Delay(50);
            await ActionExecutor.ExecuteAsync(mapping);
            StructuredLogger.LogInfo($"Executed action '{mapping.ActionName}' ({mapping.ActionType}).");
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"Action execution error: {ex.Message}");
            _notifyIcon?.ShowBalloonTip(2500, "MouseKeyb", ex.Message, System.Windows.Forms.ToolTipIcon.Error);
        }
    }

    private void ExecuteGestureAction(string pattern, string? activeProcessName)
    {
        var resolution = ProfileResolver.ResolveGesture(
            SettingsService.Current,
            pattern,
            activeProcessName,
            isFullscreen: false,
            isPaused: _isPaused);

        if (resolution.IsBlocked)
        {
            StructuredLogger.LogInfo($"Gesture '{pattern}' blocked ({resolution.BlockReason}).");
            return;
        }

        if (resolution.Mapping != null)
        {
            SimulateGestureMapping(resolution.Mapping);
            return;
        }
        StructuredLogger.LogInfo($"No action mapping found for pattern: '{pattern}'");
    }

    private bool IsActiveWindowSelf()
    {
        if (WindowProcessInspector.IsForegroundWindowOwnedByCurrentProcess())
        {
            return true;
        }
        IntPtr activeHwnd = GetForegroundWindow();
        return activeHwnd != IntPtr.Zero && IsWindowOwnedBySelf(activeHwnd);
    }

    private bool IsWindowOwnedBySelf(IntPtr hwnd)
    {
        var mainHelper = MainWindow != null ? new System.Windows.Interop.WindowInteropHelper(MainWindow).Handle : IntPtr.Zero;
        var overlayHelper = _overlay != null ? new System.Windows.Interop.WindowInteropHelper(_overlay).Handle : IntPtr.Zero;
        var circularHelper = _circularMenu != null ? new System.Windows.Interop.WindowInteropHelper(_circularMenu).Handle : IntPtr.Zero;
        return hwnd == mainHelper || hwnd == overlayHelper || hwnd == circularHelper;
    }

    internal void ShowMainWindow()
    {
        StructuredLogger.LogInfo($"ShowMainWindow called. MainWindow is null: {MainWindow == null}");
        if (Dispatcher.CheckAccess())
        {
            EnsureAndActivateMainWindow();
            return;
        }
        Dispatcher.BeginInvoke(new Action(EnsureAndActivateMainWindow));
    }

    private void EnsureAndActivateMainWindow()
    {
        try
        {
            MainWindow ??= new MainWindow(SettingsService, ActionExecutor);
            if (MainWindow.WindowState == WindowState.Minimized)
            {
                MainWindow.WindowState = WindowState.Normal;
            }
            MainWindow.Visibility = Visibility.Visible;
            MainWindow.Show();
            MainWindow.Activate();
            MainWindow.Focus();
            StructuredLogger.LogInfo($"ShowMainWindow completed. Visibility: {MainWindow.Visibility}");
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"ERROR inside EnsureAndActivateMainWindow: {ex.Message}");
        }
    }

    internal void ExitApplication()
    {
        IsExiting = true;
        _hook?.Stop();
        _hotkeyManager?.Dispose();
        _notifyIcon?.Dispose();
        _activeTrayIcon?.Dispose();
        _pausedTrayIcon?.Dispose();
        _overlay?.Close();
        _circularMenu?.Close();
        MainWindow?.Close();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        Shutdown();
    }
}

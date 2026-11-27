using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MouseKeyb;

/// <summary>
/// Main application entry point and lifecycle coordinator for MouseKeyb.
/// </summary>
public partial class App : System.Windows.Application
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    /// <summary>
    /// Gets or sets a value indicating whether the global mouse gesture hook is temporarily suspended.
    /// Usage example: App.IsHookSuspended = true;
    /// </summary>
    public static bool IsHookSuspended { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the application is fully exiting (closing completely).
    /// Usage example: App.IsExiting = true;
    /// </summary>
    public static bool IsExiting { get; set; }

    private static System.Threading.Mutex? _mutex;

    private SettingsStore _store = null!;
    private AppSettings _settings = null!;
    private GestureRecognizer _recognizer = null!;
    private KeyboardSimulator _simulator = null!;
    private MouseHook _hook = null!;
    private OverlayWindow _overlay = null!;
    private System.Windows.Forms.NotifyIcon? _notifyIcon;
    internal System.Windows.Forms.NotifyIcon? NotifyIcon => _notifyIcon;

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
            System.Windows.MessageBox.Show("O MouseKeyb já está rodando em segundo plano. Verifique o ícone na bandeja.", "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        return createdNew;
    }

    private void InitializeServices()
    {
        _store = new SettingsStore();
        _settings = _store.Load();
        _recognizer = new GestureRecognizer { SegmentThreshold = _settings.SegmentThreshold };
        _simulator = new KeyboardSimulator();
        _hook = new MouseHook { OpenCircularMenuAction = ShowCircularMenu };
        _overlay = new OverlayWindow();
        StartupService.Apply(new WindowsStartupRegistry(), _settings.StartWithWindows);
    }

    private void ShowCircularMenu()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _circularMenu?.Close();
            _circularMenu = new CircularMenuWindow();
            _circularMenu.Closed += (s, e) => _circularMenu = null;
            _circularMenu.Show();
            _circularMenu.Activate();
        }));
    }

    private void SetupTrayIcon()
    {
        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "MouseKeyb",
            Visible = true
        };
        _notifyIcon.DoubleClick += (s, e) => ShowMainWindow();
        _notifyIcon.ContextMenuStrip = CreateContextMenu();
    }

    internal System.Windows.Forms.ContextMenuStrip CreateContextMenu()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Configurações", null, (s, e) => ShowMainWindow());
        menu.Items.Add("Sair", null, (s, e) => ExitApplication());
        return menu;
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
        if (IsHookSuspended || IsActiveWindowSelf()) return;
        _overlay.StartGesture(new System.Windows.Point(pt.x, pt.y));
    }

    private void OnGestureMove(object? sender, POINT pt)
    {
        if (IsHookSuspended || IsActiveWindowSelf()) return;
        _overlay.AddPoint(new System.Windows.Point(pt.x, pt.y));
    }

    private void OnRightButtonUp(object? sender, POINT pt)
    {
        _overlay.FadeOutAndHide();
    }

    private void OnGestureComplete(object? sender, List<POINT> points)
    {
        _overlay.FadeOutAndHide();
        if (IsHookSuspended || IsActiveWindowSelf()) return;
        RecognizeAndExecuteGesture(points);
    }

    private void RecognizeAndExecuteGesture(List<POINT> points)
    {
        try
        {
            string pattern = _recognizer.Recognize(points);
            StructuredLogger.LogInfo($"Recognized gesture: '{pattern}'");
            if (!string.IsNullOrEmpty(pattern))
            {
                ExecuteGestureAction(pattern);
            }
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"Error in OnGestureComplete: {ex.Message}");
            System.Windows.MessageBox.Show($"Erro no gesto: {ex.Message}", "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Simulates the keyboard shortcut associated with a gesture mapping.
    /// Usage example: app.SimulateGestureMapping(selectedMapping);
    /// </summary>
    public void SimulateGestureMapping(GestureMapping mapping)
    {
        if (mapping == null) return;
        System.Threading.Tasks.Task.Run(async () =>
        {
            await System.Threading.Tasks.Task.Delay(50);
            _ = Dispatcher.BeginInvoke(new Action(() => SimulateKeysInternal(mapping)));
        });
    }

    private void SimulateKeysInternal(GestureMapping mapping)
    {
        try
        {
            _simulator.SimulateKeys(mapping.Keys);
            StructuredLogger.LogInfo("Keys simulated successfully.");
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"Simulation error: {ex.Message}");
        }
    }

    private void ExecuteGestureAction(string pattern)
    {
        var activeSettings = _store.Load();
        var match = activeSettings.Mappings.FirstOrDefault(m => m.Pattern.Equals(pattern, StringComparison.OrdinalIgnoreCase));
        if (match != null)
        {
            SimulateGestureMapping(match);
            return;
        }
        StructuredLogger.LogInfo($"No action mapping found for pattern: '{pattern}'");
    }

    private bool IsActiveWindowSelf()
    {
        IntPtr activeHwnd = GetForegroundWindow();
        return activeHwnd != IntPtr.Zero && IsWindowOwnedBySelf(activeHwnd);
    }

    private bool IsWindowOwnedBySelf(IntPtr hwnd)
    {
        var mainHelper = MainWindow != null ? new WindowInteropHelper(MainWindow).Handle : IntPtr.Zero;
        var overlayHelper = _overlay != null ? new WindowInteropHelper(_overlay).Handle : IntPtr.Zero;
        var circularHelper = _circularMenu != null ? new WindowInteropHelper(_circularMenu).Handle : IntPtr.Zero;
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
            MainWindow ??= new MainWindow();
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
        _hook.Stop();
        _notifyIcon?.Dispose();
        _overlay.Close();
        MainWindow?.Close();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        Shutdown();
    }
}

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace MouseKeyb;

public sealed class ActionTypeIsShortcutConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is ActionType type && type == ActionType.KeyboardShortcut ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ActionTypeIsNotShortcutConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is ActionType type && type != ActionType.KeyboardShortcut ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// Dashboard window to configure mouse gestures, profiles, circular menu, triggers, and appearance.
/// </summary>
public partial class MainWindow : Window
{
    public static Array AvailableActionTypes { get; } = Enum.GetValues(typeof(ActionType));

    private readonly SettingsService _settingsService;
    private readonly ActionExecutor _actionExecutor;
    private AppSettings _settings;
    private readonly KeyboardRecordHook _recordHook = new();
    private readonly Dictionary<GestureMapping, string> _activePatterns = new();
    private readonly ObservableCollection<GestureMapping> _currentProfileMappings = new();
    private readonly ObservableCollection<GestureMapping> _filteredMappings = new();
    private readonly ObservableCollection<CircularButtonConfig> _circularButtons = new();
    private readonly ObservableCollection<string> _excludedProcesses = new();

    private AppProfile? _selectedProfile;
    private bool _isInitializing = true;
    private bool _isDirty;

    public ObservableCollection<GestureMapping> Mappings => _currentProfileMappings;

    public MainWindow()
        : this(
            (System.Windows.Application.Current as App)?.SettingsService ?? new SettingsService(),
            (System.Windows.Application.Current as App)?.ActionExecutor ?? new ActionExecutor())
    {
    }

    public MainWindow(SettingsService settingsService, ActionExecutor actionExecutor)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _actionExecutor = actionExecutor ?? throw new ArgumentNullException(nameof(actionExecutor));

        InitializeComponent();
        if (System.Windows.Application.Current is App app)
        {
            app.MainWindow = this;
        }

        _settings = CloneSettings(_settingsService.Current);
        PopulateStaticComboBoxes();
        LoadSettingsIntoUi();
        _recordHook.KeyCallback = OnRecordKeyCallback;
    }

    private void PopulateStaticComboBoxes()
    {
        CircularBgModeComboBox.ItemsSource = Enum.GetValues<CircularMenuBackgroundMode>();
        GestureButtonComboBox.ItemsSource = Enum.GetValues<MouseTriggerButton>();
        CircularModifierComboBox.ItemsSource = Enum.GetValues<TriggerModifier>();
        CircularButtonComboBox.ItemsSource = Enum.GetValues<MouseTriggerButton>();
        LanguageComboBox.ItemsSource = new[] { "pt-BR", "en-US" };
    }

    private void LoadSettingsIntoUi()
    {
        _isInitializing = true;
        try
        {
            RefreshProfileComboBox(selectGlobal: true);
            LoadCircularButtons();
            LoadExclusions();

            ButtonsPerPageSlider.Value = Math.Clamp(_settings.CircularMenu.ButtonsPerPage, 4, 12);
            CircularBgModeComboBox.SelectedItem = _settings.CircularMenu.BackgroundMode;
            CircularCustomBgTextBox.Text = _settings.CircularMenu.CustomBackgroundPath;

            GestureButtonComboBox.SelectedItem = _settings.Triggers.GestureButton;
            CircularModifierComboBox.SelectedItem = _settings.Triggers.CircularMenuModifier;
            CircularButtonComboBox.SelectedItem = _settings.Triggers.CircularMenuButton;
            EnablePauseHotkeyCheckBox.IsChecked = _settings.Triggers.EnableTogglePauseHotkey;
            PauseHotkeyTextBox.Text = _settings.Triggers.TogglePauseHotkey;
            DisableFullscreenCheckBox.IsChecked = _settings.DisableInFullscreen;

            ThresholdSlider.Value = _settings.SegmentThreshold;
            TrailColorTextBox.Text = _settings.Trail.ColorHex;
            MatchColorTextBox.Text = _settings.Trail.MatchColorHex;
            TrailThicknessSlider.Value = _settings.Trail.Thickness;
            TrailFadeSlider.Value = _settings.Trail.FadeDurationMs;
            LivePreviewCheckBox.IsChecked = _settings.Trail.ShowLivePreview;
            DirectionHintsCheckBox.IsChecked = _settings.Trail.ShowDirectionHints;

            LanguageComboBox.SelectedItem = LocalizationService.NormalizeLanguage(_settings.Language);
            TrayMinimizeCheckBox.IsChecked = _settings.MinimizeToTray;
            StartWithWindowsCheckBox.IsChecked = _settings.StartWithWindows;

            MappingsListBox.ItemsSource = _filteredMappings;
            CircularButtonsListBox.ItemsSource = _circularButtons;
            ExclusionsListBox.ItemsSource = _excludedProcesses;

            SetDirty(false);
        }
        finally
        {
            _isInitializing = false;
        }
    }

    private void MarkDirty()
    {
        if (!_isInitializing)
        {
            SetDirty(true);
        }
    }

    private void SetDirty(bool dirty)
    {
        _isDirty = dirty;
        if (DirtyStatusText != null)
        {
            DirtyStatusText.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void AnySettingControl_Changed(object sender, RoutedEventArgs e) => MarkDirty();
    private void AnySettingText_Changed(object sender, TextChangedEventArgs e) => MarkDirty();

    private void ThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_settings != null)
        {
            _settings.SegmentThreshold = e.NewValue;
            MarkDirty();
        }
    }

    private void LanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || LanguageComboBox.SelectedItem is not string lang)
        {
            return;
        }
        _settings.Language = lang;
        LocalizationService.ApplyLanguage(lang);
        MarkDirty();
    }

    private void CircularBgModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        MarkDirty();
    }

    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        FlushUiIntoSettings();
        _settingsService.Save(_settings);
        _settings = CloneSettings(_settingsService.Current);
        SetDirty(false);
        System.Windows.MessageBox.Show(
            LocalizationService.Get("Str_Msg_Saved", "Configurações salvas!"),
            "MouseKeyb",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void FlushUiIntoSettings()
    {
        CommitCurrentMappingsToActiveProfile();
        _settings.CircularButtons = _circularButtons.ToList();
        _settings.ExcludedProcesses = _excludedProcesses.ToList();

        _settings.CircularMenu.ButtonsPerPage = (int)ButtonsPerPageSlider.Value;
        _settings.CircularMenu.BackgroundMode = CircularBgModeComboBox.SelectedItem is CircularMenuBackgroundMode bg ? bg : CircularMenuBackgroundMode.DefaultImage;
        _settings.CircularMenu.CustomBackgroundPath = CircularCustomBgTextBox.Text.Trim();

        _settings.Triggers.GestureButton = GestureButtonComboBox.SelectedItem is MouseTriggerButton gb ? gb : MouseTriggerButton.Right;
        _settings.Triggers.CircularMenuModifier = CircularModifierComboBox.SelectedItem is TriggerModifier cm ? cm : TriggerModifier.Ctrl;
        _settings.Triggers.CircularMenuButton = CircularButtonComboBox.SelectedItem is MouseTriggerButton cb ? cb : MouseTriggerButton.Right;
        _settings.Triggers.EnableTogglePauseHotkey = EnablePauseHotkeyCheckBox.IsChecked == true;
        _settings.Triggers.TogglePauseHotkey = PauseHotkeyTextBox.Text.Trim();
        _settings.DisableInFullscreen = DisableFullscreenCheckBox.IsChecked == true;

        _settings.SegmentThreshold = ThresholdSlider.Value;
        _settings.Trail.ColorHex = TrailColorTextBox.Text.Trim();
        _settings.Trail.MatchColorHex = MatchColorTextBox.Text.Trim();
        _settings.Trail.Thickness = TrailThicknessSlider.Value;
        _settings.Trail.FadeDurationMs = (int)TrailFadeSlider.Value;
        _settings.Trail.ShowLivePreview = LivePreviewCheckBox.IsChecked == true;
        _settings.Trail.ShowDirectionHints = DirectionHintsCheckBox.IsChecked == true;

        _settings.Language = LanguageComboBox.SelectedItem as string ?? "pt-BR";
        _settings.MinimizeToTray = TrayMinimizeCheckBox.IsChecked == true;
        _settings.StartWithWindows = StartWithWindowsCheckBox.IsChecked == true;
    }

    private void ImportSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "JSON (*.json)|*.json",
            Title = "Importar Configurações"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            _settings = CloneSettings(_settingsService.ImportFrom(dialog.FileName));
            LoadSettingsIntoUi();
            System.Windows.MessageBox.Show(
                LocalizationService.Get("Str_Msg_Imported", "Configurações importadas com sucesso!"),
                "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Erro ao importar: {ex.Message}", "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JSON (*.json)|*.json",
            FileName = "mousekeyb-settings.json",
            Title = "Exportar Configurações"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            FlushUiIntoSettings();
            new SettingsStore().Export(_settings, dialog.FileName);
            System.Windows.MessageBox.Show(
                LocalizationService.Get("Str_Msg_Exported", "Configurações exportadas com sucesso!"),
                "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Erro ao exportar: {ex.Message}", "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        var confirm = System.Windows.MessageBox.Show(
            LocalizationService.Get("Str_Msg_ConfirmReset", "Deseja restaurar todas as configurações e gestos para o padrão de fábrica?"),
            "MouseKeyb", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        _settings = CloneSettings(_settingsService.ResetToDefaults());
        LoadSettingsIntoUi();
    }

    private void TextBox_GotFocus(object sender, RoutedEventArgs e) => App.IsHookSuspended = true;
    private void TextBox_LostFocus(object sender, RoutedEventArgs e) => App.IsHookSuspended = false;

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (App.IsExiting) return;
        if (TrayMinimizeCheckBox.IsChecked == true)
        {
            e.Cancel = true;
            Hide();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _recordHook.Stop();
        base.OnClosed(e);
        if (System.Windows.Application.Current is App app)
        {
            app.MainWindow = null;
        }
    }

    private static AppSettings CloneSettings(AppSettings source)
    {
        string json = System.Text.Json.JsonSerializer.Serialize(source);
        var clone = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json) ?? AppSettings.CreateDefault();
        SettingsStore.MigrateIfNeeded(clone);
        return clone;
    }
}

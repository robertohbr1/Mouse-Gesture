using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MouseKeyb;

public partial class MainWindow
{
    private sealed class ProfileComboItem
    {
        public AppProfile? Profile { get; init; }
        public string DisplayName { get; init; } = string.Empty;
        public override string ToString() => DisplayName;
    }

    private void RefreshProfileComboBox(bool selectGlobal = false, string? selectProfileId = null)
    {
        var items = new List<ProfileComboItem>
        {
            new() { Profile = null, DisplayName = LocalizationService.Get("Str_Profile_Global", "Global (Padrão)") }
        };
        foreach (var profile in _settings.Profiles)
        {
            string procs = profile.ProcessNames.Count > 0 ? $" ({string.Join(", ", profile.ProcessNames)})" : string.Empty;
            items.Add(new ProfileComboItem { Profile = profile, DisplayName = $"{profile.Name}{procs}" });
        }

        ProfileComboBox.ItemsSource = items;
        if (!selectGlobal && selectProfileId != null)
        {
            var match = items.FirstOrDefault(i => i.Profile?.Id == selectProfileId);
            ProfileComboBox.SelectedItem = match ?? items[0];
        }
        else
        {
            ProfileComboBox.SelectedIndex = 0;
        }
        LoadSelectedProfileMappings();
    }

    private void ProfileComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        CommitCurrentMappingsToActiveProfile();
        LoadSelectedProfileMappings();
    }

    private void CommitCurrentMappingsToActiveProfile()
    {
        if (_selectedProfile != null)
        {
            _selectedProfile.Mappings = _currentProfileMappings.ToList();
        }
        else if (_settings != null)
        {
            _settings.Mappings = _currentProfileMappings.ToList();
        }
    }

    private void LoadSelectedProfileMappings()
    {
        if (ProfileComboBox.SelectedItem is ProfileComboItem item)
        {
            _selectedProfile = item.Profile;
        }
        else
        {
            _selectedProfile = null;
        }

        bool isCustomProfile = _selectedProfile != null;
        EditProfileBtn.IsEnabled = isCustomProfile;
        DeleteProfileBtn.IsEnabled = isCustomProfile;

        var sourceMappings = isCustomProfile ? _selectedProfile!.Mappings : _settings.Mappings;

        foreach (var old in _currentProfileMappings)
        {
            old.PropertyChanged -= Mapping_PropertyChanged;
        }
        _currentProfileMappings.Clear();
        _activePatterns.Clear();

        foreach (var m in sourceMappings)
        {
            _activePatterns[m] = m.Pattern;
            m.PropertyChanged += Mapping_PropertyChanged;
            _currentProfileMappings.Add(m);
        }

        ApplyMappingsFilter();
    }

    private void ApplyMappingsFilter()
    {
        string q = MappingsSearchBox.Text?.Trim() ?? string.Empty;
        _filteredMappings.Clear();
        foreach (var m in _currentProfileMappings)
        {
            if (string.IsNullOrEmpty(q) ||
                m.ActionName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Pattern.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.ActionSummary.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                _filteredMappings.Add(m);
            }
        }
    }

    private void MappingsSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        MappingsSearchPlaceholder.Visibility = string.IsNullOrEmpty(MappingsSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApplyMappingsFilter();
    }

    private void MappingActionType_SelectionChanged(object sender, SelectionChangedEventArgs e) => MarkDirty();

    private void AddMappingButton_Click(object sender, RoutedEventArgs e)
    {
        var newMapping = CreateDefaultMapping(GetUniqueDefaultPattern());
        _activePatterns[newMapping] = newMapping.Pattern;
        newMapping.PropertyChanged += Mapping_PropertyChanged;
        _currentProfileMappings.Add(newMapping);
        ApplyMappingsFilter();
        SelectAndScrollToMapping(newMapping);
        MarkDirty();
    }

    private static GestureMapping CreateDefaultMapping(string pattern)
    {
        return new GestureMapping
        {
            ActionName = "Novo Atalho",
            Pattern = pattern,
            ActionType = ActionType.KeyboardShortcut,
            Keys = GestureMapping.ParseKeysString("<Ctrl>+C")
        };
    }

    private void SelectAndScrollToMapping(GestureMapping mapping)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            MappingsListBox.SelectedItem = mapping;
            MappingsListBox.ScrollIntoView(mapping);
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void DeleteMapping_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.DataContext is GestureMapping mapping)
        {
            mapping.PropertyChanged -= Mapping_PropertyChanged;
            _activePatterns.Remove(mapping);
            _currentProfileMappings.Remove(mapping);
            ApplyMappingsFilter();
            MarkDirty();
        }
    }

    private void Mapping_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is GestureMapping mapping && e.PropertyName == nameof(GestureMapping.Pattern))
        {
            ValidateAndRevertPattern(mapping);
        }
        MarkDirty();
    }

    private void ValidateAndRevertPattern(GestureMapping mapping)
    {
        string newPattern = mapping.Pattern.ToUpperInvariant().Trim();
        string oldPattern = _activePatterns.TryGetValue(mapping, out string? val) ? val : string.Empty;
        if (newPattern == oldPattern) return;

        if (!string.IsNullOrEmpty(newPattern) && !GestureRecognizer.IsValidPattern(newPattern))
        {
            System.Windows.MessageBox.Show(
                LocalizationService.Get("Str_Msg_InvalidPattern", "O gesto deve conter apenas as letras U, D, L e R."),
                "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Warning);
            Dispatcher.BeginInvoke(new Action(() => mapping.Pattern = oldPattern));
            return;
        }

        bool exists = _currentProfileMappings.Any(m => m != mapping && m.Pattern.Equals(newPattern, StringComparison.OrdinalIgnoreCase));
        if (exists)
        {
            string msg = LocalizationService.Format("Str_Msg_DuplicatePattern", "O gesto '{0}' já está em uso neste perfil.", newPattern);
            System.Windows.MessageBox.Show(msg, "MouseKeyb", MessageBoxButton.OK, MessageBoxImage.Warning);
            Dispatcher.BeginInvoke(new Action(() => mapping.Pattern = oldPattern));
            return;
        }

        _activePatterns[mapping] = newPattern;
        mapping.Pattern = newPattern;
    }

    private string GetUniqueDefaultPattern()
    {
        string[] candidates = { "R", "L", "U", "D", "UR", "UL", "DR", "DL", "RU", "RD", "LU", "LD", "UD", "DU", "LR", "RL" };
        foreach (var cand in candidates)
        {
            if (!_currentProfileMappings.Any(m => m.Pattern.Equals(cand, StringComparison.OrdinalIgnoreCase)))
            {
                return cand;
            }
        }
        return "UDLR";
    }

    private void NewProfile_Click(object sender, RoutedEventArgs e)
    {
        CommitCurrentMappingsToActiveProfile();
        var profile = new AppProfile
        {
            Name = $"Perfil {_settings.Profiles.Count + 1}",
            ProcessNames = new List<string>()
        };
        _settings.Profiles.Add(profile);
        RefreshProfileComboBox(selectProfileId: profile.Id);
        OpenProfileEditor(profile);
        MarkDirty();
    }

    private void EditProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProfile != null)
        {
            OpenProfileEditor(_selectedProfile);
        }
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProfile == null) return;
        _settings.Profiles.Remove(_selectedProfile);
        _selectedProfile = null;
        RefreshProfileComboBox(selectGlobal: true);
        MarkDirty();
    }

    private void OpenProfileEditor(AppProfile profile)
    {
        ProfileNameTextBox.Text = profile.Name;
        ProfileProcessesTextBox.Text = string.Join(", ", profile.ProcessNames);
        RunningProcessesComboBox.ItemsSource = WindowProcessInspector.GetRunningUserProcesses();
        if (RunningProcessesComboBox.Items.Count > 0)
        {
            RunningProcessesComboBox.SelectedIndex = 0;
        }
        ProfileEditorOverlay.Visibility = Visibility.Visible;
    }

    private void InsertRunningProcessToProfile_Click(object sender, RoutedEventArgs e)
    {
        if (RunningProcessesComboBox.SelectedItem is not string proc || string.IsNullOrWhiteSpace(proc))
        {
            return;
        }
        var existing = ParseCommaList(ProfileProcessesTextBox.Text);
        if (!existing.Contains(proc, StringComparer.OrdinalIgnoreCase))
        {
            existing.Add(proc);
            ProfileProcessesTextBox.Text = string.Join(", ", existing);
        }
    }

    private void SaveProfileEditor_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProfile != null)
        {
            _selectedProfile.Name = string.IsNullOrWhiteSpace(ProfileNameTextBox.Text) ? "Perfil" : ProfileNameTextBox.Text.Trim();
            _selectedProfile.ProcessNames = ParseCommaList(ProfileProcessesTextBox.Text);
            RefreshProfileComboBox(selectProfileId: _selectedProfile.Id);
            MarkDirty();
        }
        ProfileEditorOverlay.Visibility = Visibility.Collapsed;
    }

    private void CancelProfileEditor_Click(object sender, RoutedEventArgs e)
    {
        ProfileEditorOverlay.Visibility = Visibility.Collapsed;
    }

    private static List<string> ParseCommaList(string raw)
    {
        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                  .Distinct(StringComparer.OrdinalIgnoreCase)
                  .ToList();
    }

    private void LoadCircularButtons()
    {
        _circularButtons.Clear();
        foreach (var b in _settings.CircularButtons)
        {
            _circularButtons.Add(b);
        }
    }

    private void AddCircularButton_Click(object sender, RoutedEventArgs e)
    {
        var btn = new CircularButtonConfig { Caption = $"Botão {_circularButtons.Count + 1}", ActionType = ActionType.RunProgram };
        var dialog = new ButtonConfigWindow(btn) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            btn.Caption = dialog.ButtonCaption;
            btn.ActionType = dialog.SelectedActionType;
            btn.ActionPayload = dialog.ActionPayload;
            btn.ProgramPath = dialog.ProgramPath;
            btn.Keys = dialog.ShortcutKeys;
            _circularButtons.Add(btn);
            MarkDirty();
        }
    }

    private void EditCircularButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.DataContext is not CircularButtonConfig config) return;
        var dialog = new ButtonConfigWindow(config) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            config.Caption = dialog.ButtonCaption;
            config.ActionType = dialog.SelectedActionType;
            config.ActionPayload = dialog.ActionPayload;
            config.ProgramPath = dialog.ProgramPath;
            config.Keys = dialog.ShortcutKeys;
            CircularButtonsListBox.Items.Refresh();
            MarkDirty();
        }
    }

    private void DeleteCircularButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.DataContext is CircularButtonConfig config)
        {
            _circularButtons.Remove(config);
            MarkDirty();
        }
    }

    private void MoveCircularUp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.DataContext is CircularButtonConfig config)
        {
            int idx = _circularButtons.IndexOf(config);
            if (idx > 0)
            {
                _circularButtons.Move(idx, idx - 1);
                MarkDirty();
            }
        }
    }

    private void MoveCircularDown_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.DataContext is CircularButtonConfig config)
        {
            int idx = _circularButtons.IndexOf(config);
            if (idx >= 0 && idx < _circularButtons.Count - 1)
            {
                _circularButtons.Move(idx, idx + 1);
                MarkDirty();
            }
        }
    }

    private void BrowseCircularBg_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Imagens (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|Todos (*.*)|*.*",
            Title = "Selecionar Imagem de Fundo"
        };
        if (dialog.ShowDialog() == true)
        {
            CircularCustomBgTextBox.Text = dialog.FileName;
            CircularBgModeComboBox.SelectedItem = CircularMenuBackgroundMode.CustomImage;
            MarkDirty();
        }
    }

    private void LoadExclusions()
    {
        _excludedProcesses.Clear();
        foreach (var proc in _settings.ExcludedProcesses)
        {
            _excludedProcesses.Add(proc);
        }
    }

    private void AddExclusion_Click(object sender, RoutedEventArgs e)
    {
        string proc = ExclusionInputTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(proc)) return;
        if (!_excludedProcesses.Any(p => p.Equals(proc, StringComparison.OrdinalIgnoreCase)))
        {
            _excludedProcesses.Add(proc);
            ExclusionInputTextBox.Clear();
            MarkDirty();
        }
    }

    private void PickExclusionProcess_Click(object sender, RoutedEventArgs e)
    {
        var running = WindowProcessInspector.GetRunningUserProcesses();
        if (running.Count == 0) return;

        var picker = new Window
        {
            Title = "Selecionar Processo",
            Width = 340,
            Height = 360,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 22, 26))
        };
        var list = new System.Windows.Controls.ListBox
        {
            ItemsSource = running,
            Margin = new Thickness(12),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 28, 34)),
            Foreground = System.Windows.Media.Brushes.White
        };
        list.MouseDoubleClick += (_, _) =>
        {
            if (list.SelectedItem is string selected &&
                !_excludedProcesses.Any(p => p.Equals(selected, StringComparison.OrdinalIgnoreCase)))
            {
                _excludedProcesses.Add(selected);
                MarkDirty();
            }
            picker.Close();
        };
        picker.Content = list;
        picker.ShowDialog();
    }

    private void RemoveExclusion_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.DataContext is string proc)
        {
            _excludedProcesses.Remove(proc);
            MarkDirty();
        }
    }
}

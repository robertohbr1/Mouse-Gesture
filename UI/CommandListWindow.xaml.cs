using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MouseKeyb;

/// <summary>
/// Searchable modal showing effective gesture commands for the active application profile.
/// </summary>
public partial class CommandListWindow : Window
{
    private readonly List<EffectiveMappingEntry> _allEntries;

    public GestureMapping? SelectedMapping { get; private set; }

    public CommandListWindow() : this(new SettingsService(), null)
    {
    }

    public CommandListWindow(SettingsService settingsService, string? activeProcessName)
    {
        InitializeComponent();
        var settings = settingsService.Current;
        var profile = ProfileResolver.FindMatchingProfile(settings, activeProcessName);
        ActiveProfileSubtitle.Text = profile != null
            ? $"Perfil: {profile.Name} ({activeProcessName})"
            : "Perfil: Global";

        _allEntries = ProfileResolver.GetEffectiveMappings(settings, activeProcessName);
        ApplyFilter(string.Empty);
        Loaded += (_, _) => SearchTextBox.Focus();
    }

    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchTextBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApplyFilter(SearchTextBox.Text);
    }

    private void ApplyFilter(string query)
    {
        string q = query?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrEmpty(q)
            ? _allEntries
            : _allEntries.Where(entry =>
                entry.Mapping.ActionName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                entry.Mapping.Pattern.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                entry.Mapping.ActionSummary.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                entry.SourceProfileName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        CommandListBox.ItemsSource = filtered;
        if (filtered.Count > 0)
        {
            CommandListBox.SelectedIndex = 0;
        }
    }

    private void CommandListBox_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        ConfirmSelection();
    }

    private void ConfirmSelection()
    {
        if (CommandListBox.SelectedItem is EffectiveMappingEntry entry)
        {
            SelectedMapping = entry.Mapping;
            DialogResult = true;
            Close();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            ConfirmSelection();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Down && CommandListBox.Items.Count > 0)
        {
            CommandListBox.SelectedIndex = Math.Min(CommandListBox.SelectedIndex + 1, CommandListBox.Items.Count - 1);
            CommandListBox.ScrollIntoView(CommandListBox.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && CommandListBox.Items.Count > 0)
        {
            CommandListBox.SelectedIndex = Math.Max(CommandListBox.SelectedIndex - 1, 0);
            CommandListBox.ScrollIntoView(CommandListBox.SelectedItem);
            e.Handled = true;
        }
    }
}

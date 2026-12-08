using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace MouseKeyb;

/// <summary>
/// Dialog window to configure circular menu button caption, action type, and payload/keys.
/// </summary>
public partial class ButtonConfigWindow : Window
{
    public string ButtonCaption => CaptionTextBox.Text.Trim();
    public ActionType SelectedActionType => ActionTypeComboBox.SelectedItem is ActionType at ? at : ActionType.RunProgram;
    public string ActionPayload => PayloadTextBox.Text;
    public string ProgramPath => SelectedActionType == ActionType.RunProgram ? PayloadTextBox.Text : string.Empty;

    public List<KeyStroke> ShortcutKeys => SelectedActionType == ActionType.KeyboardShortcut
        ? GestureMapping.ParseKeysString(PayloadTextBox.Text)
        : new List<KeyStroke>();

    public ButtonConfigWindow(string caption, string path)
        : this(new CircularButtonConfig
        {
            Caption = caption,
            ProgramPath = path,
            ActionType = ActionType.RunProgram,
            ActionPayload = path
        })
    {
    }

    public ButtonConfigWindow(CircularButtonConfig existing)
    {
        InitializeComponent();
        ActionTypeComboBox.ItemsSource = Enum.GetValues<ActionType>();
        CaptionTextBox.Text = existing.Caption;
        ActionTypeComboBox.SelectedItem = existing.ActionType;

        if (existing.ActionType == ActionType.KeyboardShortcut)
        {
            var temp = new GestureMapping { Keys = existing.Keys };
            PayloadTextBox.Text = temp.KeysString;
        }
        else
        {
            PayloadTextBox.Text = existing.GetEffectivePayload();
        }
        UpdateHintAndBrowseVisibility();
    }

    private void ActionTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateHintAndBrowseVisibility();
    }

    private void UpdateHintAndBrowseVisibility()
    {
        var type = SelectedActionType;
        BrowseButton.Visibility = type == ActionType.RunProgram ? Visibility.Visible : Visibility.Collapsed;
        HintTextBlock.Text = type switch
        {
            ActionType.RunProgram => "Ex.: notepad++.exe ou \"C:\\Program Files\\App\\app.exe\" --arg",
            ActionType.KeyboardShortcut => "Ex.: <Ctrl>+C, <Alt>+F4, <Ctrl>+<Shift>+T",
            ActionType.OpenUrl => "Ex.: https://github.com",
            ActionType.PasteText => "Texto fixo que será colado na janela ativa.",
            ActionType.MediaControl => "Valores: VolumeUp, VolumeDown, VolumeMute, PlayPause, NextTrack, PreviousTrack, Stop",
            ActionType.Brightness => "Valores: Increase ou Decrease (melhor esforço via DDC/CI ou WMI)",
            _ => string.Empty
        };
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Executáveis (*.exe)|*.exe|Todos os arquivos (*.*)|*.*",
            Title = "Selecionar Programa"
        };
        if (dialog.ShowDialog() == true)
        {
            PayloadTextBox.Text = dialog.FileName;
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

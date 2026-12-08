using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MouseKeyb;

/// <summary>
/// Model representing the configuration of a circular menu button.
/// </summary>
public class CircularButtonConfig : INotifyPropertyChanged
{
    private string _caption = string.Empty;
    private string _programPath = string.Empty;
    private ActionType _actionType = ActionType.RunProgram;
    private string _actionPayload = string.Empty;
    private List<KeyStroke> _keys = new();

    public string Caption
    {
        get => _caption;
        set
        {
            if (_caption == value) return;
            _caption = value ?? string.Empty;
            OnPropertyChanged();
        }
    }

    public string ProgramPath
    {
        get => _programPath;
        set
        {
            if (_programPath == value) return;
            _programPath = value ?? string.Empty;
            OnPropertyChanged();
        }
    }

    public ActionType ActionType
    {
        get => _actionType;
        set
        {
            if (_actionType == value) return;
            _actionType = value;
            OnPropertyChanged();
        }
    }

    public string ActionPayload
    {
        get => _actionPayload;
        set
        {
            if (_actionPayload == value) return;
            _actionPayload = value ?? string.Empty;
            OnPropertyChanged();
        }
    }

    public List<KeyStroke> Keys
    {
        get => _keys;
        set
        {
            _keys = value ?? new List<KeyStroke>();
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Returns the effective payload, falling back to ProgramPath for legacy configurations.
    /// </summary>
    public string GetEffectivePayload()
    {
        return !string.IsNullOrWhiteSpace(ActionPayload) ? ActionPayload : ProgramPath;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

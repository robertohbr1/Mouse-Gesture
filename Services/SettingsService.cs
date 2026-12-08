using System;

namespace MouseKeyb;

/// <summary>
/// Centralized in-memory settings state manager avoiding repeated disk reads.
/// </summary>
public class SettingsService
{
    private readonly SettingsStore _store;
    private AppSettings _current;

    public SettingsService(SettingsStore? store = null)
    {
        _store = store ?? new SettingsStore();
        _current = _store.Load();
    }

    public AppSettings Current => _current;

    public event EventHandler<AppSettings>? SettingsChanged;

    public void Save(AppSettings updated)
    {
        _store.Save(updated);
        _current = updated;
        SettingsChanged?.Invoke(this, _current);
    }

    public AppSettings Reload()
    {
        _current = _store.Load();
        SettingsChanged?.Invoke(this, _current);
        return _current;
    }

    public AppSettings ResetToDefaults()
    {
        var defaults = AppSettings.CreateDefault();
        Save(defaults);
        return defaults;
    }

    public void ExportTo(string targetPath)
    {
        _store.Export(_current, targetPath);
    }

    public AppSettings ImportFrom(string sourcePath)
    {
        var imported = _store.Import(sourcePath);
        Save(imported);
        return imported;
    }
}

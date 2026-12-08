using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MouseKeyb;

/// <summary>
/// Manages resilient atomic saving, loading, migration, export, and import of settings JSON files.
/// </summary>
public class SettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _filePath;

    /// <summary>
    /// Initializes a new instance of SettingsStore with the default AppData path or a custom file path.
    /// Usage example: var store = new SettingsStore();
    /// </summary>
    public SettingsStore(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _filePath = customFilePath;
            EnsureParentDirectory(_filePath);
            return;
        }
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string dir = Path.Combine(appData, "MouseKeyb");
        _filePath = Path.Combine(dir, "settings.json");
        try
        {
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            StructuredLogger.LogError($"Cannot create settings directory '{dir}': {ex.Message}");
        }
    }

    public string FilePath => _filePath;

    /// <summary>
    /// Loads the application settings from file, backing up corrupt files and falling back to defaults.
    /// </summary>
    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                var defaults = AppSettings.CreateDefault();
                TrySave(defaults);
                return defaults;
            }
            return DeserializeFromFile();
        }
        catch (UnauthorizedAccessException ex)
        {
            StructuredLogger.LogError($"Settings access denied at '{_filePath}': {ex.Message}. Using in-memory defaults.");
            return AppSettings.CreateDefault();
        }
    }

    private AppSettings DeserializeFromFile()
    {
        try
        {
            string json = File.ReadAllText(_filePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions)
                           ?? throw new JsonException("Deserialized settings was null.");
            if (MigrateIfNeeded(settings))
            {
                TrySave(settings);
            }
            return settings;
        }
        catch (UnauthorizedAccessException ex)
        {
            StructuredLogger.LogError($"Settings read denied at '{_filePath}': {ex.Message}. Using in-memory defaults.");
            return AppSettings.CreateDefault();
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"Corrupt settings at '{_filePath}': {ex.Message}. Backing up and resetting to defaults.");
            BackupCorruptFile();
            var defaults = AppSettings.CreateDefault();
            TrySave(defaults);
            return defaults;
        }
    }

    private void TrySave(AppSettings settings)
    {
        try
        {
            Save(settings);
        }
        catch (UnauthorizedAccessException ex)
        {
            StructuredLogger.LogError($"Settings write denied at '{_filePath}': {ex.Message}");
        }
    }

    private void BackupCorruptFile()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                string backupPath = _filePath + ".bak";
                File.Copy(_filePath, backupPath, overwrite: true);
            }
        }
        catch (Exception ex)
        {
            StructuredLogger.LogError($"Failed to create backup of corrupt settings: {ex.Message}");
        }
    }

    /// <summary>
    /// Migrates older schema versions and normalizes missing sub-objects.
    /// Returns true if any migration or normalization modified the object.
    /// </summary>
    public static bool MigrateIfNeeded(AppSettings settings)
    {
        bool changed = false;

        if (settings.Version < AppSettings.CurrentSchemaVersion)
        {
            settings.Version = AppSettings.CurrentSchemaVersion;
            changed = true;
        }
        if (settings.Mappings == null)
        {
            settings.Mappings = new List<GestureMapping>();
            changed = true;
        }
        if (settings.Profiles == null)
        {
            settings.Profiles = new List<AppProfile>();
            changed = true;
        }
        if (settings.ExcludedProcesses == null)
        {
            settings.ExcludedProcesses = new List<string>();
            changed = true;
        }
        if (settings.CircularButtons == null || settings.CircularButtons.Count == 0)
        {
            settings.CircularButtons = AppSettings.CreateDefaultCircularButtons();
            changed = true;
        }
        foreach (var btn in settings.CircularButtons)
        {
            if (string.IsNullOrWhiteSpace(btn.ActionPayload) && !string.IsNullOrWhiteSpace(btn.ProgramPath))
            {
                btn.ActionPayload = btn.ProgramPath;
                changed = true;
            }
        }
        if (settings.Triggers == null)
        {
            settings.Triggers = new TriggerSettings();
            changed = true;
        }
        if (settings.Trail == null)
        {
            settings.Trail = new TrailSettings();
            changed = true;
        }
        if (settings.CircularMenu == null)
        {
            settings.CircularMenu = new CircularMenuSettings();
            changed = true;
        }
        if (string.IsNullOrWhiteSpace(settings.Language))
        {
            settings.Language = "pt-BR";
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Atomically saves the provided settings to the settings JSON file.
    /// </summary>
    public void Save(AppSettings settings)
    {
        EnsureParentDirectory(_filePath);
        settings.Version = AppSettings.CurrentSchemaVersion;
        string json = JsonSerializer.Serialize(settings, SerializerOptions);
        string tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _filePath, overwrite: true);
    }

    /// <summary>
    /// Exports settings to a chosen JSON file path.
    /// </summary>
    public void Export(AppSettings settings, string targetPath)
    {
        EnsureParentDirectory(targetPath);
        string json = JsonSerializer.Serialize(settings, SerializerOptions);
        string tempPath = targetPath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, targetPath, overwrite: true);
    }

    /// <summary>
    /// Imports and validates settings from an external JSON file without overwriting current file yet.
    /// </summary>
    public AppSettings Import(string sourcePath)
    {
        string json = File.ReadAllText(sourcePath);
        var imported = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions)
                       ?? throw new InvalidDataException("Imported settings JSON is empty or invalid.");
        MigrateIfNeeded(imported);
        return imported;
    }

    private static void EnsureParentDirectory(string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}

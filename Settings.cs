using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MouseKeyb;

/// <summary>
/// Model representing the configuration of a circular menu button.
/// </summary>
public class CircularButtonConfig
{
    public string Caption { get; set; } = string.Empty;
    public string ProgramPath { get; set; } = string.Empty;
}

/// <summary>
/// Model representing all application configuration settings.
/// </summary>
public class AppSettings
{
    public List<GestureMapping> Mappings { get; set; } = new();
    public double SegmentThreshold { get; set; } = 40.0;
    public List<CircularButtonConfig> CircularButtons { get; set; } = new();
    public bool StartWithWindows { get; set; } = false;

    private static readonly (string Pattern, string ActionName, string Keys)[] DefaultDefinitions = new[]
    {
        ("D", "Browser - Fechar Aba", "<Ctrl>+W"),
        ("L", "Browser - Voltar", "<Alt>+Left"),
        ("R", "Browser - Avançar", "<Alt>+Right"),
        ("U", "Browser - Nova Aba", "<Ctrl>+T"),
        ("UD", "Browser - Reabrir Aba Fechada", "<Ctrl>+<Shift>+T"),
        ("DR", "Browser - Próxima Aba", "<Ctrl>+Tab"),
        ("DL", "Browser - Aba Anterior", "<Ctrl>+<Shift>+Tab"),
        ("RU", "Browser - Recarregar Página", "F5"),
        ("UL", "Windows - Fechar Janela", "<Alt>+F4"),
        ("LU", "Windows - Mostrar Área de Trabalho", "<Win>+D"),
        ("LD", "Windows - Alternar Janelas", "<Win>+Tab")
    };

    /// <summary>
    /// Creates a default circular buttons configuration.
    /// Usage example: var buttons = AppSettings.CreateDefaultCircularButtons();
    /// </summary>
    public static List<CircularButtonConfig> CreateDefaultCircularButtons()
    {
        return new List<CircularButtonConfig>
        {
            new() { Caption = "N++", ProgramPath = "notepad++.exe" },
            new() { Caption = "Botão 2", ProgramPath = "" },
            new() { Caption = "Botão 3", ProgramPath = "" },
            new() { Caption = "Botão 4", ProgramPath = "" },
            new() { Caption = "Botão 5", ProgramPath = "" },
            new() { Caption = "Botão 6", ProgramPath = "" }
        };
    }

    /// <summary>
    /// Creates a default settings instance.
    /// Usage example: var defaultSettings = AppSettings.CreateDefault();
    /// </summary>
    public static AppSettings CreateDefault()
    {
        var settings = new AppSettings();
        foreach (var def in DefaultDefinitions)
        {
            settings.Mappings.Add(new GestureMapping
            {
                Pattern = def.Pattern,
                ActionName = def.ActionName,
                Keys = GestureMapping.ParseKeysString(def.Keys)
            });
        }
        settings.CircularButtons = CreateDefaultCircularButtons();
        return settings;
    }
}

/// <summary>
/// Manages saving and loading of the settings JSON file from application data storage.
/// </summary>
public class SettingsStore
{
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
            return;
        }
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string dir = Path.Combine(appData, "MouseKeyb");
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
        _filePath = Path.Combine(dir, "settings.json");
    }

    /// <summary>
    /// Loads the application settings from file or returns default settings if file doesn't exist.
    /// Usage example: var settings = store.Load();
    /// </summary>
    public AppSettings Load()
    {
        if (!File.Exists(_filePath))
        {
            var defaults = AppSettings.CreateDefault();
            Save(defaults);
            return defaults;
        }
        return DeserializeFromFile();
    }

    private AppSettings DeserializeFromFile()
    {
        try
        {
            string json = File.ReadAllText(_filePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? AppSettings.CreateDefault();
            EnsureCircularButtons(settings);
            return settings;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to load settings from '{_filePath}'. Expected valid AppSettings JSON.", ex);
        }
    }

    private void EnsureCircularButtons(AppSettings settings)
    {
        if (settings.CircularButtons == null || settings.CircularButtons.Count == 0)
        {
            settings.CircularButtons = AppSettings.CreateDefaultCircularButtons();
            Save(settings);
        }
    }

    /// <summary>
    /// Saves the provided settings to the settings JSON file.
    /// Usage example: store.Save(settings);
    /// </summary>
    public void Save(AppSettings settings)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        string json = JsonSerializer.Serialize(settings, options);
        File.WriteAllText(_filePath, json);
    }
}

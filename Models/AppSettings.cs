using System.Collections.Generic;

namespace MouseKeyb;

/// <summary>
/// Model representing all application configuration settings.
/// </summary>
public class AppSettings
{
    public const int CurrentSchemaVersion = 2;

    public int Version { get; set; } = CurrentSchemaVersion;
    public List<GestureMapping> Mappings { get; set; } = new();
    public List<AppProfile> Profiles { get; set; } = new();
    public List<string> ExcludedProcesses { get; set; } = new();
    public bool DisableInFullscreen { get; set; } = false;
    public double SegmentThreshold { get; set; } = 40.0;
    public List<CircularButtonConfig> CircularButtons { get; set; } = new();
    public bool StartWithWindows { get; set; } = false;
    public bool MinimizeToTray { get; set; } = true;
    public string Language { get; set; } = "pt-BR";
    public TriggerSettings Triggers { get; set; } = new();
    public TrailSettings Trail { get; set; } = new();
    public CircularMenuSettings CircularMenu { get; set; } = new();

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
            new() { Caption = "N++", ProgramPath = "notepad++.exe", ActionType = ActionType.RunProgram, ActionPayload = "notepad++.exe" },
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
                ActionType = ActionType.KeyboardShortcut,
                Keys = GestureMapping.ParseKeysString(def.Keys)
            });
        }
        settings.CircularButtons = CreateDefaultCircularButtons();
        return settings;
    }
}

using System;
using System.IO;
using Xunit;

namespace MouseKeyb.Tests;

/// <summary>
/// Unit tests for SettingsStore resilience, atomic writes, migration, export, and import.
/// </summary>
public class SettingsStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _settingsPath;

    public SettingsStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "MouseKeybTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _settingsPath = Path.Combine(_tempDir, "settings.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void Load_WhenFileDoesNotExist_ShouldCreateDefaultSettings()
    {
        var store = new SettingsStore(_settingsPath);

        var settings = store.Load();

        Assert.True(File.Exists(_settingsPath));
        Assert.Equal(AppSettings.CurrentSchemaVersion, settings.Version);
        Assert.NotEmpty(settings.Mappings);
        Assert.Equal(6, settings.CircularButtons.Count);
    }

    [Fact]
    public void Load_WhenJsonIsCorrupt_ShouldBackupAndFallbackToDefaults()
    {
        File.WriteAllText(_settingsPath, "{ invalid json !!!");
        var store = new SettingsStore(_settingsPath);

        var settings = store.Load();

        Assert.True(File.Exists(_settingsPath + ".bak"));
        Assert.Equal("{ invalid json !!!", File.ReadAllText(_settingsPath + ".bak"));
        Assert.NotEmpty(settings.Mappings);
        Assert.Equal(AppSettings.CurrentSchemaVersion, settings.Version);
    }

    [Fact]
    public void Load_WhenLegacyV1Json_ShouldMigrateToCurrentSchema()
    {
        string legacyJson = """
        {
          "Mappings": [
            { "Pattern": "D", "ActionName": "Test", "Keys": [] }
          ],
          "SegmentThreshold": 55.0,
          "CircularButtons": [
            { "Caption": "Calc", "ProgramPath": "calc.exe" }
          ]
        }
        """;
        File.WriteAllText(_settingsPath, legacyJson);
        var store = new SettingsStore(_settingsPath);

        var settings = store.Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, settings.Version);
        Assert.Equal(55.0, settings.SegmentThreshold);
        Assert.NotNull(settings.Triggers);
        Assert.NotNull(settings.Trail);
        Assert.NotNull(settings.CircularMenu);
        Assert.Equal("calc.exe", settings.CircularButtons[0].ActionPayload);
    }

    [Fact]
    public void ExportAndImport_ShouldRoundTripSettings()
    {
        var store = new SettingsStore(_settingsPath);
        var original = AppSettings.CreateDefault();
        original.Language = "en-US";
        original.DisableInFullscreen = true;
        original.ExcludedProcesses.Add("game.exe");

        string exportPath = Path.Combine(_tempDir, "exported.json");
        store.Export(original, exportPath);
        var imported = store.Import(exportPath);

        Assert.Equal("en-US", imported.Language);
        Assert.True(imported.DisableInFullscreen);
        Assert.Contains("game.exe", imported.ExcludedProcesses);
    }
}

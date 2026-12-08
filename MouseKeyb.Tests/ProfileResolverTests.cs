using System.Collections.Generic;
using Xunit;

namespace MouseKeyb.Tests;

/// <summary>
/// Unit tests for ProfileResolver covering process profiles, global fallback, exclusions, and fullscreen blocking.
/// </summary>
public class ProfileResolverTests
{
    private static AppSettings CreateSettingsWithChromeProfile()
    {
        var settings = AppSettings.CreateDefault();
        settings.Profiles.Add(new AppProfile
        {
            Name = "Chrome",
            ProcessNames = new List<string> { "chrome.exe" },
            Mappings = new List<GestureMapping>
            {
                new() { Pattern = "D", ActionName = "Chrome Custom Down", ActionType = ActionType.OpenUrl, ActionPayload = "https://example.com" }
            }
        });
        settings.ExcludedProcesses.Add("valorant.exe");
        return settings;
    }

    [Fact]
    public void ResolveGesture_WhenProcessMatchesProfile_ShouldPreferProfileMappingOverGlobal()
    {
        var settings = CreateSettingsWithChromeProfile();

        var res = ProfileResolver.ResolveGesture(settings, "D", "chrome.exe", isFullscreen: false, isPaused: false);

        Assert.False(res.IsBlocked);
        Assert.NotNull(res.Mapping);
        Assert.Equal("Chrome Custom Down", res.Mapping!.ActionName);
    }

    [Fact]
    public void ResolveGesture_WhenPatternNotInProfile_ShouldFallbackToGlobal()
    {
        var settings = CreateSettingsWithChromeProfile();

        var res = ProfileResolver.ResolveGesture(settings, "L", "chrome.exe", isFullscreen: false, isPaused: false);

        Assert.False(res.IsBlocked);
        Assert.NotNull(res.Mapping);
        Assert.Equal("Browser - Voltar", res.Mapping!.ActionName);
    }

    [Fact]
    public void ResolveGesture_WhenProcessIsExcluded_ShouldReturnBlocked()
    {
        var settings = CreateSettingsWithChromeProfile();

        var res = ProfileResolver.ResolveGesture(settings, "D", "VALORANT", isFullscreen: false, isPaused: false);

        Assert.True(res.IsBlocked);
        Assert.Null(res.Mapping);
    }

    [Fact]
    public void ResolveGesture_WhenFullscreenAndDisabledInFullscreen_ShouldReturnBlocked()
    {
        var settings = CreateSettingsWithChromeProfile();
        settings.DisableInFullscreen = true;

        var res = ProfileResolver.ResolveGesture(settings, "D", "chrome.exe", isFullscreen: true, isPaused: false);

        Assert.True(res.IsBlocked);
        Assert.Equal("Fullscreen", res.BlockReason);
    }

    [Fact]
    public void ResolveGesture_WhenPaused_ShouldReturnBlocked()
    {
        var settings = CreateSettingsWithChromeProfile();

        var res = ProfileResolver.ResolveGesture(settings, "D", "chrome.exe", isFullscreen: false, isPaused: true);

        Assert.True(res.IsBlocked);
        Assert.Equal("Paused", res.BlockReason);
    }
}

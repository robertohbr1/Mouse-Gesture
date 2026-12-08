using System;
using System.Collections.Generic;
using System.Linq;

namespace MouseKeyb;

/// <summary>
/// Effective mapping entry paired with the profile name that defined it.
/// </summary>
public sealed class EffectiveMappingEntry
{
    public GestureMapping Mapping { get; init; } = null!;
    public string SourceProfileName { get; init; } = "Global";
    public bool IsProfileSpecific => !string.Equals(SourceProfileName, "Global", StringComparison.Ordinal);
}

/// <summary>
/// Result of resolving a gesture pattern against exclusion rules, active app profiles, and global defaults.
/// </summary>
public sealed class GestureResolutionResult
{
    public bool IsBlocked { get; init; }
    public string? BlockReason { get; init; }
    public AppProfile? ActiveProfile { get; init; }
    public GestureMapping? Mapping { get; init; }
}

/// <summary>
/// Resolves effective gesture mappings for the active foreground application and checks exclusion rules.
/// </summary>
public static class ProfileResolver
{
    /// <summary>
    /// Determines whether gesture interception should be bypassed for the current state and foreground window.
    /// </summary>
    public static bool IsInteractionBlocked(AppSettings settings, string? activeProcessName, bool isFullscreen, bool isPaused)
    {
        return GetBlockReason(settings, activeProcessName, isFullscreen, isPaused) != null;
    }

    /// <summary>
    /// Returns the block reason if gestures should be bypassed, or null if gestures are active.
    /// </summary>
    public static string? GetBlockReason(AppSettings settings, string? activeProcessName, bool isFullscreen, bool isPaused)
    {
        if (isPaused)
        {
            return "Paused";
        }
        if (settings.DisableInFullscreen && isFullscreen)
        {
            return "Fullscreen";
        }
        if (!string.IsNullOrWhiteSpace(activeProcessName) && IsProcessExcluded(settings, activeProcessName))
        {
            return $"ExcludedProcess:{activeProcessName}";
        }
        return null;
    }

    /// <summary>
    /// Checks if the given process name is listed in ExcludedProcesses.
    /// </summary>
    public static bool IsProcessExcluded(AppSettings settings, string processName)
    {
        if (settings.ExcludedProcesses == null || string.IsNullOrWhiteSpace(processName))
        {
            return false;
        }
        string normalized = AppProfile.NormalizeProcessName(processName);
        return settings.ExcludedProcesses.Any(p => !string.IsNullOrWhiteSpace(p) && AppProfile.NormalizeProcessName(p) == normalized);
    }

    /// <summary>
    /// Finds the first enabled profile matching the given process name, or null for Global.
    /// </summary>
    public static AppProfile? FindMatchingProfile(AppSettings settings, string? activeProcessName)
    {
        if (settings.Profiles == null || string.IsNullOrWhiteSpace(activeProcessName))
        {
            return null;
        }
        return settings.Profiles.FirstOrDefault(p => p.MatchesProcess(activeProcessName));
    }

    /// <summary>
    /// Resolves a recognized gesture pattern checking profile-specific mappings first and falling back to Global.
    /// </summary>
    public static GestureResolutionResult ResolveGesture(
        AppSettings settings,
        string pattern,
        string? activeProcessName,
        bool isFullscreen,
        bool isPaused)
    {
        string? blockReason = GetBlockReason(settings, activeProcessName, isFullscreen, isPaused);
        if (blockReason != null)
        {
            return new GestureResolutionResult { IsBlocked = true, BlockReason = blockReason };
        }

        var profile = FindMatchingProfile(settings, activeProcessName);
        if (profile != null)
        {
            var profileMatch = profile.Mappings.FirstOrDefault(m => m.Pattern.Equals(pattern, StringComparison.OrdinalIgnoreCase));
            if (profileMatch != null)
            {
                return new GestureResolutionResult { ActiveProfile = profile, Mapping = profileMatch };
            }
        }

        var globalMatch = settings.Mappings.FirstOrDefault(m => m.Pattern.Equals(pattern, StringComparison.OrdinalIgnoreCase));
        return new GestureResolutionResult
        {
            ActiveProfile = profile,
            Mapping = globalMatch
        };
    }

    /// <summary>
    /// Returns the merged list of effective mappings for the active process (profile overrides Global on matching pattern).
    /// </summary>
    public static List<EffectiveMappingEntry> GetEffectiveMappings(AppSettings settings, string? activeProcessName)
    {
        var result = new List<EffectiveMappingEntry>();
        var seenPatterns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var profile = FindMatchingProfile(settings, activeProcessName);
        if (profile != null)
        {
            foreach (var mapping in profile.Mappings)
            {
                if (!string.IsNullOrWhiteSpace(mapping.Pattern))
                {
                    seenPatterns.Add(mapping.Pattern);
                }
                result.Add(new EffectiveMappingEntry
                {
                    Mapping = mapping,
                    SourceProfileName = string.IsNullOrWhiteSpace(profile.Name) ? "App" : profile.Name
                });
            }
        }

        foreach (var mapping in settings.Mappings)
        {
            if (!string.IsNullOrWhiteSpace(mapping.Pattern) && seenPatterns.Contains(mapping.Pattern))
            {
                continue;
            }
            result.Add(new EffectiveMappingEntry
            {
                Mapping = mapping,
                SourceProfileName = "Global"
            });
        }

        return result;
    }
}

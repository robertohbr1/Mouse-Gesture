using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MouseKeyb;

/// <summary>
/// Application-specific gesture profile matching one or more process names.
/// </summary>
public class AppProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public List<string> ProcessNames { get; set; } = new();
    public List<GestureMapping> Mappings { get; set; } = new();

    /// <summary>
    /// Checks whether this profile applies to the specified process name.
    /// </summary>
    public bool MatchesProcess(string? processName)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(processName))
        {
            return false;
        }
        string normalizedTarget = NormalizeProcessName(processName);
        return ProcessNames.Any(p => NormalizeProcessName(p) == normalizedTarget);
    }

    internal static string NormalizeProcessName(string processName)
    {
        string name = Path.GetFileName(processName.Trim());
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }
        return name.ToLowerInvariant();
    }
}

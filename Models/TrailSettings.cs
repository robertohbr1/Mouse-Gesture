namespace MouseKeyb;

/// <summary>
/// Visual appearance and live HUD feedback settings for the gesture trail overlay.
/// </summary>
public class TrailSettings
{
    public string ColorHex { get; set; } = "#FF00D2FF";
    public string MatchColorHex { get; set; } = "#FF00E676";
    public double Thickness { get; set; } = 5.0;
    public int FadeDurationMs { get; set; } = 300;
    public bool ShowLivePreview { get; set; } = true;
    public bool ShowDirectionHints { get; set; } = true;
}

namespace SnowMcp.Manager.Core.Platform;

public enum StatusLevel
{
    Ok,
    Warning,
    Error,
}

/// <summary>Status pill: text plus colour level; the colour is never the only carrier (copied from AzDO MCP).</summary>
public sealed record Pill(string Text, StatusLevel? Level, string? Tooltip = null)
{
    /// <summary>"g", "y", "r" or "n" (neutral) for the WPF tone converters.</summary>
    public string Tone => Level switch
    {
        StatusLevel.Ok => "g",
        StatusLevel.Warning => "y",
        StatusLevel.Error => "r",
        _ => "n",
    };
}

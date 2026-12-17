namespace SnowMcp.Core.Edge;

/// <summary>Command line of the service's Edge (design D6) and how to read the profile folder back (design D8).</summary>
public static class EdgeArguments
{
    /// <summary>Off-screen position of the hidden window.</summary>
    public const int HiddenPosition = -32000;

    public static string Build(string profileDirectory, Uri startUrl) =>
        string.Join(' ',
            Quote($"--user-data-dir={profileDirectory}"),
            "--remote-debugging-port=0",
            "--no-first-run",
            "--no-default-browser-check",
            "--hide-crash-restore-bubble",
            // The window sits off-screen: without these Edge treats it as occluded and freezes the page.
            "--disable-features=msEdgeSyncSignIn,msEdgeWelcomePage,CalculateNativeWinOcclusion",
            "--disable-backgrounding-occluded-windows",
            "--disable-renderer-backgrounding",
            "--disable-background-timer-throttling",
            $"--window-position={HiddenPosition},{HiddenPosition}",
            "--window-size=1000,760",
            Quote(startUrl.AbsoluteUri));

    /// <summary>The <c>--user-data-dir</c> value of an Edge command line, or null.</summary>
    public static string? ProfileOf(string commandLine)
    {
        const string key = "--user-data-dir=";
        var at = commandLine.IndexOf(key, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return null;
        }

        var start = at + key.Length;
        // Either "--user-data-dir=C:\a b" quoted as a whole, or --user-data-dir="C:\a b", or unquoted.
        var quotedWhole = at > 0 && commandLine[at - 1] == '"';
        if (quotedWhole)
        {
            var end = commandLine.IndexOf('"', start);
            return end < 0 ? commandLine[start..] : commandLine[start..end];
        }

        if (start < commandLine.Length && commandLine[start] == '"')
        {
            var end = commandLine.IndexOf('"', start + 1);
            return end < 0 ? commandLine[(start + 1)..] : commandLine[(start + 1)..end];
        }

        var space = commandLine.IndexOf(' ', start);
        return space < 0 ? commandLine[start..] : commandLine[start..space];
    }

    public static bool SameProfile(string? a, string b)
    {
        if (string.IsNullOrWhiteSpace(a))
        {
            return false;
        }

        static string Norm(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p.Trim()));
        try
        {
            return string.Equals(Norm(a), Norm(b), StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static string Quote(string arg) => arg.Contains(' ', StringComparison.Ordinal) ? $"\"{arg}\"" : arg;
}

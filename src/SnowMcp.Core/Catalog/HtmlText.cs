using System.Net;
using System.Text.RegularExpressions;

namespace SnowMcp.Core.Catalog;

/// <summary>Plain text from catalog HTML (design D5): no markup and no scripts reach the assistant.</summary>
public static partial class HtmlText
{
    public const int MaxLength = 4000;

    /// <returns>The text and whether it was cut at <paramref name="maxLength"/>.</returns>
    public static (string Text, bool Truncated) ToPlain(string? html, int maxLength = MaxLength)
    {
        if (string.IsNullOrEmpty(html))
        {
            return ("", false);
        }

        var text = Hidden().Replace(html, " ");
        text = BlockTag().Replace(text, "\n");
        text = AnyTag().Replace(text, "");
        text = WebUtility.HtmlDecode(text).Replace(' ', ' ');
        text = Spaces().Replace(text, " ");
        text = SpaceAroundBreak().Replace(text, "\n");
        text = Breaks().Replace(text, "\n").Trim();
        return text.Length > maxLength ? (text[..maxLength].TrimEnd(), true) : (text, false);
    }

    [GeneratedRegex(@"<(script|style)\b[^>]*>.*?</\1\s*>|<!--.*?-->", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Hidden();

    [GeneratedRegex(@"<\s*(br|/?p|/?div|/?li|/?ul|/?ol|/?tr|/?h[1-6]|/?table)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockTag();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"[ \t\r\f\v]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@" ?\n ?")]
    private static partial Regex SpaceAroundBreak();

    [GeneratedRegex(@"\n{2,}")]
    private static partial Regex Breaks();
}

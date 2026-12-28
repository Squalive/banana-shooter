using System.Text.RegularExpressions;

namespace PotassiumLauncher.Core;

/// <summary>
/// Converts GitHub Markdown release notes into clean, readable plain text for the launcher window.
/// </summary>
public static class ReleaseNotesFormatter
{
    private static readonly Regex MarkdownLinkRegex = new(@"\[([^\]]+)\]\(([^)]+)\)", RegexOptions.Compiled);
    private static readonly Regex HeadingPrefixRegex = new(@"^\s{0,3}#{1,6}\s+", RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex BoldRegex = new(@"\*\*([^*]+)\*\*", RegexOptions.Compiled);
    private static readonly Regex CodeTickRegex = new(@"`([^`]+)`", RegexOptions.Compiled);

    public static string ToPlainText(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return "No release notes provided for this build.";
        }

        string text = markdown.Replace("\r\n", "\n").Replace("\r", "\n");
        text = MarkdownLinkRegex.Replace(text, "$1");
        text = HeadingPrefixRegex.Replace(text, string.Empty);
        text = BoldRegex.Replace(text, "$1");
        text = CodeTickRegex.Replace(text, "$1");
        text = text.Trim();

        // Normalize to Windows CRLF for WinForms multiline TextBox rendering.
        return text.Replace("\n", "\r\n");
    }
}

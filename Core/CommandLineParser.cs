namespace MouseKeyb;

/// <summary>
/// Parses command-line strings into executable path and arguments.
/// </summary>
public static class CommandLineParser
{
    /// <summary>
    /// Splits a command line string into an executable file path and its arguments.
    /// Usage example: var (file, args) = CommandLineParser.ParseCommandLine("\"C:\\app.exe\" --flag");
    /// </summary>
    public static (string File, string Args) ParseCommandLine(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return (string.Empty, string.Empty);
        }

        string trimmed = commandLine.Trim();
        if (trimmed.StartsWith("\"") && TryParseQuotedCommand(trimmed, out var quotedResult))
        {
            return quotedResult;
        }
        return SplitAtFirstSpace(trimmed);
    }

    private static bool TryParseQuotedCommand(string trimmed, out (string File, string Args) result)
    {
        int nextQuote = trimmed.IndexOf("\"", 1);
        if (nextQuote == -1)
        {
            result = default;
            return false;
        }
        result = (trimmed[1..nextQuote].Trim(), trimmed[(nextQuote + 1)..].Trim());
        return true;
    }

    private static (string File, string Args) SplitAtFirstSpace(string trimmed)
    {
        int firstSpace = trimmed.IndexOf(' ');
        if (firstSpace == -1)
        {
            return (trimmed, string.Empty);
        }
        return (trimmed[..firstSpace].Trim(), trimmed[(firstSpace + 1)..].Trim());
    }
}

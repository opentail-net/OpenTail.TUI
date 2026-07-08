namespace OpenTail.TUI.Terminal;

public readonly record struct TerminalProfile(
    bool IsInteractive,
    bool SupportsAnsi,
    bool SupportsUnicode,
    bool SupportsColor,
    bool SupportsTrueColor)
{
    public static TerminalProfile Current()
    {
        return FromEnvironment(
            Environment.GetEnvironmentVariable,
            isOutputRedirected: Console.IsOutputRedirected,
            outputEncoding: Console.OutputEncoding);
    }

    public static TerminalProfile FromEnvironment(
        Func<string, string?> getEnvironmentVariable,
        bool isOutputRedirected,
        Encoding? outputEncoding = null)
    {
        var term = getEnvironmentVariable("TERM") ?? string.Empty;
        var noColor = !string.IsNullOrEmpty(getEnvironmentVariable("NO_COLOR"));
        var colorTerm = getEnvironmentVariable("COLORTERM") ?? string.Empty;
        var forceColor = string.Equals(getEnvironmentVariable("CLICOLOR_FORCE"), "1", StringComparison.Ordinal);
        var termProgram = getEnvironmentVariable("TERM_PROGRAM") ?? string.Empty;
        var wtSession = getEnvironmentVariable("WT_SESSION") ?? string.Empty;

        var isDumb = string.Equals(term, "dumb", StringComparison.OrdinalIgnoreCase);
        var isInteractive = !isOutputRedirected && !isDumb;
        var supportsAnsi = isInteractive && !isDumb;
        var supportsUnicode = isInteractive && IsUnicodeEncoding(outputEncoding);
        var supportsColor = supportsAnsi && (!noColor || forceColor);
        var supportsTrueColor =
            supportsColor &&
            (colorTerm.Contains("truecolor", StringComparison.OrdinalIgnoreCase) ||
             colorTerm.Contains("24bit", StringComparison.OrdinalIgnoreCase) ||
             !string.IsNullOrWhiteSpace(wtSession) ||
             termProgram.Contains("iTerm", StringComparison.OrdinalIgnoreCase) ||
             termProgram.Contains("WezTerm", StringComparison.OrdinalIgnoreCase));

        return new TerminalProfile(isInteractive, supportsAnsi, supportsUnicode, supportsColor, supportsTrueColor);
    }

    public T Choose<T>(T unicode, T ascii)
    {
        return SupportsUnicode ? unicode : ascii;
    }

    public string Glyph(string unicode, string ascii)
    {
        return SupportsUnicode ? unicode : ascii;
    }

    private static bool IsUnicodeEncoding(Encoding? encoding)
    {
        if (encoding is null)
            return true;

        return string.Equals(encoding.WebName, "utf-8", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(encoding.WebName, "utf-16", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(encoding.WebName, "utf-16BE", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(encoding.EncodingName, "Unicode", StringComparison.OrdinalIgnoreCase);
    }
}

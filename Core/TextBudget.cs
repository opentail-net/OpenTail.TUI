namespace OpenTail.TUI.Core;

/// <summary>
/// A fixed terminal text area after layout, borders, padding, headers, and footers have been
/// accounted for. Use this when dynamic text must fit a known rectangle without visual overflow.
/// </summary>
public readonly record struct TextBudget(int Width, int Height)
{
    /// <summary>Creates a text budget from a rectangle's size.</summary>
    public static TextBudget From(Rect area) => new(area.Width, area.Height);

    /// <summary>The non-negative width available for text.</summary>
    public int SafeWidth => Math.Max(0, Width);

    /// <summary>The non-negative height available for text.</summary>
    public int SafeHeight => Math.Max(0, Height);

    /// <summary>True when either dimension has no usable space.</summary>
    public bool IsEmpty => SafeWidth == 0 || SafeHeight == 0;

    /// <summary>Returns a budget with rows reserved for chrome such as borders, headers, or status lines.</summary>
    public TextBudget ReserveRows(int rows)
    {
        return new TextBudget(SafeWidth, Math.Max(0, SafeHeight - Math.Max(0, rows)));
    }

    /// <summary>Returns a budget with columns reserved for chrome such as gutters or scrollbars.</summary>
    public TextBudget ReserveColumns(int columns)
    {
        return new TextBudget(Math.Max(0, SafeWidth - Math.Max(0, columns)), SafeHeight);
    }

    /// <summary>Truncates one line to the budget's display width.</summary>
    public string TruncateLine(string? text, string ellipsis = "…")
    {
        return TextWidth.Truncate(text ?? string.Empty, SafeWidth, ellipsis);
    }

    /// <summary>
    /// Returns the lines that fit inside the budget, truncating each by display width. When more
    /// input lines exist than visible rows, the final visible row is replaced by
    /// <paramref name="overflowIndicator"/>.
    /// </summary>
    public string[] FitLines(IEnumerable<string>? lines, string overflowIndicator = "…")
    {
        if (IsEmpty || lines is null)
            return [];

        var visible = new List<string>(SafeHeight);
        using var enumerator = lines.GetEnumerator();
        while (visible.Count < SafeHeight && enumerator.MoveNext())
            visible.Add(TruncateLine(enumerator.Current));

        if (visible.Count == SafeHeight && enumerator.MoveNext())
            visible[^1] = TextWidth.Truncate(overflowIndicator ?? string.Empty, SafeWidth, string.Empty);

        return [.. visible];
    }

    /// <summary>
    /// Word-wraps text into the budget, preserving explicit line breaks. Words wider than the
    /// budget are hard-wrapped by rune so one long token cannot overflow a fixed terminal area.
    /// </summary>
    public string[] WrapWords(string? text, string overflowIndicator = "…")
    {
        if (IsEmpty)
            return [];

        return FitLines(WrapWordsToWidth(text), overflowIndicator);
    }

    /// <summary>
    /// Word-wraps text to the budget's width without applying a height limit.
    /// </summary>
    public string[] WrapWordsToWidth(string? text)
    {
        if (SafeWidth == 0)
            return [];

        text ??= string.Empty;
        var wrapped = new List<string>();
        foreach (var rawLine in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
            WrapOneLine(rawLine, wrapped);

        return [.. wrapped];
    }

    private void WrapOneLine(string rawLine, List<string> wrapped)
    {
        // A whitespace-only line still takes a row: it becomes a blank line instead of vanishing.
        if (string.IsNullOrWhiteSpace(rawLine))
        {
            wrapped.Add(string.Empty);
            return;
        }

        var current = new StringBuilder();
        foreach (var word in rawLine.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var wordWidth = TextWidth.MeasureText(word);
            if (wordWidth > SafeWidth)
            {
                FlushCurrent(current, wrapped);
                WrapLongWord(word, wrapped);
                continue;
            }

            var separatorWidth = current.Length == 0 ? 0 : 1;
            var nextWidth = TextWidth.MeasureText(current.ToString()) + separatorWidth + wordWidth;
            if (nextWidth > SafeWidth)
                FlushCurrent(current, wrapped);

            if (current.Length > 0)
                current.Append(' ');
            current.Append(word);
        }

        FlushCurrent(current, wrapped);
    }

    private void WrapLongWord(string word, List<string> wrapped)
    {
        var current = new StringBuilder();
        var width = 0;
        // Cut between grapheme clusters, so a joined emoji or a flag is never split across lines.
        foreach (var cluster in TextWidth.Clusters(word))
        {
            var clusterWidth = TextWidth.ClusterWidth(cluster);
            if (clusterWidth > SafeWidth)
                continue;

            if (width + clusterWidth > SafeWidth)
            {
                wrapped.Add(current.ToString());
                current.Clear();
                width = 0;
            }

            current.Append(cluster);
            width += clusterWidth;
        }

        FlushCurrent(current, wrapped);
    }

    private static void FlushCurrent(StringBuilder current, List<string> wrapped)
    {
        if (current.Length == 0)
            return;

        wrapped.Add(current.ToString());
        current.Clear();
    }
}

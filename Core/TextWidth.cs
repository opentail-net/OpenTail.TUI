namespace OpenTail.TUI.Core;

using System.Buffers;

/// <summary>
/// Display-width helper. Text is measured and cut by grapheme cluster, the unit a reader sees: a family emoji
/// (several code points joined by zero-width joiners) and a flag (two regional indicators) are each one cluster,
/// and a cluster takes the columns of its base character. A cluster that asks for emoji presentation with U+FE0F
/// takes two columns. Wide-character detection uses a coarse range check rather than full East Asian Width data,
/// so it is still approximate.
/// </summary>
public static class TextWidth
{
    /// <summary>Sentinel cell content marking the second column of a wide rune. The renderer
    /// skips these — the wide glyph painted in the preceding cell already occupies the column.</summary>
    public static readonly Rune WideContinuation = new(0);

    /// <summary>The bidirectional embedding, override and isolate controls (U+202A–U+202E, U+2066–U+2069). They take no
    /// width, so without this check they would be kept as marks and written to the terminal, where a right-to-left
    /// override can make the text after it read as something else. Joiners and the LRM and RLM marks are not included;
    /// they are needed for correct shaping of mixed-direction text.</summary>
    public static bool IsDirectionalControl(Rune rune) =>
        rune.Value is >= 0x202A and <= 0x202E or >= 0x2066 and <= 0x2069;

    public static int RuneWidth(Rune rune)
    {
        if (rune.Value == 0)
            return 0;

        var category = Rune.GetUnicodeCategory(rune);
        if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format)
            return 0;

        return IsWide(rune.Value) ? 2 : 1;
    }

    /// <summary>The display columns of <paramref name="text"/>, counted by grapheme cluster.</summary>
    public static int MeasureText(string text)
    {
        var source = ForDisplay(text ?? string.Empty);
        var width = 0;
        var index = 0;
        while (index < source.Length)
        {
            var length = NextClusterLength(source, index);
            width += ClusterWidth(source.AsSpan(index, length));
            index += length;
        }

        return width;
    }

    /// <summary>The grapheme clusters of <paramref name="text"/>, after NUL and directional controls are removed.</summary>
    public static IEnumerable<string> Clusters(string text)
    {
        var source = ForDisplay(text ?? string.Empty);
        var index = 0;
        while (index < source.Length)
        {
            var length = NextClusterLength(source, index);
            yield return source.Substring(index, length);
            index += length;
        }
    }

    /// <summary>Truncates to at most <paramref name="maxWidth"/> display columns, appending
    /// <paramref name="ellipsis"/> if anything was cut. Measures by display width rather than
    /// <c>string.Length</c>, so a name containing CJK or emoji truncates to the same visual
    /// width as plain ASCII. Cuts fall between grapheme clusters, so a joined emoji is never split.</summary>
    public static string Truncate(string text, int maxWidth, string ellipsis = "…")
    {
        text ??= string.Empty;
        if (maxWidth <= 0)
            return string.Empty;

        if (MeasureText(text) <= maxWidth)
            return text;

        var ellipsisWidth = MeasureText(ellipsis);
        if (ellipsisWidth >= maxWidth)
            ellipsis = string.Empty;

        var budget = maxWidth - MeasureText(ellipsis);
        var source = ForDisplay(text);
        var sb = new StringBuilder();
        var width = 0;
        var index = 0;
        while (index < source.Length)
        {
            var length = NextClusterLength(source, index);
            var clusterWidth = ClusterWidth(source.AsSpan(index, length));
            if (width + clusterWidth > budget)
                break;

            sb.Append(source, index, length);
            width += clusterWidth;
            index += length;
        }

        return sb.ToString() + ellipsis;
    }

    /// <summary>Truncates from the START, keeping the tail and prefixing <paramref name="ellipsis"/>
    /// if anything was cut — the counterpart to <see cref="Truncate"/> for "show me the end of this"
    /// display (e.g. a workspace path where the deepest folder matters most). Cuts fall between grapheme clusters.</summary>
    public static string TruncateStart(string text, int maxWidth, string ellipsis = "…")
    {
        text ??= string.Empty;
        if (maxWidth <= 0)
            return string.Empty;

        if (MeasureText(text) <= maxWidth)
            return text;

        var ellipsisWidth = MeasureText(ellipsis);
        if (ellipsisWidth >= maxWidth)
            ellipsis = string.Empty;

        var budget = maxWidth - MeasureText(ellipsis);
        var clusters = Clusters(text).ToList();

        var sb = new StringBuilder();
        var width = 0;
        for (var i = clusters.Count - 1; i >= 0; i--)
        {
            var w = ClusterWidth(clusters[i]);
            if (width + w > budget)
                break;

            sb.Insert(0, clusters[i]);
            width += w;
        }

        return ellipsis + sb.ToString();
    }

    /// <summary>The columns one grapheme cluster takes. A cluster is measured from its base character: a flag (two
    /// regional indicators) takes two columns, and U+FE0F makes a one-column base take two.</summary>
    internal static int ClusterWidth(ReadOnlySpan<char> cluster)
    {
        // Fast path: a single printable or control ASCII character takes one column.
        if (cluster.Length == 1 && cluster[0] is > '\0' and < '\u0080')
            return 1;

        if (!FindBase(cluster, out var baseRune, out var start, out var length))
            return 0;

        var width = RuneWidth(baseRune);
        var next = start + length;
        if (IsRegionalIndicator(baseRune) && next < cluster.Length &&
            IsRegionalIndicator(RuneAt(cluster.Slice(next), out _)))
            return 2;

        if (width == 1 && cluster.Contains('️'))
            return 2;

        return width;
    }

    /// <summary>Splits a grapheme cluster into the rune that takes the cell and the rest of the cluster. The base is the
    /// first rune that takes columns. Zero-width runes before it (an Arabic number sign can open a cluster that holds a
    /// letter) go with the rest as marks, so they are never drawn in place of the letter. A cluster with no
    /// width-taking rune returns the default rune, which has width 0.</summary>
    internal static (Rune Base, string Marks) SplitCluster(ReadOnlySpan<char> cluster)
    {
        if (!FindBase(cluster, out var baseRune, out var start, out var length))
            return (default, cluster.ToString());

        if (cluster.Length == length)
            return (baseRune, string.Empty);

        return (baseRune, string.Concat(cluster.Slice(0, start), cluster.Slice(start + length)));
    }

    /// <summary>The length in UTF-16 units of the grapheme cluster that starts at <paramref name="index"/>. Never zero.</summary>
    internal static int NextClusterLength(string text, int index)
    {
        // A carriage return is a cluster of its own. UAX #29 would join CR LF into one cluster, which would make a line
        // break take one column instead of the two each control character has always taken.
        var current = text[index];
        if (current == '\r')
            return 1;

        // Two ASCII characters in a row always have a boundary between them.
        if (current < 0x80 && (index + 1 == text.Length || text[index + 1] < 0x80))
            return 1;

        return Math.Max(1, StringInfo.GetNextTextElementLength(text.AsSpan(index)));
    }

    /// <summary>Removes the NUL and directional-control runes, which must never reach a cell. Returns the input
    /// unchanged when there is nothing to remove, so the common case allocates nothing.</summary>
    internal static string ForDisplay(string text)
    {
        var needsStrip = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == 0 || IsDirectionalControl(rune))
            {
                needsStrip = true;
                break;
            }
        }

        if (!needsStrip)
            return text;

        var sb = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value != 0 && !IsDirectionalControl(rune))
                sb.Append(rune);
        }

        return sb.ToString();
    }

    /// <summary>The first rune in the cluster that takes columns, with its position. False when none does.</summary>
    private static bool FindBase(ReadOnlySpan<char> cluster, out Rune baseRune, out int start, out int length)
    {
        start = 0;
        while (start < cluster.Length)
        {
            baseRune = RuneAt(cluster.Slice(start), out length);
            if (RuneWidth(baseRune) > 0)
                return true;

            start += length;
        }

        baseRune = default;
        length = 0;
        return false;
    }

    /// <summary>The rune at the start of <paramref name="text"/>. A lone surrogate reads as U+FFFD, as <see cref="string.EnumerateRunes"/> does.</summary>
    private static Rune RuneAt(ReadOnlySpan<char> text, out int length)
    {
        if (Rune.DecodeFromUtf16(text, out var rune, out length) == OperationStatus.Done)
            return rune;

        length = 1;
        return Rune.ReplacementChar;
    }

    private static bool IsRegionalIndicator(Rune rune) => rune.Value is >= 0x1F1E6 and <= 0x1F1FF;

    private static bool IsWide(int codepoint) =>
        (codepoint >= 0x1100 && codepoint <= 0x115F) ||
        codepoint == 0x2329 || codepoint == 0x232A ||
        (codepoint >= 0x2E80 && codepoint <= 0xA4CF && codepoint != 0x303F) ||
        (codepoint >= 0xAC00 && codepoint <= 0xD7A3) ||
        (codepoint >= 0xF900 && codepoint <= 0xFAFF) ||
        (codepoint >= 0xFF00 && codepoint <= 0xFF60) ||
        (codepoint >= 0xFFE0 && codepoint <= 0xFFE6) ||
        (codepoint >= 0x1F300 && codepoint <= 0x1FAFF) ||
        (codepoint >= 0x20000 && codepoint <= 0x3FFFD);
}

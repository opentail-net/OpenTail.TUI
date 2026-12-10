namespace OpenTail.TUI.Core;

using System.Buffers;

/// <summary>
/// Display-width helper. Text is measured and cut by grapheme cluster, the unit a reader sees: a family emoji
/// (several code points joined by zero-width joiners) and a flag (two regional indicators) are each one cluster,
/// and a cluster takes the columns of its base character. A cluster that asks for emoji presentation with U+FE0F
/// takes two columns. Wide characters are the Unicode 15.1 East Asian Width W and F code points, so the columns
/// match what a terminal draws. Ambiguous-width characters take one column.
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

    /// <summary>The code points that take two columns: East_Asian_Width W or F in Unicode 15.1 (EastAsianWidth.txt), as sorted
    /// ranges. Every Emoji_Presentation=Yes code point in emoji-data.txt is in this set, except the regional indicators, which
    /// take one column alone and two as a pair (see <see cref="ClusterWidth"/>). Ambiguous width is one column.</summary>
    private static readonly (int First, int Last)[] WideRanges =
    [
        (0x1100, 0x115F),
        (0x231A, 0x231B),
        (0x2329, 0x232A),
        (0x23E9, 0x23EC),
        (0x23F0, 0x23F0),
        (0x23F3, 0x23F3),
        (0x25FD, 0x25FE),
        (0x2614, 0x2615),
        (0x2648, 0x2653),
        (0x267F, 0x267F),
        (0x2693, 0x2693),
        (0x26A1, 0x26A1),
        (0x26AA, 0x26AB),
        (0x26BD, 0x26BE),
        (0x26C4, 0x26C5),
        (0x26CE, 0x26CE),
        (0x26D4, 0x26D4),
        (0x26EA, 0x26EA),
        (0x26F2, 0x26F3),
        (0x26F5, 0x26F5),
        (0x26FA, 0x26FA),
        (0x26FD, 0x26FD),
        (0x2705, 0x2705),
        (0x270A, 0x270B),
        (0x2728, 0x2728),
        (0x274C, 0x274C),
        (0x274E, 0x274E),
        (0x2753, 0x2755),
        (0x2757, 0x2757),
        (0x2795, 0x2797),
        (0x27B0, 0x27B0),
        (0x27BF, 0x27BF),
        (0x2B1B, 0x2B1C),
        (0x2B50, 0x2B50),
        (0x2B55, 0x2B55),
        (0x2E80, 0x2E99),
        (0x2E9B, 0x2EF3),
        (0x2F00, 0x2FD5),
        (0x2FF0, 0x303E),
        (0x3041, 0x3096),
        (0x3099, 0x30FF),
        (0x3105, 0x312F),
        (0x3131, 0x318E),
        (0x3190, 0x31E3),
        (0x31EF, 0x321E),
        (0x3220, 0x3247),
        (0x3250, 0x4DBF),
        (0x4E00, 0xA48C),
        (0xA490, 0xA4C6),
        (0xA960, 0xA97C),
        (0xAC00, 0xD7A3),
        (0xF900, 0xFAFF),
        (0xFE10, 0xFE19),
        (0xFE30, 0xFE52),
        (0xFE54, 0xFE66),
        (0xFE68, 0xFE6B),
        (0xFF01, 0xFF60),
        (0xFFE0, 0xFFE6),
        (0x16FE0, 0x16FE4),
        (0x16FF0, 0x16FF1),
        (0x17000, 0x187F7),
        (0x18800, 0x18CD5),
        (0x18D00, 0x18D08),
        (0x1AFF0, 0x1AFF3),
        (0x1AFF5, 0x1AFFB),
        (0x1AFFD, 0x1AFFE),
        (0x1B000, 0x1B122),
        (0x1B132, 0x1B132),
        (0x1B150, 0x1B152),
        (0x1B155, 0x1B155),
        (0x1B164, 0x1B167),
        (0x1B170, 0x1B2FB),
        (0x1F004, 0x1F004),
        (0x1F0CF, 0x1F0CF),
        (0x1F18E, 0x1F18E),
        (0x1F191, 0x1F19A),
        (0x1F200, 0x1F202),
        (0x1F210, 0x1F23B),
        (0x1F240, 0x1F248),
        (0x1F250, 0x1F251),
        (0x1F260, 0x1F265),
        (0x1F300, 0x1F320),
        (0x1F32D, 0x1F335),
        (0x1F337, 0x1F37C),
        (0x1F37E, 0x1F393),
        (0x1F3A0, 0x1F3CA),
        (0x1F3CF, 0x1F3D3),
        (0x1F3E0, 0x1F3F0),
        (0x1F3F4, 0x1F3F4),
        (0x1F3F8, 0x1F43E),
        (0x1F440, 0x1F440),
        (0x1F442, 0x1F4FC),
        (0x1F4FF, 0x1F53D),
        (0x1F54B, 0x1F54E),
        (0x1F550, 0x1F567),
        (0x1F57A, 0x1F57A),
        (0x1F595, 0x1F596),
        (0x1F5A4, 0x1F5A4),
        (0x1F5FB, 0x1F64F),
        (0x1F680, 0x1F6C5),
        (0x1F6CC, 0x1F6CC),
        (0x1F6D0, 0x1F6D2),
        (0x1F6D5, 0x1F6D7),
        (0x1F6DC, 0x1F6DF),
        (0x1F6EB, 0x1F6EC),
        (0x1F6F4, 0x1F6FC),
        (0x1F7E0, 0x1F7EB),
        (0x1F7F0, 0x1F7F0),
        (0x1F90C, 0x1F93A),
        (0x1F93C, 0x1F945),
        (0x1F947, 0x1F9FF),
        (0x1FA70, 0x1FA7C),
        (0x1FA80, 0x1FA88),
        (0x1FA90, 0x1FABD),
        (0x1FABF, 0x1FAC5),
        (0x1FACE, 0x1FADB),
        (0x1FAE0, 0x1FAE8),
        (0x1FAF0, 0x1FAF8),
        (0x20000, 0x2FFFD),
        (0x30000, 0x3FFFD),
    ];

    private static bool IsWide(int codepoint)
    {
        var low = 0;
        var high = WideRanges.Length - 1;
        while (low <= high)
        {
            var middle = (low + high) / 2;
            var (first, last) = WideRanges[middle];
            if (codepoint < first)
                high = middle - 1;
            else if (codepoint > last)
                low = middle + 1;
            else
                return true;
        }

        return false;
    }
}

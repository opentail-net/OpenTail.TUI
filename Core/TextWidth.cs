namespace OpenTail.TUI.Core;

/// <summary>
/// Rune display-width helper. Wide-rune detection uses a coarse range check (CJK, Hangul,
/// fullwidth forms, common emoji blocks) rather than full Unicode East-Asian-Width data —
/// good enough for the ASCII/CJK-adjacent content FlightDeck actually renders; not a
/// complete Unicode width implementation.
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

    public static int MeasureText(string text)
    {
        var width = 0;
        foreach (var rune in text.EnumerateRunes())
            width += RuneWidth(rune);
        return width;
    }

    /// <summary>Truncates to at most <paramref name="maxWidth"/> display columns, appending
    /// <paramref name="ellipsis"/> if anything was cut. Measures by display width rather than
    /// <c>string.Length</c>, so a name containing CJK or emoji truncates to the same visual
    /// width as plain ASCII — the naive <c>.Length</c>-based truncation hand-rolled independently
    /// by several call sites does not.</summary>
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
        var sb = new StringBuilder();
        var width = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var w = RuneWidth(rune);
            if (width + w > budget)
                break;

            sb.Append(rune);
            width += w;
        }

        return sb.ToString() + ellipsis;
    }

    /// <summary>Truncates from the START, keeping the tail and prefixing <paramref name="ellipsis"/>
    /// if anything was cut — the counterpart to <see cref="Truncate"/> for "show me the end of this"
    /// display (e.g. a workspace path where the deepest folder matters most). Measures and cuts by
    /// display width, not <c>string.Length</c>/index slicing, so wide-rune text truncates to the
    /// same visual width as plain ASCII instead of risking an out-of-range slice.</summary>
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
        var runes = new List<Rune>();
        foreach (var rune in text.EnumerateRunes())
            runes.Add(rune);

        var sb = new StringBuilder();
        var width = 0;
        for (var i = runes.Count - 1; i >= 0; i--)
        {
            var w = RuneWidth(runes[i]);
            if (width + w > budget)
                break;

            sb.Insert(0, runes[i].ToString());
            width += w;
        }

        return ellipsis + sb.ToString();
    }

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

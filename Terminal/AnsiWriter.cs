namespace OpenTail.TUI.Terminal;

/// <summary>Turns a set of cell patches into the minimal ANSI needed to paint them: cursor moves
/// are skipped when a patch is immediately adjacent to the previous one on the same row, and SGR
/// (style) sequences are skipped when the style hasn't changed since the last patch written.</summary>
internal static class AnsiWriter
{
    private const string Esc = "";

    public static string BuildPatches(IReadOnlyList<CellPatch> patches)
    {
        if (patches.Count == 0)
            return string.Empty;

        var sorted = new List<CellPatch>(patches);
        sorted.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));

        var sb = new StringBuilder();
        var lastRow = -1;
        var lastCol = -1;
        Style? lastStyle = null;

        foreach (var patch in sorted)
        {
            if (patch.Cell.Rune == TextWidth.WideContinuation)
                continue;

            if (patch.Y != lastRow || patch.X != lastCol)
                sb.Append(Esc).Append('[').Append(patch.Y + 1).Append(';').Append(patch.X + 1).Append('H');

            if (lastStyle is null || !lastStyle.Value.Equals(patch.Cell.Style))
            {
                AppendStyle(sb, patch.Cell.Style);
                lastStyle = patch.Cell.Style;
            }

            // Control characters in text (ESC, BEL, ...) are drawn as blanks: written out as they are,
            // the terminal would read them as commands (clipboard writes, title changes, links).
            if (IsControl(patch.Cell.Rune))
            {
                sb.Append(' ');
            }
            else
            {
                sb.Append(patch.Cell.Rune.ToString());
                // Marks follow their base character so they stay attached to it. Only SetText puts marks on a cell,
                // and it never adds a control character.
                if (patch.Cell.Marks is { } marks)
                    sb.Append(marks);
            }

            lastRow = patch.Y;
            lastCol = patch.X + Math.Max(1, TextWidth.RuneWidth(patch.Cell.Rune));
        }

        sb.Append(Esc).Append("[0m");
        return sb.ToString();
    }

    private static bool IsControl(Rune rune) => Rune.GetUnicodeCategory(rune) == UnicodeCategory.Control;

    private static void AppendStyle(StringBuilder sb, Style style)
    {
        sb.Append(Esc).Append("[0m");
        if (style.Bold) sb.Append(Esc).Append("[1m");
        if (style.Dim) sb.Append(Esc).Append("[2m");
        if (style.Underline) sb.Append(Esc).Append("[4m");
        if (style.Reverse) sb.Append(Esc).Append("[7m");
        if (style.Foreground is { } fg) sb.Append(Esc).Append("[38;2;").Append(fg.R).Append(';').Append(fg.G).Append(';').Append(fg.B).Append('m');
        if (style.Background is { } bg) sb.Append(Esc).Append("[48;2;").Append(bg.R).Append(';').Append(bg.G).Append(';').Append(bg.B).Append('m');
    }
}

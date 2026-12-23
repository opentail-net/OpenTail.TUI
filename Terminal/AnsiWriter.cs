namespace OpenTail.TUI.Terminal;

/// <summary>How much colour the output may use. Chosen from the terminal profile: NO_COLOR gives <see cref="None"/>,
/// a terminal without 24-bit colour gets the 256-colour palette, and anything else gets full colour.</summary>
internal enum ColorMode
{
    None,
    Palette256,
    TrueColor,
}

/// <summary>Turns a set of cell patches into the minimal ANSI needed to paint them: cursor moves
/// are skipped when a patch is immediately adjacent to the previous one on the same row, and SGR
/// (style) sequences are skipped when the style hasn't changed since the last patch written.</summary>
internal static class AnsiWriter
{
    // ESC (U+001B) starts every control sequence. It is written as an escape, not a literal control character, so it
    // cannot disappear from the source the way a pasted one did in d897efd.
    private const string Esc = "\u001b";

    // The xterm 256-colour palette: a 6x6x6 colour cube (indices 16-231) and a grayscale ramp (232-255).
    private static readonly int[] CubeLevels = { 0, 95, 135, 175, 215, 255 };

    public static string BuildPatches(IReadOnlyList<CellPatch> patches, ColorMode colorMode = ColorMode.TrueColor)
    {
        var unusedRow = -1;
        var unusedColumn = -1;
        return Emit(patches, colorMode, relative: false, ref unusedRow, ref unusedColumn);
    }

    /// <summary>For the inline block. The screen position of the cursor is not known, only its place in the block, so every
    /// move is relative to where the cursor is. <paramref name="row"/> and <paramref name="column"/> are the cursor on entry
    /// and where it is left on exit.</summary>
    public static string BuildInlinePatches(IReadOnlyList<CellPatch> patches, ColorMode colorMode, ref int row, ref int column) =>
        Emit(patches, colorMode, relative: true, ref row, ref column);

    private static string Emit(IReadOnlyList<CellPatch> patches, ColorMode colorMode, bool relative, ref int row, ref int column)
    {
        if (patches.Count == 0)
            return string.Empty;

        var sorted = new List<CellPatch>(patches);
        sorted.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));

        var sb = new StringBuilder();
        var lastRow = relative ? row : -1;
        var lastCol = relative ? column : -1;
        Style? lastStyle = null;

        foreach (var patch in sorted)
        {
            if (patch.Cell.Rune == TextWidth.WideContinuation)
                continue;

            if (patch.Y != lastRow || patch.X != lastCol)
            {
                if (relative)
                    AppendRelativeMove(sb, patch.Y - lastRow, patch.X);
                else
                    sb.Append(Esc).Append('[').Append(patch.Y + 1).Append(';').Append(patch.X + 1).Append('H');
            }

            if (lastStyle is null || !lastStyle.Value.Equals(patch.Cell.Style))
            {
                AppendStyle(sb, patch.Cell.Style, colorMode);
                lastStyle = patch.Cell.Style;
            }

            // Control characters in text (ESC, BEL, ...) are drawn as blanks: written out as they are,
            // the terminal would read them as commands (clipboard writes, title changes, links).
            var cellWidth = 1;
            if (IsControl(patch.Cell.Rune) || TextWidth.IsDirectionalControl(patch.Cell.Rune))
            {
                sb.Append(' ');
            }
            else
            {
                sb.Append(patch.Cell.Rune.ToString());
                // Public cells can carry arbitrary marks. Keep terminal controls out of these too.
                var marks = patch.Cell.Marks;
                if (!string.IsNullOrEmpty(marks))
                {
                    marks = TextWidth.ForDisplay(marks);
                    if (marks.Any(char.IsControl))
                        marks = string.Concat(marks.Where(c => !char.IsControl(c)));
                    sb.Append(marks);
                }
                cellWidth = string.IsNullOrEmpty(marks)
                    ? TextWidth.RuneWidth(patch.Cell.Rune)
                    : TextWidth.ClusterWidth((patch.Cell.Rune.ToString() + marks).AsSpan());
            }

            // The cell's width is its whole cluster, so a glyph made of a base character and a variation selector,
            // or a joined sequence, advances the cursor by the columns the terminal will actually use. A cell with no
            // marks is measured from its rune alone, which keeps the common case free of string concatenation.
            lastRow = patch.Y;
            lastCol = patch.X + Math.Max(1, cellWidth);
        }

        sb.Append(Esc).Append("[0m");
        row = lastRow;
        column = lastCol;
        return sb.ToString();
    }

    /// <summary>Moves the cursor <paramref name="rows"/> rows down (negative is up), then to column <paramref name="x"/>.</summary>
    private static void AppendRelativeMove(StringBuilder sb, int rows, int x)
    {
        if (rows < 0)
            sb.Append(Esc).Append('[').Append(-rows).Append('A');
        else if (rows > 0)
            sb.Append(Esc).Append('[').Append(rows).Append('B');

        sb.Append(Esc).Append('[').Append(x + 1).Append('G');
    }

    /// <summary>The palette index closest to <paramref name="color"/>, taken from the colour cube or the grayscale
    /// ramp, whichever is nearer.</summary>
    internal static int NearestPaletteIndex(Color color)
    {
        var r = NearestLevel(color.R);
        var g = NearestLevel(color.G);
        var b = NearestLevel(color.B);
        var cubeIndex = 16 + (36 * r) + (6 * g) + b;
        var cube = (CubeLevels[r], CubeLevels[g], CubeLevels[b]);

        var average = (color.R + color.G + color.B) / 3;
        var grayStep = Math.Clamp((int)Math.Round((average - 8) / 10.0), 0, 23);
        var gray = 8 + (10 * grayStep);
        var grayIndex = 232 + grayStep;

        return DistanceSquared(color, cube) <= DistanceSquared(color, (gray, gray, gray)) ? cubeIndex : grayIndex;
    }

    private static int NearestLevel(byte value)
    {
        var best = 0;
        for (var i = 1; i < CubeLevels.Length; i++)
        {
            if (Math.Abs(value - CubeLevels[i]) < Math.Abs(value - CubeLevels[best]))
                best = i;
        }

        return best;
    }

    private static int DistanceSquared(Color color, (int R, int G, int B) other)
    {
        var dr = color.R - other.R;
        var dg = color.G - other.G;
        var db = color.B - other.B;
        return (dr * dr) + (dg * dg) + (db * db);
    }

    private static bool IsControl(Rune rune) => Rune.GetUnicodeCategory(rune) == UnicodeCategory.Control;

    private static void AppendStyle(StringBuilder sb, Style style, ColorMode colorMode)
    {
        sb.Append(Esc).Append("[0m");
        if (style.Bold) sb.Append(Esc).Append("[1m");
        if (style.Dim) sb.Append(Esc).Append("[2m");
        if (style.Underline) sb.Append(Esc).Append("[4m");
        if (style.Reverse) sb.Append(Esc).Append("[7m");

        if (colorMode == ColorMode.None)
            return;

        if (style.Foreground is { } fg) AppendColor(sb, 38, fg, colorMode);
        if (style.Background is { } bg) AppendColor(sb, 48, bg, colorMode);
    }

    private static void AppendColor(StringBuilder sb, int layer, Color color, ColorMode colorMode)
    {
        if (colorMode == ColorMode.TrueColor)
        {
            sb.Append(Esc).Append('[').Append(layer).Append(";2;").Append(color.R).Append(';').Append(color.G).Append(';').Append(color.B).Append('m');
        }
        else
        {
            sb.Append(Esc).Append('[').Append(layer).Append(";5;").Append(NearestPaletteIndex(color)).Append('m');
        }
    }
}

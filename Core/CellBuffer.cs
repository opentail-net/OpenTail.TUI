namespace OpenTail.TUI.Core;

public readonly record struct CellPatch(int X, int Y, Cell Cell);

/// <summary>
/// The paint target. Widgets draw into a <see cref="CellBuffer"/> fresh every frame
/// (immediate-mode style); the renderer then diffs the new buffer against the previously
/// painted one and writes only the cells that changed. This is what makes redraw
/// flicker-free without any manual "clear vs. move-cursor-home" bookkeeping in caller code.
/// </summary>
public sealed class CellBuffer
{
    private readonly Cell[] _cells;

    public int Width { get; }
    public int Height { get; }

    public CellBuffer(int width, int height)
    {
        Width = Math.Max(0, width);
        Height = Math.Max(0, height);
        _cells = new Cell[Width * Height];
        Array.Fill(_cells, Cell.Empty);
    }

    /// <summary>Cell at (x, y). Coordinates outside the buffer read as <see cref="Cell.Empty"/> and
    /// writes outside it are ignored. (An out-of-range x used to wrap into the next row.)</summary>
    public Cell this[int x, int y]
    {
        get => InBounds(x, y) ? _cells[(y * Width) + x] : Cell.Empty;
        set
        {
            if (InBounds(x, y))
                _cells[(y * Width) + x] = value;
        }
    }

    private bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

    public void Clear() => Array.Fill(_cells, Cell.Empty);

    /// <summary>
    /// Copies <paramref name="source"/> into this buffer with its top-left cell placed at
    /// <paramref name="destination"/>. The copy is clipped to this buffer's bounds.
    /// Empty cells are copied too, so a child surface can fully repaint its assigned area.
    /// </summary>
    public void Blit(CellBuffer source, Rect destination)
    {
        if (source.Width <= 0 || source.Height <= 0 || destination.Width <= 0 || destination.Height <= 0)
            return;

        var width = Math.Min(source.Width, destination.Width);
        var height = Math.Min(source.Height, destination.Height);

        for (var y = 0; y < height; y++)
        {
            var targetY = destination.Y + y;
            if (targetY < 0 || targetY >= Height)
                continue;

            for (var x = 0; x < width; x++)
            {
                var targetX = destination.X + x;
                if (targetX < 0 || targetX >= Width)
                    continue;

                this[targetX, targetY] = source[x, y];
            }
        }
    }

    public void SetCell(int x, int y, Rune rune, Style style)
    {
        if (!InBounds(x, y))
            return;

        // Overwriting the right half of a wide glyph would leave its left half on screen, so the
        // new cell would be drawn over half a glyph. Blank the left half so the terminal repaints it.
        if (this[x, y].Rune == TextWidth.WideContinuation && rune != TextWidth.WideContinuation && x > 0)
            this[x - 1, y] = this[x - 1, y] with { Rune = new Rune(' ') };

        // The mirror case: a narrow rune over the left half of a wide glyph leaves its right half behind as a
        // continuation that nothing draws, so the buffer would describe a glyph that is no longer there. The right half
        // is blanked instead, and the next diff repaints it.
        if (rune != TextWidth.WideContinuation && TextWidth.RuneWidth(rune) != 2 && x + 1 < Width &&
            this[x + 1, y].Rune == TextWidth.WideContinuation)
            this[x + 1, y] = this[x + 1, y] with { Rune = new Rune(' ') };

        this[x, y] = new Cell(rune, style);
    }

    /// <summary>Writes one grapheme cluster at (<paramref name="x"/>, <paramref name="y"/>) as one glyph: its base character
    /// in the cell, the rest of the cluster as marks, and a continuation cell after a two-column glyph. The caller keeps
    /// the glyph inside its own area. Returns the columns the cluster takes, which is 0 for a cluster with no width.</summary>
    public int SetCluster(int x, int y, string cluster, Style style)
    {
        var width = TextWidth.ClusterWidth(cluster);
        if (width == 0)
            return 0;

        var (baseRune, marks) = TextWidth.SplitCluster(cluster);
        SetCell(x, y, baseRune, style);
        if (marks.Length > 0 && InBounds(x, y))
            this[x, y] = this[x, y] with { Marks = marks };

        if (width == 2)
            SetCell(x + 1, y, TextWidth.WideContinuation, style);

        return width;
    }

    public void SetText(int x, int y, string text, Style style, int maxWidth, TextOverflow overflow = TextOverflow.Clip)
    {
        if (y < 0 || y >= Height || maxWidth <= 0 || string.IsNullOrEmpty(text))
            return;

        // Pre-truncate through the one canonical truncation algorithm (display-width aware,
        // reserves space for "…" only when it actually fits) rather than re-deriving the same
        // logic here — the render loop below then just draws whatever came back, exactly as it
        // always did for the Clip case.
        if (overflow == TextOverflow.Ellipsis)
            text = TextWidth.Truncate(text, maxWidth);

        var column = x;
        var consumed = 0;
        var lastBase = -1; // column of the last character written, which zero-width runes attach to

        // Text is walked by grapheme cluster, so a joined emoji or a flag is drawn as one glyph and never split. The walk
        // uses spans, so plain text does not allocate a string for each character.
        var source = TextWidth.ForDisplay(text);
        var index = 0;
        while (index < source.Length)
        {
            var length = TextWidth.NextClusterLength(source, index);
            var cluster = source.AsSpan(index, length);
            index += length;

            var width = TextWidth.ClusterWidth(cluster);
            if (width == 0)
            {
                // A cluster with no width (a lone combining mark) belongs to the cell before it, so it is kept there
                // instead of being dropped: dropping it changed the text ("e" + U+0301 lost the accent).
                if (lastBase >= 0)
                {
                    var baseCell = this[lastBase, y];
                    this[lastBase, y] = baseCell with { Marks = (baseCell.Marks ?? string.Empty) + cluster.ToString() };
                }

                continue;
            }

            if (consumed + width > maxWidth)
                break;

            // Stop at the right edge; never draw half of a wide glyph there.
            if (column + width > Width)
                break;

            if (column >= 0)
            {
                // The base rune is the cell's rune. The rest of the cluster (joined emoji, combining marks, variation
                // selectors, zero-width prefixes) stays on the cell as marks, so the terminal draws it as one glyph.
                var (baseRune, marks) = TextWidth.SplitCluster(cluster);
                SetCell(column, y, baseRune, style);
                if (marks.Length > 0)
                    this[column, y] = this[column, y] with { Marks = marks };
                lastBase = column;
                if (width == 2)
                    SetCell(column + 1, y, TextWidth.WideContinuation, style);
            }
            else if (column + width > 0)
            {
                // A wide glyph straddling the left edge: only its right half is visible, and that half
                // cannot show the glyph, so the visible cell is blanked.
                SetCell(0, y, new Rune(' '), style);
            }

            column += width;
            consumed += width;
        }
    }

    /// <summary>Cells that differ from <paramref name="previous"/>. A size mismatch (e.g. after
    /// a terminal resize) is treated as every cell having changed.</summary>
    public IReadOnlyList<CellPatch> Diff(CellBuffer previous)
    {
        var patches = new List<CellPatch>();
        var fullRepaint = previous.Width != Width || previous.Height != Height;

        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var cell = this[x, y];
                if (!fullRepaint && cell.Equals(previous[x, y]))
                    continue;

                patches.Add(new CellPatch(x, y, cell));
            }
        }

        return patches;
    }
}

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

    public Cell this[int x, int y]
    {
        get => _cells[(y * Width) + x];
        set => _cells[(y * Width) + x] = value;
    }

    public void Clear() => Array.Fill(_cells, Cell.Empty);

    public void SetCell(int x, int y, Rune rune, Style style)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            return;

        this[x, y] = new Cell(rune, style);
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

        foreach (var rune in text.EnumerateRunes())
        {
            var width = TextWidth.RuneWidth(rune);
            if (width == 0)
                continue;

            if (consumed + width > maxWidth)
                break;

            if (column < 0 || column + width > Width)
                break;

            SetCell(column, y, rune, style);
            if (width == 2)
                SetCell(column + 1, y, TextWidth.WideContinuation, style);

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

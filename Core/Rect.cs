namespace OpenTail.TUI.Core;

public readonly record struct Rect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;

    public Rect Inset(int amount) => Inset(amount, amount);

    public Rect Inset(int horizontal, int vertical) => new(
        X + horizontal,
        Y + vertical,
        Math.Max(0, Width - (horizontal * 2)),
        Math.Max(0, Height - (vertical * 2)));

    /// <summary>Splits off <paramref name="firstHeight"/> rows from the top; the remainder is returned as <c>Remainder</c>.</summary>
    public (Rect First, Rect Remainder) SplitRows(int firstHeight)
    {
        var height = Math.Max(0, Height);
        firstHeight = Math.Clamp(firstHeight, 0, height);
        return (new Rect(X, Y, Width, firstHeight),
                new Rect(X, Y + firstHeight, Width, height - firstHeight));
    }

    /// <summary>Splits off <paramref name="firstWidth"/> columns from the left; the remainder is returned as <c>Remainder</c>.</summary>
    public (Rect First, Rect Remainder) SplitColumns(int firstWidth)
    {
        var width = Math.Max(0, Width);
        firstWidth = Math.Clamp(firstWidth, 0, width);
        return (new Rect(X, Y, firstWidth, Height),
                new Rect(X + firstWidth, Y, width - firstWidth, Height));
    }
}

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
        firstHeight = Math.Clamp(firstHeight, 0, Height);
        return (new Rect(X, Y, Width, firstHeight),
                new Rect(X, Y + firstHeight, Width, Height - firstHeight));
    }

    /// <summary>Splits off <paramref name="firstWidth"/> columns from the left; the remainder is returned as <c>Remainder</c>.</summary>
    public (Rect First, Rect Remainder) SplitColumns(int firstWidth)
    {
        firstWidth = Math.Clamp(firstWidth, 0, Width);
        return (new Rect(X, Y, firstWidth, Height),
                new Rect(X + firstWidth, Y, Width - firstWidth, Height));
    }
}

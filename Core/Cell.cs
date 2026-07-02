namespace OpenTail.TUI.Core;

public readonly record struct Cell(Rune Rune, Style Style)
{
    public static readonly Cell Empty = new(new Rune(' '), Style.Default);
}

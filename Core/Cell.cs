namespace OpenTail.TUI.Core;

/// <summary>One character cell. <paramref name="Marks"/> holds zero-width runes (combining accents, Thai or
/// Devanagari vowel signs, variation selectors) that belong to <see cref="Rune"/>, so they are drawn after it.</summary>
public readonly record struct Cell(Rune Rune, Style Style, string? Marks = null)
{
    public static readonly Cell Empty = new(new Rune(' '), Style.Default);
}

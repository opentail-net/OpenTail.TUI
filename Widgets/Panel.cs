namespace OpenTail.TUI.Widgets;

using System;
using System.Text;
using OpenTail.TUI.Core;

public enum BorderType
{
    Rounded,
    Square,
    Double,
    Heavy,
    Ascii
}

public enum TitleAlignment
{
    Left,
    Center,
    Right
}

public sealed class Panel(
    string? title = null,
    BorderType borderType = BorderType.Rounded,
    TitleAlignment titleAlignment = TitleAlignment.Left,
    Style borderStyle = default,
    Style? titleStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width < 2 || area.Height < 2)
            return;

        char[] runes = borderType switch
        {
            BorderType.Square => new[] { '┌', '┐', '└', '┘', '─', '│' },
            BorderType.Double => new[] { '╔', '╗', '╚', '╝', '═', '║' },
            BorderType.Heavy => new[] { '┏', '┓', '┗', '┛', '━', '┃' },
            BorderType.Ascii => new[] { '+', '+', '+', '+', '-', '|' },
            BorderType.Rounded or _ => new[] { '╭', '╮', '╰', '╯', '─', '│' }
        };

        buffer.SetCell(area.X, area.Y, new Rune(runes[0]), borderStyle);
        buffer.SetCell(area.Right - 1, area.Y, new Rune(runes[1]), borderStyle);
        buffer.SetCell(area.X, area.Bottom - 1, new Rune(runes[2]), borderStyle);
        buffer.SetCell(area.Right - 1, area.Bottom - 1, new Rune(runes[3]), borderStyle);

        for (var x = area.X + 1; x < area.Right - 1; x++)
        {
            buffer.SetCell(x, area.Y, new Rune(runes[4]), borderStyle);
            buffer.SetCell(x, area.Bottom - 1, new Rune(runes[4]), borderStyle);
        }

        for (var y = area.Y + 1; y < area.Bottom - 1; y++)
        {
            buffer.SetCell(area.X, y, new Rune(runes[5]), borderStyle);
            buffer.SetCell(area.Right - 1, y, new Rune(runes[5]), borderStyle);
        }

        if (!string.IsNullOrEmpty(title) && area.Width > 4)
        {
            var paddedTitle = $" {title} ";
            var titleWidth = TextWidth.MeasureText(paddedTitle);
            
            if (titleWidth > area.Width - 2)
            {
                // Truncate by display width. Cutting by string index breaks on wide characters,
                // which take two columns per character.
                paddedTitle = TextWidth.Truncate(paddedTitle, area.Width - 2, string.Empty);
                titleWidth = TextWidth.MeasureText(paddedTitle);
            }

            var titleX = titleAlignment switch
            {
                TitleAlignment.Center => area.X + (area.Width - titleWidth) / 2,
                TitleAlignment.Right => area.Right - titleWidth - 1,
                TitleAlignment.Left or _ => area.X + 1
            };

            buffer.SetText(titleX, area.Y, paddedTitle, titleStyle ?? borderStyle, titleWidth);
        }
    }

    /// <summary>The content area inside a panel's border.</summary>
    public static Rect Inner(Rect area) => area.Inset(1);
}

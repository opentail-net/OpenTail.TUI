namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Linq;

public readonly record struct PasteSummary(
    string Text,
    int LineCount,
    int CharacterCount,
    bool HasTrailingNewLine)
{
    public static PasteSummary FromText(string? text)
    {
        text ??= string.Empty;
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var hasTrailingNewLine = normalized.EndsWith('\n');
        var lineCount = normalized.Length == 0 ? 0 : normalized.Count(c => c == '\n') + (hasTrailingNewLine ? 0 : 1);

        return new PasteSummary(normalized, lineCount, normalized.Length, hasTrailingNewLine);
    }

    public IReadOnlyList<string> TakeRows(int rowLimit)
    {
        if (rowLimit <= 0 || Text.Length == 0)
            return Array.Empty<string>();

        var lines = Text.Split('\n');
        var available = HasTrailingNewLine && lines.Length > 0 ? lines.Length - 1 : lines.Length;
        var take = Math.Min(rowLimit, available);
        var rows = new string[take];

        for (var i = 0; i < take; i++)
            rows[i] = lines[i];

        return rows;
    }
}

public sealed class PastePreview(
    PasteSummary paste,
    Theme theme,
    int previewRowLimit = 6,
    string title = "Paste")
    : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var header = BuildHeader(paste, title);
        buffer.SetText(area.X, area.Y, header, theme.Primary.WithBold(), area.Width, TextOverflow.Ellipsis);

        if (area.Height == 1)
            return;

        var lineArea = new Rect(area.X, area.Y + 1, area.Width, area.Height - 1);

        // Rows available to the preview: up to previewRowLimit lines, as MeasureHeight counts them.
        var lines = paste.TakeRows(Math.Max(0, previewRowLimit));
        var textRows = Math.Min(lines.Count, lineArea.Height);

        // The "… N more lines" row is drawn only when lines are actually hidden, and it needs a row of its own.
        // It used to be reserved unconditionally, so a one-line paste in a two-row area showed only the "more" line.
        var hidden = paste.LineCount - textRows;
        if (hidden > 0 && textRows == lineArea.Height && textRows > 0)
        {
            textRows--;
            hidden = paste.LineCount - textRows;
        }

        var y = lineArea.Y;
        for (var i = 0; i < textRows; i++)
        {
            buffer.SetText(lineArea.X, y, "│ ", theme.Muted, Math.Min(2, lineArea.Width));
            if (lineArea.Width > 2)
                buffer.SetText(lineArea.X + 2, y, lines[i], theme.Text, lineArea.Width - 2, TextOverflow.Ellipsis);

            y++;
        }

        if (hidden > 0 && y < lineArea.Bottom)
        {
            var suffix = hidden == 1 ? "1 more line" : $"{hidden} more lines";
            buffer.SetText(lineArea.X, y, $"… {suffix}", theme.Muted, lineArea.Width, TextOverflow.Ellipsis);
        }
    }

    public static int MeasureHeight(PasteSummary paste, int previewRowLimit = 6)
    {
        if (paste.CharacterCount == 0)
            return 1;

        var visibleRows = paste.TakeRows(Math.Max(0, previewRowLimit)).Count;
        var overflowLine = paste.LineCount > visibleRows ? 1 : 0;
        return 1 + visibleRows + overflowLine;
    }

    private static string BuildHeader(PasteSummary paste, string title)
    {
        if (paste.CharacterCount == 0)
            return $"{title}: empty";

        var lineText = paste.LineCount == 1 ? "1 line" : $"{paste.LineCount} lines";
        var charText = paste.CharacterCount == 1 ? "1 char" : $"{paste.CharacterCount} chars";
        return $"{title}: {lineText}, {charText}";
    }
}

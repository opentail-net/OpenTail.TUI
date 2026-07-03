namespace OpenTail.TUI.Widgets;

using System;
using System.Text.RegularExpressions;
using OpenTail.TUI.Core;

public sealed class MarkdownBlock(
    string markdownText,
    Style defaultStyle = default,
    Style? headerStyle = null,
    Style? boldStyle = null,
    Style? listStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || string.IsNullOrEmpty(markdownText))
            return;

        var hStyle = headerStyle ?? defaultStyle.WithBold().WithForeground(Color.Cyan);
        var bStyle = boldStyle ?? defaultStyle.WithBold();
        var lStyle = listStyle ?? defaultStyle.WithForeground(Color.Yellow);

        var lines = markdownText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        int currentY = area.Y;

        foreach (var line in lines)
        {
            if (currentY >= area.Bottom) break;

            if (line.StartsWith("#"))
            {
                // Header
                buffer.SetText(area.X, currentY, line, hStyle, area.Width);
            }
            else if (line.TrimStart().StartsWith("- "))
            {
                // List item
                int indent = line.IndexOf("-");
                buffer.SetText(area.X + indent, currentY, "-", lStyle, 1);
                var text = line.Substring(indent + 1).TrimStart();
                RenderInline(buffer, area.X + indent + 2, currentY, area.Right, text, defaultStyle, bStyle);
            }
            else
            {
                // Normal text
                RenderInline(buffer, area.X, currentY, area.Right, line, defaultStyle, bStyle);
            }
            currentY++;
        }
    }

    private void RenderInline(CellBuffer buffer, int x, int y, int maxRight, string text, Style normal, Style bold)
    {
        var parts = Regex.Split(text, @"(\*\*.*?\*\*)");
        int currentX = x;

        foreach (var part in parts)
        {
            if (currentX >= maxRight) break;

            if (part.StartsWith("**") && part.EndsWith("**") && part.Length >= 4)
            {
                var content = part.Substring(2, part.Length - 4);
                var remaining = maxRight - currentX;
                buffer.SetText(currentX, y, content, bold, remaining);
                currentX += Math.Min(remaining, TextWidth.MeasureText(content));
            }
            else
            {
                var remaining = maxRight - currentX;
                buffer.SetText(currentX, y, part, normal, remaining);
                currentX += Math.Min(remaining, TextWidth.MeasureText(part));
            }
        }
    }
}

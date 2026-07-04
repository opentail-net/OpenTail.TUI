namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

/// <summary>Pretty-prints an exception the way Spectre.Console's exception renderer does: a
/// bold type+message header, then each stack frame with the method dimmed and its
/// <c>in file:line</c> suffix (if present) picked out in a distinct color.</summary>
public sealed class ExceptionView(
    Exception exception,
    Style defaultStyle = default,
    Style? typeStyle = null,
    Style? frameStyle = null,
    Style? locationStyle = null) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var tStyle = typeStyle ?? defaultStyle.WithForeground(Color.Red).WithBold();
        var fStyle = frameStyle ?? defaultStyle.WithDim();
        var lStyle = locationStyle ?? defaultStyle.WithForeground(Color.Cyan);

        var currentY = area.Y;

        var header = $"{exception.GetType().Name}: {exception.Message}";
        buffer.SetText(area.X, currentY, header, tStyle, area.Width);
        currentY++;

        var frames = (exception.StackTrace ?? string.Empty)
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);

        foreach (var frame in frames)
        {
            if (currentY >= area.Bottom)
                break;

            var trimmed = frame.TrimStart();
            var inIndex = trimmed.LastIndexOf(" in ", StringComparison.Ordinal);

            var spans = inIndex < 0
                ? new List<Span> { new(trimmed, fStyle) }
                : new List<Span>
                {
                    new(trimmed[..inIndex], fStyle),
                    new(trimmed[inIndex..(inIndex + 4)], fStyle),
                    new(trimmed[(inIndex + 4)..], lStyle),
                };

            InlineText.Render(buffer, area.X + 2, currentY, area.Right, spans);
            currentY++;
        }
    }
}

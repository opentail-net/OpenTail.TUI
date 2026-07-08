namespace OpenTail.TUI.Widgets;

public enum TranscriptRole
{
    System,
    User,
    Assistant,
    Tool,
    Error,
}

public readonly record struct TranscriptEntry(
    TranscriptRole Role,
    string Text,
    string? Title = null,
    bool Collapsed = false);

public sealed class TranscriptView(
    IReadOnlyList<TranscriptEntry> entries,
    ViewportState state,
    Theme theme,
    bool showScrollbar = true) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || entries.Count == 0)
            return;

        var textWidth = showScrollbar ? area.Width - 1 : area.Width;
        if (textWidth <= 0)
            return;

        var lines = BuildLines(entries, textWidth, theme);
        var maxOffset = Math.Max(0, lines.Count - area.Height);
        var offset = Math.Clamp(state.Offset, 0, maxOffset);
        var visibleRows = Math.Min(area.Height, lines.Count - offset);

        for (var row = 0; row < visibleRows; row++)
        {
            var line = lines[offset + row];
            buffer.SetText(area.X, area.Y + row, line.Text, line.Style, textWidth, TextOverflow.Ellipsis);
        }

        if (showScrollbar && lines.Count > area.Height)
        {
            new Scrollbar(lines.Count, area.Height, offset, theme.Muted, theme.Accent)
                .Render(new Rect(area.Right - 1, area.Y, 1, area.Height), buffer);
        }
    }

    public static int MeasureHeight(IReadOnlyList<TranscriptEntry> entries, int width, bool showScrollbar = true)
    {
        var textWidth = showScrollbar ? width - 1 : width;
        if (textWidth <= 0 || entries.Count == 0)
            return 0;

        return BuildLines(entries, textWidth, Theme.Dark).Count;
    }

    private static IReadOnlyList<TranscriptLine> BuildLines(IReadOnlyList<TranscriptEntry> entries, int width, Theme theme)
    {
        var lines = new List<TranscriptLine>();
        var bodyWidth = Math.Max(0, width - 2);

        foreach (var entry in entries)
        {
            if (lines.Count > 0)
                lines.Add(new TranscriptLine(string.Empty, theme.Text));

            var header = entry.Title is null ? RoleLabel(entry.Role) : $"{RoleLabel(entry.Role)}: {entry.Title}";
            lines.Add(new TranscriptLine(header, HeaderStyle(entry.Role, theme)));

            if (entry.Collapsed)
            {
                lines.Add(new TranscriptLine("  ...", theme.Muted));
                continue;
            }

            var wrapped = new TextBudget(bodyWidth, 1).WrapWordsToWidth(entry.Text);
            foreach (var bodyLine in wrapped)
                lines.Add(new TranscriptLine("  " + bodyLine, BodyStyle(entry.Role, theme)));
        }

        return lines;
    }

    private static string RoleLabel(TranscriptRole role) => role switch
    {
        TranscriptRole.Assistant => "Assistant",
        TranscriptRole.Tool => "Tool",
        TranscriptRole.Error => "Error",
        TranscriptRole.System => "System",
        _ => "User",
    };

    private static Style HeaderStyle(TranscriptRole role, Theme theme) => role switch
    {
        TranscriptRole.User => theme.Primary.WithBold(),
        TranscriptRole.Assistant => theme.Accent.WithBold(),
        TranscriptRole.Tool => theme.Meta.WithBold(),
        TranscriptRole.Error => theme.Error.WithBold(),
        TranscriptRole.System => theme.Muted.WithBold(),
        _ => theme.Text.WithBold(),
    };

    private static Style BodyStyle(TranscriptRole role, Theme theme) => role switch
    {
        TranscriptRole.Tool => theme.Meta,
        TranscriptRole.Error => theme.Error,
        TranscriptRole.System => theme.Muted,
        _ => theme.Text,
    };

    private readonly record struct TranscriptLine(string Text, Style Style);
}

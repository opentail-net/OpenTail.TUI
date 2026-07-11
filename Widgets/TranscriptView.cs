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
    bool showScrollbar = true,
    double glowPhase = 0,
    bool showDisclosureControls = false) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || entries.Count == 0)
            return;

        var textWidth = showScrollbar ? area.Width - 1 : area.Width;
        if (textWidth <= 0)
            return;

        var lines = BuildLines(entries, textWidth, theme, showDisclosureControls);
        var maxOffset = Math.Max(0, lines.Count - area.Height);
        var offset = Math.Clamp(state.Offset, 0, maxOffset);
        var visibleRows = Math.Min(area.Height, lines.Count - offset);

        for (var row = 0; row < visibleRows; row++)
        {
            var line = lines[offset + row];
            var style = line.Text == "  Thinking..."
                ? VisualEffects.Glow(theme.Muted.Foreground ?? Color.Gray, theme.Primary.Foreground ?? Color.Blue, glowPhase, speed: 1.2).WithBold()
                : line.Style;
            buffer.SetText(area.X, area.Y + row, line.Text, style, textWidth, TextOverflow.Ellipsis);
        }

        if (showScrollbar && lines.Count > area.Height)
        {
            new Scrollbar(lines.Count, area.Height, offset, theme.Muted, theme.Accent)
                .Render(new Rect(area.Right - 1, area.Y, 1, area.Height), buffer);
        }
    }

    public static int MeasureHeight(
        IReadOnlyList<TranscriptEntry> entries,
        int width,
        bool showScrollbar = true,
        bool showDisclosureControls = false)
    {
        var textWidth = showScrollbar ? width - 1 : width;
        if (textWidth <= 0 || entries.Count == 0)
            return 0;

        return BuildLines(entries, textWidth, Theme.Dark, showDisclosureControls).Count;
    }

    public static int? HitTest(
        Rect area,
        IReadOnlyList<TranscriptEntry> entries,
        ViewportState state,
        int clickX,
        int clickY,
        bool showScrollbar = true,
        bool showDisclosureControls = false)
    {
        if (area.Width <= 0 || area.Height <= 0 || entries.Count == 0)
            return null;
        if (clickX < area.X || clickX >= area.Right || clickY < area.Y || clickY >= area.Bottom)
            return null;

        var textWidth = showScrollbar ? area.Width - 1 : area.Width;
        if (textWidth <= 0)
            return null;

        if (showScrollbar && clickX == area.Right - 1)
            return null;

        var lines = BuildLines(entries, textWidth, Theme.Dark, showDisclosureControls);
        var maxOffset = Math.Max(0, lines.Count - area.Height);
        var offset = Math.Clamp(state.Offset, 0, maxOffset);
        var lineIndex = offset + (clickY - area.Y);
        return lineIndex >= 0 && lineIndex < lines.Count ? lines[lineIndex].EntryIndex : null;
    }

    private static IReadOnlyList<TranscriptLine> BuildLines(
        IReadOnlyList<TranscriptEntry> entries,
        int width,
        Theme theme,
        bool showDisclosureControls)
    {
        var lines = new List<TranscriptLine>();
        var bodyWidth = Math.Max(0, width - 2);

        for (var entryIndex = 0; entryIndex < entries.Count; entryIndex++)
        {
            var entry = entries[entryIndex];
            if (lines.Count > 0)
                lines.Add(new TranscriptLine(string.Empty, theme.Text, null));

            var header = EntryHeader(entry, showDisclosureControls);
            lines.Add(new TranscriptLine(header, HeaderStyle(entry.Role, theme), entryIndex));

            if (entry.Collapsed)
            {
                lines.Add(new TranscriptLine("  ...", theme.Muted, entryIndex));
                continue;
            }

            var wrapped = new TextBudget(bodyWidth, 1).WrapWordsToWidth(entry.Text);
            foreach (var bodyLine in wrapped)
                lines.Add(new TranscriptLine("  " + bodyLine, BodyStyle(entry.Role, theme), entryIndex));
        }

        return lines;
    }

    private static string EntryHeader(TranscriptEntry entry, bool showDisclosureControls)
    {
        var roleLabel = RoleLabel(entry.Role);
        var disclosure = showDisclosureControls
            ? entry.Collapsed ? "▸ " : "▾ "
            : "";

        if (string.IsNullOrWhiteSpace(entry.Title))
            return disclosure + roleLabel;

        if (entry.Role == TranscriptRole.User &&
            string.Equals(entry.Title, roleLabel, StringComparison.OrdinalIgnoreCase))
        {
            return disclosure + roleLabel;
        }

        if (entry.Role == TranscriptRole.Assistant)
            return disclosure + entry.Title;

        return $"{disclosure}{roleLabel}: {entry.Title}";
    }

    private static string RoleLabel(TranscriptRole role) => role switch
    {
        TranscriptRole.Assistant => "Assistant",
        TranscriptRole.Tool => "Tool",
        TranscriptRole.Error => "Error",
        TranscriptRole.System => "System",
        _ => "You",
    };

    private static Style HeaderStyle(TranscriptRole role, Theme theme) => role switch
    {
        TranscriptRole.User => theme.Warning.WithBold(),
        TranscriptRole.Assistant => theme.Warning.WithBold(),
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

    private readonly record struct TranscriptLine(string Text, Style Style, int? EntryIndex);
}

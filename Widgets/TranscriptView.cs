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
    bool Collapsed = false,
    bool IsThinkingPlaceholder = false);

public sealed class TranscriptView(
    IReadOnlyList<TranscriptEntry> entries,
    ViewportState state,
    Theme theme,
    bool showScrollbar = true,
    double glowPhase = 0,
    bool showDisclosureControls = false,
    bool timelineStyle = false) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || entries.Count == 0)
            return;

        var textWidth = showScrollbar ? area.Width - 1 : area.Width;
        if (textWidth <= 0)
            return;

        var lines = BuildLines(entries, textWidth, theme, showDisclosureControls, timelineStyle);
        var maxOffset = Math.Max(0, lines.Count - area.Height);
        var offset = Math.Clamp(state.Offset, 0, maxOffset);
        var visibleRows = Math.Min(area.Height, lines.Count - offset);

        for (var row = 0; row < visibleRows; row++)
        {
            var line = lines[offset + row];
            var style = line.Glow
                ? VisualEffects.Glow(new Color(56, 189, 248), new Color(240, 240, 255), glowPhase, speed: 1.2).WithBold()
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
        bool showDisclosureControls = false,
        bool timelineStyle = false)
    {
        var textWidth = showScrollbar ? width - 1 : width;
        if (textWidth <= 0 || entries.Count == 0)
            return 0;

        return BuildLines(entries, textWidth, Theme.Dark, showDisclosureControls, timelineStyle).Count;
    }

    public static int? HitTest(
        Rect area,
        IReadOnlyList<TranscriptEntry> entries,
        ViewportState state,
        int clickX,
        int clickY,
        bool showScrollbar = true,
        bool showDisclosureControls = false,
        bool timelineStyle = false)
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

        var lines = BuildLines(entries, textWidth, Theme.Dark, showDisclosureControls, timelineStyle);
        var maxOffset = Math.Max(0, lines.Count - area.Height);
        var offset = Math.Clamp(state.Offset, 0, maxOffset);
        var lineIndex = offset + (clickY - area.Y);
        return lineIndex >= 0 && lineIndex < lines.Count ? lines[lineIndex].EntryIndex : null;
    }

    private static IReadOnlyList<TranscriptLine> BuildLines(
        IReadOnlyList<TranscriptEntry> entries,
        int width,
        Theme theme,
        bool showDisclosureControls,
        bool timelineStyle)
    {
        var lines = new List<TranscriptLine>();
        var bodyIndent = timelineStyle ? "   " : "  ";
        var bodyWidth = Math.Max(0, width - TextWidth.MeasureText(bodyIndent));

        for (var entryIndex = 0; entryIndex < entries.Count; entryIndex++)
        {
            var entry = entries[entryIndex];
            if (lines.Count > 0)
            {
                if (timelineStyle)
                    lines.Add(new TranscriptLine(new string('─', Math.Max(0, width - 1)), theme.PanelBorder, null));
                else
                    lines.Add(new TranscriptLine(string.Empty, theme.Text, null));
            }

            var header = timelineStyle
                ? TimelineHeader(entry, showDisclosureControls)
                : EntryHeader(entry, showDisclosureControls);
            lines.Add(new TranscriptLine(header, HeaderStyle(entry.Role, theme), entryIndex));

            if (entry.Collapsed)
            {
                if (!timelineStyle)
                    lines.Add(new TranscriptLine(bodyIndent + "...", theme.Muted, entryIndex));
                continue;
            }

            var wrapped = new TextBudget(bodyWidth, 1).WrapWordsToWidth(entry.Text);
            foreach (var bodyLine in wrapped)
                lines.Add(new TranscriptLine(bodyIndent + bodyLine, BodyStyle(entry.Role, theme), entryIndex, entry.IsThinkingPlaceholder));
        }

        return lines;
    }

    private static string BuildCollapsedPreview(string text, int maxWidth)
    {
        var firstLine = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n')
            .FirstOrDefault(static line => !string.IsNullOrWhiteSpace(line))
            ?.Trim();

        if (string.IsNullOrWhiteSpace(firstLine))
            return "...";

        return TextWidth.Truncate(firstLine, Math.Max(3, maxWidth), "...");
    }

    private static string TimelineHeader(TranscriptEntry entry, bool showDisclosureControls)
    {
        var disclosure = showDisclosureControls
            ? entry.Collapsed ? "▸ " : "▾ "
            : "";

        var role = RoleLabel(entry.Role).ToUpperInvariant();
        var icon = RoleIcon(entry.Role);
        var operation = TimelineOperation(entry);
        var detail = BuildCollapsedPreview(entry.Text, maxWidth: 120);

        // Human/model transcript rows are already self-evident. Do not bring back generic
        // operation labels like "Prompt:" or "ASSISTANT:" here; they add noise without helping.
        if (entry.Role == TranscriptRole.User)
        {
            return string.IsNullOrWhiteSpace(detail) || detail == "..."
                ? $"{disclosure}{icon} YOU"
                : $"{disclosure}{icon} YOU: {detail}";
        }

        if (entry.Role == TranscriptRole.Assistant)
        {
            var model = string.IsNullOrWhiteSpace(entry.Title) ? "Assistant" : entry.Title;
            return string.IsNullOrWhiteSpace(detail) || detail == "..."
                ? $"{disclosure}{icon} {model}"
                : $"{disclosure}{icon} {model}: {detail}";
        }

        return string.IsNullOrWhiteSpace(detail) || detail == "..."
            ? $"{disclosure}{icon} {role}: {operation}"
            : $"{disclosure}{icon} {role}: {operation}: {detail}";
    }

    private static string TimelineOperation(TranscriptEntry entry)
    {
        if (entry.Role == TranscriptRole.User)
            return "Prompt";

        if (!string.IsNullOrWhiteSpace(entry.Title))
            return entry.Title;

        return entry.Role switch
        {
            TranscriptRole.Assistant => "Response",
            TranscriptRole.Tool => "Result",
            TranscriptRole.Error => "Error",
            TranscriptRole.System => "Event",
            _ => "Message"
        };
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

    private static string RoleIcon(TranscriptRole role) => role switch
    {
        TranscriptRole.Assistant => "◆",
        TranscriptRole.Tool => "▣",
        TranscriptRole.Error => "⚠",
        TranscriptRole.System => "✓",
        _ => "●",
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

    private readonly record struct TranscriptLine(string Text, Style Style, int? EntryIndex, bool Glow = false);
}

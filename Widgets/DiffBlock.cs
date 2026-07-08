namespace OpenTail.TUI.Widgets;

public enum DiffLineKind
{
    Header,
    Hunk,
    Added,
    Removed,
    Context,
}

public readonly record struct DiffLine(DiffLineKind Kind, string Text, int? OldLine = null, int? NewLine = null);

public readonly record struct DiffSummary(int Added, int Removed, int Hunks)
{
    public int Changed => Added + Removed;
}

public sealed class DiffBlock(
    IReadOnlyList<DiffLine> lines,
    Theme theme,
    bool showLineNumbers = true) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || lines.Count == 0)
            return;

        var count = Math.Min(lines.Count, area.Height);
        var numberWidth = showLineNumbers ? ComputeNumberWidth(lines) : 0;
        for (var i = 0; i < count; i++)
            RenderLine(area, buffer, rowOffset: i, lines[i], numberWidth);
    }

    public static IReadOnlyList<DiffLine> ParseUnified(string? diff)
    {
        if (string.IsNullOrEmpty(diff))
            return [];

        var result = new List<DiffLine>();
        var oldLine = 0;
        var newLine = 0;

        foreach (var rawLine in SplitLines(diff))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                ParseHunk(line, out oldLine, out newLine);
                result.Add(new DiffLine(DiffLineKind.Hunk, line));
                continue;
            }

            if (line.StartsWith("+++", StringComparison.Ordinal) ||
                line.StartsWith("---", StringComparison.Ordinal) ||
                line.StartsWith("diff ", StringComparison.Ordinal) ||
                line.StartsWith("index ", StringComparison.Ordinal) ||
                line.StartsWith("\\ ", StringComparison.Ordinal))
            {
                result.Add(new DiffLine(DiffLineKind.Header, line));
                continue;
            }

            if (line.StartsWith("+", StringComparison.Ordinal))
            {
                result.Add(new DiffLine(DiffLineKind.Added, line, null, newLine));
                newLine++;
                continue;
            }

            if (line.StartsWith("-", StringComparison.Ordinal))
            {
                result.Add(new DiffLine(DiffLineKind.Removed, line, oldLine, null));
                oldLine++;
                continue;
            }

            result.Add(new DiffLine(DiffLineKind.Context, line, oldLine, newLine));
            oldLine++;
            newLine++;
        }

        return result;
    }

    public static DiffSummary Summarize(IReadOnlyList<DiffLine> lines)
    {
        var added = 0;
        var removed = 0;
        var hunks = 0;

        foreach (var line in lines)
        {
            if (line.Kind == DiffLineKind.Added)
                added++;
            else if (line.Kind == DiffLineKind.Removed)
                removed++;
            else if (line.Kind == DiffLineKind.Hunk)
                hunks++;
        }

        return new DiffSummary(added, removed, hunks);
    }

    public static int? HitTest(Rect area, int lineCount, int clickY)
    {
        return HitTest(area, lineCount, area.X, clickY);
    }

    public static int? HitTest(Rect area, int lineCount, int clickX, int clickY)
    {
        if (area.Width <= 0 || area.Height <= 0 || lineCount <= 0)
            return null;
        if (clickX < area.X || clickX >= area.Right)
            return null;

        var index = clickY - area.Y;
        return index >= 0 && index < Math.Min(lineCount, area.Height) ? index : null;
    }

    private void RenderLine(Rect area, CellBuffer buffer, int rowOffset, DiffLine line, int numberWidth)
    {
        var y = area.Y + rowOffset;
        var style = LineStyle(line.Kind);
        var textX = area.X;

        if (numberWidth > 0)
        {
            var numberText = FormatLineNumber(line, numberWidth);
            buffer.SetText(area.X, y, numberText, theme.Muted, numberWidth);
            textX += numberWidth + 1;
        }

        buffer.SetText(textX, y, line.Text, style, Math.Max(0, area.Right - textX), TextOverflow.Ellipsis);
    }

    private Style LineStyle(DiffLineKind kind) => kind switch
    {
        DiffLineKind.Added => theme.Success,
        DiffLineKind.Removed => theme.Error,
        DiffLineKind.Hunk => theme.Primary.WithBold(),
        DiffLineKind.Header => theme.Meta.WithBold(),
        _ => theme.Text,
    };

    private static int ComputeNumberWidth(IReadOnlyList<DiffLine> lines)
    {
        var max = 0;
        foreach (var line in lines)
        {
            if (line.OldLine is { } oldLine)
                max = Math.Max(max, oldLine);
            if (line.NewLine is { } newLine)
                max = Math.Max(max, newLine);
        }

        return max <= 0 ? 0 : max.ToString(CultureInfo.InvariantCulture).Length * 2 + 1;
    }

    private static string FormatLineNumber(DiffLine line, int width)
    {
        var half = (width - 1) / 2;
        var oldText = line.OldLine?.ToString(CultureInfo.InvariantCulture).PadLeft(half) ?? new string(' ', half);
        var newText = line.NewLine?.ToString(CultureInfo.InvariantCulture).PadLeft(half) ?? new string(' ', half);
        return $"{oldText} {newText}";
    }

    private static IEnumerable<string> SplitLines(string diff)
    {
        var lines = diff.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        return lines.Length > 0 && lines[^1].Length == 0 ? lines[..^1] : lines;
    }

    private static void ParseHunk(string line, out int oldLine, out int newLine)
    {
        oldLine = 0;
        newLine = 0;

        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            if (part.StartsWith("-", StringComparison.Ordinal))
                oldLine = ParseStart(part);
            else if (part.StartsWith("+", StringComparison.Ordinal))
                newLine = ParseStart(part);
        }
    }

    private static int ParseStart(string range)
    {
        var start = range[1..].Split(',', 2)[0];
        return int.TryParse(start, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Math.Max(0, value)
            : 0;
    }
}

namespace OpenTail.TUI.Widgets;

public enum FindingSeverity
{
    Info,
    Warning,
    Error,
}

public readonly record struct FindingItem(
    string Message,
    FindingSeverity Severity,
    string? File = null,
    int? Line = null,
    string? Rule = null);

public sealed class FindingList(
    IReadOnlyList<FindingItem> findings,
    int selectedIndex,
    Theme theme) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || findings.Count == 0)
            return;

        var (start, end) = ComputeVisibleRange(area, findings.Count, selectedIndex);
        var selected = Math.Clamp(selectedIndex, 0, findings.Count - 1);
        for (var i = start; i < end; i++)
            RenderRow(area, buffer, rowOffset: i - start, findings[i], isSelected: i == selected);
    }

    public static int? HitTest(Rect area, int itemCount, int selectedIndex, int clickY)
    {
        return HitTest(area, itemCount, selectedIndex, area.X, clickY);
    }

    public static int? HitTest(Rect area, int itemCount, int selectedIndex, int clickX, int clickY)
    {
        if (area.Width <= 0 || area.Height <= 0 || itemCount <= 0)
            return null;
        if (clickX < area.X || clickX >= area.Right)
            return null;

        var (start, end) = ComputeVisibleRange(area, itemCount, selectedIndex);
        var index = start + (clickY - area.Y);
        return index >= start && index < end ? index : null;
    }

    public static FindingSummary Summarize(IReadOnlyList<FindingItem> findings)
    {
        var errors = 0;
        var warnings = 0;
        var info = 0;

        foreach (var finding in findings)
        {
            switch (finding.Severity)
            {
                case FindingSeverity.Error:
                    errors++;
                    break;
                case FindingSeverity.Warning:
                    warnings++;
                    break;
                default:
                    info++;
                    break;
            }
        }

        return new FindingSummary(errors, warnings, info);
    }

    private void RenderRow(Rect area, CellBuffer buffer, int rowOffset, FindingItem finding, bool isSelected)
    {
        var y = area.Y + rowOffset;
        var severityStyle = SeverityStyle(finding.Severity);
        var rowStyle = isSelected ? theme.Highlight : theme.Text;
        var messageStyle = isSelected ? theme.Highlight : rowStyle;
        var icon = SeverityIcon(finding.Severity);

        buffer.SetCell(area.X, y, new Rune(icon), isSelected ? theme.Highlight : severityStyle);

        var location = LocationText(finding);
        var locationWidth = TextWidth.MeasureText(location);
        var canRenderLocation = locationWidth > 0 && area.Width > locationWidth + 3;
        var messageWidth = Math.Max(0, area.Width - 3 - (canRenderLocation ? locationWidth + 1 : 0));
        buffer.SetText(area.X + 2, y, finding.Message, messageStyle, messageWidth, TextOverflow.Ellipsis);

        if (canRenderLocation)
        {
            var locationX = area.Right - locationWidth;
            buffer.SetText(locationX, y, location, isSelected ? theme.Highlight : theme.Muted, locationWidth);
        }
    }

    private Style SeverityStyle(FindingSeverity severity) => severity switch
    {
        FindingSeverity.Error => theme.Error,
        FindingSeverity.Warning => theme.Warning,
        _ => theme.Primary,
    };

    private static char SeverityIcon(FindingSeverity severity) => severity switch
    {
        FindingSeverity.Error => '×',
        FindingSeverity.Warning => '!',
        _ => 'i',
    };

    private static string LocationText(FindingItem finding)
    {
        var location = finding.File is null ? string.Empty : finding.File;
        if (finding.Line is { } line)
            location = string.IsNullOrEmpty(location) ? line.ToString(CultureInfo.InvariantCulture) : $"{location}:{line}";

        if (!string.IsNullOrEmpty(finding.Rule))
            location = string.IsNullOrEmpty(location) ? finding.Rule : $"{location} {finding.Rule}";

        return location;
    }

    private static (int Start, int End) ComputeVisibleRange(Rect area, int itemCount, int selectedIndex)
    {
        var visible = area.Height;
        var maxStart = Math.Max(0, itemCount - visible);
        var start = Math.Clamp(selectedIndex - (visible / 2), 0, maxStart);
        var end = Math.Min(itemCount, start + visible);
        return (start, end);
    }
}

public readonly record struct FindingSummary(int Errors, int Warnings, int Info)
{
    public int Total => Errors + Warnings + Info;
    public bool HasErrors => Errors > 0;
}

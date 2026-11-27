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

/// <summary>How a <see cref="DiffBlock"/> is drawn. The defaults keep the plain look: every line, no tint.</summary>
public sealed record DiffOptions(
    bool ShowLineNumbers = true,
    bool RowBackground = false,
    Color? AddedBackground = null,
    Color? RemovedBackground = null,
    int? ContextLines = null,
    IReadOnlySet<int>? ExpandedFolds = null,
    int? MaxRows = null,
    bool ShowAllRows = false);

public sealed class DiffBlock : IWidget
{
    private static readonly Color DarkBase = new(12, 18, 28);
    private const double TintShare = 0.25;

    private readonly IReadOnlyList<DiffLine> _lines;
    private readonly Theme _theme;
    private readonly DiffOptions _options;

    public DiffBlock(IReadOnlyList<DiffLine> lines, Theme theme, bool showLineNumbers = true)
        : this(lines, theme, new DiffOptions(ShowLineNumbers: showLineNumbers))
    {
    }

    public DiffBlock(IReadOnlyList<DiffLine> lines, Theme theme, DiffOptions options)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(options);
        if (options.ContextLines is < 0)
            throw new ArgumentOutOfRangeException(nameof(options), "ContextLines cannot be negative.");
        if (options.MaxRows is < 1)
            throw new ArgumentOutOfRangeException(nameof(options), "MaxRows must be at least 1.");

        _lines = lines;
        _theme = theme;
        _options = options;
    }

    /// <summary>Rows drawn at the current options: lines, context folds, and the height-cap footer.</summary>
    public int RowCount => Layout().Count;

    /// <summary>A dark tint of an accent colour: the accent mixed into a dark base at a quarter share.</summary>
    public static Color TintOf(Color accent) => Mix(DarkBase, accent, TintShare);

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || _lines.Count == 0)
            return;

        var rows = Layout();
        var count = Math.Min(rows.Count, area.Height);
        var numberWidth = _options.ShowLineNumbers ? ComputeNumberWidth(_lines) : 0;
        for (var i = 0; i < count; i++)
            RenderRow(area, buffer, i, rows[i], numberWidth);
    }

    /// <summary>The one-line summary a header shows, such as "Added 9 lines, removed 2 lines".</summary>
    public static string Describe(DiffSummary summary)
    {
        var parts = new List<string>(2);
        if (summary.Added > 0)
            parts.Add("Added " + Plural(summary.Added, "line"));
        if (summary.Removed > 0)
            parts.Add("removed " + Plural(summary.Removed, "line"));
        return parts.Count == 0 ? "No changes" : string.Join(", ", parts);
    }

    public static IReadOnlyList<DiffLine> ParseUnified(string? diff)
    {
        if (string.IsNullOrEmpty(diff))
            return [];

        var result = new List<DiffLine>();
        var oldLine = 0;
        var newLine = 0;
        // Lines the current hunk still owes on each side, taken from its "@@ -a,b +c,d @@" header.
        var oldLeft = 0;
        var newLeft = 0;

        foreach (var rawLine in SplitLines(diff))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                ParseHunk(line, out oldLine, out newLine, out oldLeft, out newLeft);
                result.Add(new DiffLine(DiffLineKind.Hunk, line));
                continue;
            }

            // These can never be content, so they are headers wherever they appear.
            if (line.StartsWith("diff ", StringComparison.Ordinal))
            {
                oldLeft = 0;
                newLeft = 0;
                result.Add(new DiffLine(DiffLineKind.Header, line));
                continue;
            }

            if (line.StartsWith("index ", StringComparison.Ordinal) ||
                line.StartsWith("\\ ", StringComparison.Ordinal))
            {
                result.Add(new DiffLine(DiffLineKind.Header, line));
                continue;
            }

            // Inside a hunk, "---" and "+++" are removed or added lines whose text begins with "--" or
            // "++" (a removed markdown rule, for example). They are file headers only between hunks.
            var inHunk = oldLeft > 0 || newLeft > 0;
            if (!inHunk && (line.StartsWith("+++", StringComparison.Ordinal) ||
                            line.StartsWith("---", StringComparison.Ordinal)))
            {
                result.Add(new DiffLine(DiffLineKind.Header, line));
                continue;
            }

            if (line.StartsWith("+", StringComparison.Ordinal))
            {
                result.Add(new DiffLine(DiffLineKind.Added, line, null, newLine));
                newLine++;
                if (newLeft > 0) newLeft--;
                continue;
            }

            if (line.StartsWith("-", StringComparison.Ordinal))
            {
                result.Add(new DiffLine(DiffLineKind.Removed, line, oldLine, null));
                oldLine++;
                if (oldLeft > 0) oldLeft--;
                continue;
            }

            result.Add(new DiffLine(DiffLineKind.Context, line, oldLine, newLine));
            oldLine++;
            newLine++;
            if (oldLeft > 0) oldLeft--;
            if (newLeft > 0) newLeft--;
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

    /// <summary>The fold a click opens or closes, or null. <paramref name="area"/> is the area passed to Render.</summary>
    public int? FoldAt(Rect area, int clickY) => FoldAt(area, area.X, clickY);

    public int? FoldAt(Rect area, int clickX, int clickY)
    {
        var row = RowAt(area, clickX, clickY);
        return row is { Kind: RowKind.Fold } fold ? fold.Index : (int?)null;
    }

    /// <summary>True when a click lands on the "… more rows" footer; the caller answers by setting <see cref="DiffOptions.ShowAllRows"/>.</summary>
    public bool IsMoreAt(Rect area, int clickY) => RowAt(area, area.X, clickY) is { Kind: RowKind.More };

    private DiffRow? RowAt(Rect area, int clickX, int clickY)
    {
        if (area.Width <= 0 || area.Height <= 0 || _lines.Count == 0)
            return null;
        if (clickX < area.X || clickX >= area.Right)
            return null;

        var index = clickY - area.Y;
        var rows = Layout();
        return index >= 0 && index < Math.Min(rows.Count, area.Height) ? rows[index] : null;
    }

    private List<DiffRow> Layout()
    {
        var rows = new List<DiffRow>(_lines.Count);
        if (_options.ContextLines is { } context)
        {
            AddRowsWithContextFolds(rows, context);
        }
        else
        {
            for (var i = 0; i < _lines.Count; i++)
                rows.Add(new DiffRow(RowKind.Line, i));
        }

        // The cap keeps one row for its footer, so the block never grows past MaxRows.
        if (_options.MaxRows is { } maxRows && !_options.ShowAllRows && rows.Count > maxRows)
        {
            var keep = maxRows - 1;
            var hidden = rows.Count - keep;
            rows.RemoveRange(keep, hidden);
            rows.Add(new DiffRow(RowKind.More, -1, hidden));
        }

        return rows;
    }

    private void AddRowsWithContextFolds(List<DiffRow> rows, int context)
    {
        var expanded = _options.ExpandedFolds;
        var i = 0;
        while (i < _lines.Count)
        {
            if (_lines[i].Kind != DiffLineKind.Context)
            {
                rows.Add(new DiffRow(RowKind.Line, i));
                i++;
                continue;
            }

            // A run of unchanged lines. Whether it touches a change decides how much of it is kept.
            var start = i;
            while (i < _lines.Count && _lines[i].Kind == DiffLineKind.Context)
                i++;
            var end = i;

            var changeBefore = start > 0 && IsChange(_lines[start - 1]);
            var changeAfter = end < _lines.Count && IsChange(_lines[end]);
            var length = end - start;
            var foldStart = start;
            var foldEnd = start;
            if (changeBefore && changeAfter && length > 2 * context)
            {
                foldStart = start + context;
                foldEnd = end - context;
            }
            else if (changeBefore && !changeAfter && length > context)
            {
                foldStart = start + context;
                foldEnd = end;
            }
            else if (!changeBefore && changeAfter && length > context)
            {
                foldStart = start;
                foldEnd = end - context;
            }

            if (foldEnd <= foldStart)
            {
                for (var line = start; line < end; line++)
                    rows.Add(new DiffRow(RowKind.Line, line));
                continue;
            }

            for (var line = start; line < foldStart; line++)
                rows.Add(new DiffRow(RowKind.Line, line));

            var isOpen = expanded is not null && expanded.Contains(foldStart);
            rows.Add(new DiffRow(RowKind.Fold, foldStart, foldEnd - foldStart, isOpen));
            if (isOpen)
            {
                for (var line = foldStart; line < foldEnd; line++)
                    rows.Add(new DiffRow(RowKind.Line, line));
            }

            for (var line = foldEnd; line < end; line++)
                rows.Add(new DiffRow(RowKind.Line, line));
        }
    }

    private void RenderRow(Rect area, CellBuffer buffer, int rowOffset, DiffRow row, int numberWidth)
    {
        var y = area.Y + rowOffset;
        switch (row.Kind)
        {
            case RowKind.Fold:
                var marker = row.Expanded ? "▾" : "▸";
                buffer.SetText(area.X, y, $"  {marker} {Plural(row.Hidden, "unchanged line")}", _theme.Muted, area.Width);
                break;
            case RowKind.More:
                buffer.SetText(area.X, y, $"  … {Plural(row.Hidden, "more row")} (click to show all)", _theme.Muted, area.Width);
                break;
            default:
                RenderLine(area, buffer, y, _lines[row.Index], numberWidth);
                break;
        }
    }

    private void RenderLine(Rect area, CellBuffer buffer, int y, DiffLine line, int numberWidth)
    {
        var style = LineStyle(line.Kind);
        var tint = TintFor(line.Kind);
        if (tint is { } background)
        {
            style = style.WithBackground(background);
            // Paint the whole row first, so the tint runs edge to edge as well as under the text.
            buffer.SetText(area.X, y, new string(' ', area.Width), style, area.Width);
        }

        var textX = area.X;
        if (numberWidth > 0)
        {
            var numberStyle = tint is { } numberBackground ? _theme.Muted.WithBackground(numberBackground) : _theme.Muted;
            // The number column is clipped to the area too; its width can exceed a narrow area.
            buffer.SetText(area.X, y, FormatLineNumber(line, numberWidth), numberStyle, Math.Min(numberWidth, area.Width));
            textX += numberWidth + 1;
        }

        buffer.SetText(textX, y, line.Text, style, Math.Max(0, area.Right - textX), TextOverflow.Ellipsis);
    }

    private Color? TintFor(DiffLineKind kind)
    {
        if (!_options.RowBackground)
            return null;

        return kind switch
        {
            DiffLineKind.Added => _options.AddedBackground ?? TintOf(_theme.Success.Foreground ?? Color.Green),
            DiffLineKind.Removed => _options.RemovedBackground ?? TintOf(_theme.Error.Foreground ?? Color.Red),
            _ => null,
        };
    }

    private Style LineStyle(DiffLineKind kind) => kind switch
    {
        DiffLineKind.Added => _theme.Success,
        DiffLineKind.Removed => _theme.Error,
        DiffLineKind.Hunk => _theme.Primary.WithBold(),
        DiffLineKind.Header => _theme.Meta.WithBold(),
        _ => _theme.Text,
    };

    private static bool IsChange(DiffLine line) => line.Kind is DiffLineKind.Added or DiffLineKind.Removed;

    private static string Plural(int count, string noun) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + noun + (count == 1 ? string.Empty : "s");

    private static Color Mix(Color from, Color to, double share) =>
        new(Blend(from.R, to.R, share), Blend(from.G, to.G, share), Blend(from.B, to.B, share));

    private static byte Blend(byte from, byte to, double share) =>
        (byte)Math.Round(from + (to - from) * share);

    private enum RowKind
    {
        Line,
        Fold,
        More,
    }

    /// <summary>One drawn row: a diff line, a context fold (Index is its first hidden line), or the cap footer.</summary>
    private readonly record struct DiffRow(RowKind Kind, int Index, int Hidden = 0, bool Expanded = false);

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

    private static void ParseHunk(string line, out int oldLine, out int newLine, out int oldCount, out int newCount)
    {
        oldLine = 0;
        newLine = 0;
        oldCount = 0;
        newCount = 0;

        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            if (part.StartsWith("-", StringComparison.Ordinal))
            {
                oldLine = ParseStart(part);
                oldCount = ParseCount(part);
            }
            else if (part.StartsWith("+", StringComparison.Ordinal))
            {
                newLine = ParseStart(part);
                newCount = ParseCount(part);
            }
        }
    }

    /// <summary>The line count in a range such as "-12,3"; a range without a count means one line.</summary>
    private static int ParseCount(string range)
    {
        var comma = range.IndexOf(',');
        if (comma < 0)
            return 1;

        return int.TryParse(range[(comma + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Math.Max(0, value)
            : 1;
    }

    private static int ParseStart(string range)
    {
        var start = range[1..].Split(',', 2)[0];
        return int.TryParse(start, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Math.Max(0, value)
            : 0;
    }
}

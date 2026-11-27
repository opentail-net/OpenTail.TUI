namespace OpenTail.TUI.Widgets;

/// <summary>Text that shows its first lines and a "… +N lines" footer until it is expanded. Like every widget
/// here it is stateless: the caller owns the expanded flag and flips it when <see cref="IsFooterAt"/> reports
/// a click on the footer.</summary>
public sealed class FoldedText : IWidget
{
    private readonly IReadOnlyList<string> _lines;
    private readonly int _maxLines;
    private readonly bool _expanded;
    private readonly Style _textStyle;
    private readonly Style? _footerStyle;

    public FoldedText(
        IReadOnlyList<string> lines,
        int maxLines,
        bool expanded,
        Style textStyle = default,
        Style? footerStyle = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (maxLines < 1)
            throw new ArgumentOutOfRangeException(nameof(maxLines), "maxLines must be at least 1.");

        _lines = lines;
        _maxLines = maxLines;
        _expanded = expanded;
        _textStyle = textStyle;
        _footerStyle = footerStyle;
    }

    /// <summary>True when the text is longer than its limit and is not expanded.</summary>
    public bool IsFolded => !_expanded && _lines.Count > _maxLines;

    /// <summary>Rows the text needs now: the limit when folded, otherwise every line.</summary>
    public int RowCount => IsFolded ? _maxLines : _lines.Count;

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || _lines.Count == 0)
            return;

        // When folded, the last row of the limit holds the footer, so one row fewer shows text.
        var shown = IsFolded ? _maxLines - 1 : _lines.Count;
        var count = Math.Min(shown, area.Height);
        for (var i = 0; i < count; i++)
            buffer.SetText(area.X, area.Y + i, _lines[i], _textStyle, area.Width, TextOverflow.Ellipsis);

        if (IsFolded && shown < area.Height)
        {
            var hidden = _lines.Count - shown;
            buffer.SetText(area.X, area.Y + shown, "… +" + hidden.ToString(System.Globalization.CultureInfo.InvariantCulture) + " lines",
                _footerStyle ?? _textStyle, area.Width);
        }
    }

    /// <summary>True when a click lands on the footer row of a folded text.</summary>
    public bool IsFooterAt(Rect area, int clickY)
    {
        if (!IsFolded || area.Width <= 0 || area.Height <= 0)
            return false;

        var row = clickY - area.Y;
        return row == _maxLines - 1 && row < area.Height;
    }
}

namespace OpenTail.TUI.Widgets;

public enum ProgressLabelMode
{
    None,
    Left,
    Center,
    Right,
}

public sealed class ProgressBar(double fraction, Style filledStyle, Style emptyStyle) : IWidget
{
    private static readonly Rune[] FractionalBlocks =
    [
        new(' '),
        new('▏'),
        new('▎'),
        new('▍'),
        new('▌'),
        new('▋'),
        new('▊'),
        new('▉'),
        new('█'),
    ];

    private readonly bool _fractionalBlocks;
    private readonly string? _label;
    private readonly ProgressLabelMode _labelMode;
    private readonly Style? _labelStyle;

    private ProgressBar(
        double fraction,
        Style filledStyle,
        Style emptyStyle,
        bool fractionalBlocks,
        string? label,
        ProgressLabelMode labelMode,
        Style? labelStyle) : this(fraction, filledStyle, emptyStyle)
    {
        _fractionalBlocks = fractionalBlocks;
        _label = label;
        _labelMode = labelMode;
        _labelStyle = labelStyle;
    }

    public ProgressBar UseFractionalBlocks(bool value = true) =>
        new(fraction, filledStyle, emptyStyle, value, _label, _labelMode, _labelStyle);

    public ProgressBar WithLabel(string label, ProgressLabelMode mode = ProgressLabelMode.Center, Style? style = null) =>
        new(fraction, filledStyle, emptyStyle, _fractionalBlocks, label, mode, style);

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        if (_fractionalBlocks)
            RenderFractional(area, buffer);
        else
            RenderBlocky(area, buffer);

        RenderLabel(area, buffer);
    }

    private void RenderBlocky(Rect area, CellBuffer buffer)
    {
        var filled = (int)Math.Round(Math.Clamp(fraction, 0, 1) * area.Width);
        for (var i = 0; i < area.Width; i++)
            buffer.SetCell(area.X + i, area.Y, new Rune('█'), i < filled ? filledStyle : emptyStyle);
    }

    private void RenderFractional(Rect area, CellBuffer buffer)
    {
        var clamped = Math.Clamp(fraction, 0, 1);
        var totalEighths = (int)Math.Round(clamped * area.Width * 8, MidpointRounding.AwayFromZero);
        for (var i = 0; i < area.Width; i++)
        {
            var eighths = Math.Clamp(totalEighths - (i * 8), 0, 8);
            var rune = FractionalBlocks[eighths];
            buffer.SetCell(area.X + i, area.Y, rune, eighths == 0 ? emptyStyle : filledStyle);
        }
    }

    private void RenderLabel(Rect area, CellBuffer buffer)
    {
        if (string.IsNullOrEmpty(_label) || _labelMode == ProgressLabelMode.None)
            return;

        var labelWidth = TextWidth.MeasureText(_label);
        if (labelWidth > area.Width)
            return;

        var x = _labelMode switch
        {
            ProgressLabelMode.Left => area.X,
            ProgressLabelMode.Right => area.Right - labelWidth,
            _ => area.X + ((area.Width - labelWidth) / 2),
        };

        buffer.SetText(x, area.Y, _label, _labelStyle ?? Style.Default.WithReverse(), area.Width - (x - area.X));
    }
}

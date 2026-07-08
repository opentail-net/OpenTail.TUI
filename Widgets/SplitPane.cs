namespace OpenTail.TUI.Widgets;

public enum SplitPaneOrientation
{
    Horizontal,
    Vertical,
}

public readonly record struct SplitPaneState(double Ratio = 0.5)
{
    public SplitPaneState Clamp(double minRatio = 0.05, double maxRatio = 0.95)
    {
        return this with { Ratio = Math.Clamp(Ratio, minRatio, maxRatio) };
    }

    public SplitPaneState FromMouse(Rect area, SplitPaneOrientation orientation, int mouseX, int mouseY, int minFirst = 0, int minSecond = 0)
    {
        var available = orientation == SplitPaneOrientation.Horizontal ? area.Width : area.Height;
        if (available <= 1)
            return this with { Ratio = 0.5 };

        var position = orientation == SplitPaneOrientation.Horizontal
            ? mouseX - area.X
            : mouseY - area.Y;

        var minPosition = Math.Min(minFirst, available - 1);
        var maxPosition = Math.Max(minPosition, available - 1 - minSecond);
        position = Math.Clamp(position, minPosition, maxPosition);
        return this with { Ratio = (double)position / Math.Max(1, available - 1) };
    }
}

public readonly record struct SplitPaneRects(Rect First, Rect Divider, Rect Second);

public sealed class SplitPane(
    SplitPaneState state,
    SplitPaneOrientation orientation,
    int minFirst = 0,
    int minSecond = 0,
    Style dividerStyle = default) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        var rects = Compute(area, state, orientation, minFirst, minSecond);
        if (rects.Divider.Width <= 0 || rects.Divider.Height <= 0)
            return;

        var rune = orientation == SplitPaneOrientation.Horizontal ? new Rune('│') : new Rune('─');
        for (var y = rects.Divider.Y; y < rects.Divider.Bottom; y++)
        {
            for (var x = rects.Divider.X; x < rects.Divider.Right; x++)
                buffer.SetCell(x, y, rune, dividerStyle);
        }
    }

    public static SplitPaneRects Compute(
        Rect area,
        SplitPaneState state,
        SplitPaneOrientation orientation,
        int minFirst = 0,
        int minSecond = 0)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return new SplitPaneRects(default, default, default);

        minFirst = Math.Max(0, minFirst);
        minSecond = Math.Max(0, minSecond);

        if (orientation == SplitPaneOrientation.Horizontal)
            return ComputeHorizontal(area, state.Clamp().Ratio, minFirst, minSecond);

        return ComputeVertical(area, state.Clamp().Ratio, minFirst, minSecond);
    }

    public static bool HitTestDivider(Rect area, SplitPaneState state, SplitPaneOrientation orientation, int x, int y, int minFirst = 0, int minSecond = 0)
    {
        var divider = Compute(area, state, orientation, minFirst, minSecond).Divider;
        return divider.Width > 0 &&
               divider.Height > 0 &&
               x >= divider.X &&
               x < divider.Right &&
               y >= divider.Y &&
               y < divider.Bottom;
    }

    private static SplitPaneRects ComputeHorizontal(Rect area, double ratio, int minFirst, int minSecond)
    {
        if (area.Width == 1)
            return new SplitPaneRects(default, new Rect(area.X, area.Y, 1, area.Height), default);

        var available = area.Width - 1;
        var firstWidth = (int)Math.Round(available * ratio);
        firstWidth = ClampFirstPane(firstWidth, available, minFirst, minSecond);
        var secondWidth = Math.Max(0, available - firstWidth);

        return new SplitPaneRects(
            new Rect(area.X, area.Y, firstWidth, area.Height),
            new Rect(area.X + firstWidth, area.Y, 1, area.Height),
            new Rect(area.X + firstWidth + 1, area.Y, secondWidth, area.Height));
    }

    private static SplitPaneRects ComputeVertical(Rect area, double ratio, int minFirst, int minSecond)
    {
        if (area.Height == 1)
            return new SplitPaneRects(default, new Rect(area.X, area.Y, area.Width, 1), default);

        var available = area.Height - 1;
        var firstHeight = (int)Math.Round(available * ratio);
        firstHeight = ClampFirstPane(firstHeight, available, minFirst, minSecond);
        var secondHeight = Math.Max(0, available - firstHeight);

        return new SplitPaneRects(
            new Rect(area.X, area.Y, area.Width, firstHeight),
            new Rect(area.X, area.Y + firstHeight, area.Width, 1),
            new Rect(area.X, area.Y + firstHeight + 1, area.Width, secondHeight));
    }

    private static int ClampFirstPane(int requested, int available, int minFirst, int minSecond)
    {
        var min = Math.Min(minFirst, available);
        var max = Math.Max(min, available - minSecond);
        return Math.Clamp(requested, min, max);
    }
}

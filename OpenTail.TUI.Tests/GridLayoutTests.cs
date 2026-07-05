namespace OpenTail.TUI.Tests;

using Xunit;
using OpenTail.TUI.Core;
using OpenTail.TUI.Widgets;

public class GridLayoutTests
{
    [Fact]
    public void Vertical_SplitWithConstraints_CalculatesCorrectHeights()
    {
        var area = new Rect(0, 0, 100, 10);
        var rects = Layout.Vertical()
            .Constraints(
                new Constraint.Length(2),
                new Constraint.Percentage(50),
                new Constraint.Fill(1)
            )
            .Split(area);

        Assert.Equal(3, rects.Length);
        Assert.Equal(2, rects[0].Height);
        Assert.Equal(5, rects[1].Height); // 50% of 10
        Assert.Equal(3, rects[2].Height); // remaining 3
    }

    [Fact]
    public void Horizontal_SplitWithConstraints_CalculatesCorrectWidths()
    {
        var area = new Rect(0, 0, 10, 10);
        var rects = Layout.Horizontal()
            .Constraints(
                new Constraint.Length(4),
                new Constraint.Fill(1),
                new Constraint.Fill(1)
            )
            .Split(area);

        Assert.Equal(3, rects.Length);
        Assert.Equal(4, rects[0].Width);
        Assert.Equal(3, rects[1].Width);
        Assert.Equal(3, rects[2].Width);
    }
}

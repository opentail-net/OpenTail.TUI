namespace OpenTail.TUI.Tests;

// Negative sizes and weights are read as zero, so every child stays inside the parent. Before this, Fill(-1) beside
// Fill(2) gave the second child 200 columns in a 100-column parent.
public class LayoutConstraintTests
{
    [Fact]
    public void NegativeFillWeight_KeepsEveryChildInsideTheParent()
    {
        var area = new Rect(0, 0, 100, 1);

        var parts = Layout.Horizontal()
            .Constraints(new Constraint.Fill(-1), new Constraint.Fill(2))
            .Split(area);

        Assert.All(parts, part =>
        {
            Assert.True(part.X >= area.X && part.Right <= area.Right, $"child {part} is outside the parent {area}");
            Assert.True(part.Width >= 0, $"child {part} has a negative width");
        });
        Assert.Equal(100, parts.Sum(part => part.Width));
        Assert.Equal(0, parts[0].Width);
    }

    [Fact]
    public void NegativeMax_IsReadAsZero()
    {
        var area = new Rect(0, 0, 10, 1);

        var parts = Layout.Horizontal()
            .Constraints(new Constraint.Max(-5), new Constraint.Fill(1))
            .Split(area);

        Assert.Equal(0, parts[0].Width);
        Assert.Equal(10, parts[1].Width);
    }

    [Fact]
    public void NegativeLength_IsReadAsZero()
    {
        var area = new Rect(0, 0, 10, 1);

        var parts = Layout.Horizontal()
            .Constraints(new Constraint.Length(-3), new Constraint.Fill(1))
            .Split(area);

        Assert.Equal(0, parts[0].Width);
        Assert.Equal(10, parts[1].Width);
    }

    [Fact]
    public void NegativeConstraints_NeverPushAChildPastTheParentEnd()
    {
        var area = new Rect(0, 0, 40, 1);

        var parts = Layout.Horizontal()
            .Constraints(new Constraint.Min(-10), new Constraint.Max(-2), new Constraint.Fill(-7), new Constraint.Fill(3))
            .Split(area);

        Assert.All(parts, part => Assert.True(part.Right <= area.Right && part.Width >= 0));
    }
}

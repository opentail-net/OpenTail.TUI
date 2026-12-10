namespace OpenTail.TUI.Tests;

public class LayoutTests
{
    [Fact]
    public void Split_NoConstraints_ReturnsEmptyArray()
    {
        var result = Layout.Horizontal().Split(new Rect(0, 0, 100, 10));

        Assert.Empty(result);
    }

    [Fact]
    public void Horizontal_TwoLengthConstraints_AllocatesExactWidthsInOrder()
    {
        var result = Layout.Horizontal()
            .Constraints(new Constraint.Length(10), new Constraint.Length(20))
            .Split(new Rect(0, 0, 100, 5));

        Assert.Equal(new Rect(0, 0, 10, 5), result[0]);
        Assert.Equal(new Rect(10, 0, 20, 5), result[1]);
    }

    [Fact]
    public void Vertical_TwoLengthConstraints_StackAlongTheYAxis()
    {
        var result = Layout.Vertical()
            .Constraints(new Constraint.Length(3), new Constraint.Length(4))
            .Split(new Rect(0, 0, 20, 100));

        Assert.Equal(new Rect(0, 0, 20, 3), result[0]);
        Assert.Equal(new Rect(0, 3, 20, 4), result[1]);
    }

    [Fact]
    public void Percentage_ComputesShareOfTheFullAreaDimension()
    {
        var result = Layout.Horizontal()
            .Constraints(new Constraint.Percentage(25), new Constraint.Fill())
            .Split(new Rect(0, 0, 100, 5));

        Assert.Equal(25, result[0].Width);
        Assert.Equal(75, result[1].Width);
    }

    [Fact]
    public void Percentage_OfAVeryWideArea_DoesNotOverflow()
    {
        // The width times the percentage is 5e9 here, more than int.MaxValue, so the product must not be taken in int.
        var result = Layout.Horizontal()
            .Constraints(new Constraint.Percentage(50), new Constraint.Fill())
            .Split(new Rect(0, 0, 100_000_000, 1));

        Assert.Equal(50_000_000, result[0].Width);
    }

    [Fact]
    public void Fill_SingleConstraint_TakesAllRemainingSpace()
    {
        var result = Layout.Horizontal()
            .Constraints(new Constraint.Length(86), new Constraint.Fill())
            .Split(new Rect(0, 0, 100, 5));

        Assert.Equal(86, result[0].Width);
        Assert.Equal(14, result[1].Width);
    }

    [Fact]
    public void Fill_MultipleWeights_SplitProportionally()
    {
        var result = Layout.Horizontal()
            .Constraints(new Constraint.Fill(1), new Constraint.Fill(3))
            .Split(new Rect(0, 0, 40, 5));

        Assert.Equal(10, result[0].Width);
        Assert.Equal(30, result[1].Width);
    }

    [Fact]
    public void Fill_IntegerRoundingRemainder_GoesToTheLastFillColumn()
    {
        // 10 columns split 1:1:1 doesn't divide evenly (3.33 each) — the remainder must land
        // somewhere deterministic rather than being dropped, so the three widths still sum to 10.
        var result = Layout.Horizontal()
            .Constraints(new Constraint.Fill(), new Constraint.Fill(), new Constraint.Fill())
            .Split(new Rect(0, 0, 10, 5));

        Assert.Equal(10, result.Sum(r => r.Width));
    }

    [Fact]
    public void MixedConstraints_ResultingRectsTileTheAreaWithoutGapsOrOverlap()
    {
        var area = new Rect(5, 5, 97, 20);
        var result = Layout.Horizontal()
            .Constraints(new Constraint.Length(20), new Constraint.Percentage(10), new Constraint.Fill())
            .Split(area);

        Assert.Equal(area.X, result[0].X);
        for (var i = 1; i < result.Length; i++)
            Assert.Equal(result[i - 1].Right, result[i].X);
        Assert.Equal(area.Right, result[^1].Right);

        foreach (var rect in result)
            Assert.Equal(area.Height, rect.Height);
    }

    [Fact]
    public void MinAndMax_ShareRemainingSpaceAfterMinimumsAreReserved()
    {
        // Min(5) reserves 5, then the 15 columns left over get split between the two flexible
        // constraints (7 to Min, capped-at-10 share of 8 to Max) — this is the one non-obvious
        // path in ResolveWidths worth pinning down explicitly.
        var result = Layout.Horizontal()
            .Constraints(new Constraint.Min(5), new Constraint.Max(10))
            .Split(new Rect(0, 0, 20, 1));

        Assert.Equal(12, result[0].Width);
        Assert.Equal(8, result[1].Width);
        Assert.Equal(20, result[0].Width + result[1].Width);
    }

    [Fact]
    public void Constraints_IEnumerableOverload_BehavesTheSameAsParamsOverload()
    {
        IEnumerable<Constraint> constraints = [new Constraint.Length(10), new Constraint.Fill()];

        var result = Layout.Horizontal().Constraints(constraints).Split(new Rect(0, 0, 30, 5));

        Assert.Equal(10, result[0].Width);
        Assert.Equal(20, result[1].Width);
    }
}

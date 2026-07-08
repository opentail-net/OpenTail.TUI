namespace OpenTail.TUI.Tests;

public class FilterListTests
{
    [Fact]
    public void Apply_EmptyQueryReturnsAllItemsInOriginalOrder()
    {
        var items = new[] { "Alpha", "Beta", "Gamma" };

        var results = FilterList.Apply(items, "", item => item);

        Assert.Equal(items, results.Select(result => result.Item));
        Assert.Equal([0, 1, 2], results.Select(result => result.OriginalIndex));
    }

    [Fact]
    public void Apply_ContainsModeFiltersCaseInsensitively()
    {
        var items = new[] { "Alpha", "Beta", "alphabet" };

        var results = FilterList.Apply(items, "ALP", item => item);

        Assert.Equal(["Alpha", "alphabet"], results.Select(result => result.Item));
    }

    [Fact]
    public void Apply_FuzzyModeRanksBetterMatchesFirst()
    {
        var items = new[] { "Refresh Models", "Models Roster" };

        var results = FilterList.Apply(items, "mo", item => item, FilterMatchMode.Fuzzy);

        Assert.Equal("Models Roster", results[0].Item);
        Assert.Contains(results, result => result.Item == "Refresh Models");
    }

    [Fact]
    public void Apply_FuzzyModeDropsNonMatches()
    {
        var items = new[] { "Alpha", "Beta" };

        var results = FilterList.Apply(items, "zz", item => item, FilterMatchMode.Fuzzy);

        Assert.Empty(results);
    }

    [Fact]
    public void FilterState_WithQueryResetsSelection()
    {
        var state = new FilterState("old", 5).WithQuery("new");

        Assert.Equal("new", state.Query);
        Assert.Equal(0, state.SelectedIndex);
    }

    [Fact]
    public void FilterState_NavigationWrapsAndClamps()
    {
        Assert.Equal(1, new FilterState("", 0).MoveNext(3).SelectedIndex);
        Assert.Equal(0, new FilterState("", 2).MoveNext(3).SelectedIndex);
        Assert.Equal(2, new FilterState("", 0).MovePrevious(3).SelectedIndex);
        Assert.Equal(2, new FilterState("", 99).Clamp(3).SelectedIndex);
        Assert.Equal(0, new FilterState("", 99).Clamp(0).SelectedIndex);
    }

    [Fact]
    public void FilterState_HandleNavigationKeySupportsHomeAndEnd()
    {
        var state = new FilterState("", 1);

        Assert.Equal(0, state.HandleNavigationKey(new KeyMsg(ConsoleKey.Home, '\0', false, false, false), 3).SelectedIndex);
        Assert.Equal(2, state.HandleNavigationKey(new KeyMsg(ConsoleKey.End, '\0', false, false, false), 3).SelectedIndex);
    }

    [Fact]
    public void Summarize_ReturnsCountsAndClampedSelection()
    {
        var items = new[] { "Alpha", "Beta", "Gamma" };
        var matches = FilterList.Apply(items, "a", item => item);

        var summary = FilterList.Summarize(items, matches, new FilterState("a", 99));

        Assert.Equal(3, summary.Total);
        Assert.Equal(3, summary.Matched);
        Assert.Equal(2, summary.SelectedIndex);
        Assert.True(summary.HasMatches);
        Assert.Equal("3/3", summary.Label);
    }
}

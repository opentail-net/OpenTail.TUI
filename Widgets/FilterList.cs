namespace OpenTail.TUI.Widgets;

public enum FilterMatchMode
{
    Contains,
    Fuzzy,
}

public readonly record struct FilterResult<T>(T Item, int OriginalIndex, int Score);

public readonly record struct FilterSummary(int Total, int Matched, int SelectedIndex)
{
    public bool HasMatches => Matched > 0;
    public string Label => $"{Matched}/{Total}";
}

public readonly record struct FilterState(string Query = "", int SelectedIndex = 0)
{
    public FilterState WithQuery(string query)
    {
        return this with { Query = query ?? string.Empty, SelectedIndex = 0 };
    }

    public FilterState MoveNext(int matchedCount)
    {
        if (matchedCount <= 0)
            return this with { SelectedIndex = 0 };

        return this with { SelectedIndex = (Math.Clamp(SelectedIndex, 0, matchedCount - 1) + 1) % matchedCount };
    }

    public FilterState MovePrevious(int matchedCount)
    {
        if (matchedCount <= 0)
            return this with { SelectedIndex = 0 };

        var selected = Math.Clamp(SelectedIndex, 0, matchedCount - 1);
        return this with { SelectedIndex = (selected + matchedCount - 1) % matchedCount };
    }

    public FilterState Clamp(int matchedCount)
    {
        return matchedCount <= 0
            ? this with { SelectedIndex = 0 }
            : this with { SelectedIndex = Math.Clamp(SelectedIndex, 0, matchedCount - 1) };
    }

    public FilterState HandleNavigationKey(KeyMsg key, int matchedCount)
    {
        return key.Key switch
        {
            ConsoleKey.DownArrow => MoveNext(matchedCount),
            ConsoleKey.UpArrow => MovePrevious(matchedCount),
            ConsoleKey.Home => matchedCount <= 0 ? this with { SelectedIndex = 0 } : this with { SelectedIndex = 0 },
            ConsoleKey.End => matchedCount <= 0 ? this with { SelectedIndex = 0 } : this with { SelectedIndex = matchedCount - 1 },
            _ => Clamp(matchedCount),
        };
    }
}

public static class FilterList
{
    public static IReadOnlyList<FilterResult<T>> Apply<T>(
        IReadOnlyList<T> items,
        string? query,
        Func<T, string> textSelector,
        FilterMatchMode mode = FilterMatchMode.Contains)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(textSelector);

        if (items.Count == 0)
            return [];

        if (string.IsNullOrWhiteSpace(query))
        {
            return items
                .Select((item, index) => new FilterResult<T>(item, index, 0))
                .ToArray();
        }

        var results = new List<FilterResult<T>>();
        for (var i = 0; i < items.Count; i++)
        {
            var score = mode == FilterMatchMode.Fuzzy
                ? FuzzyScore(textSelector(items[i]), query)
                : ContainsScore(textSelector(items[i]), query);

            if (score > 0)
                results.Add(new FilterResult<T>(items[i], i, score));
        }

        return mode == FilterMatchMode.Fuzzy
            ? results.OrderByDescending(result => result.Score).ThenBy(result => result.OriginalIndex).ToArray()
            : results.ToArray();
    }

    public static FilterSummary Summarize<T>(IReadOnlyList<T> items, IReadOnlyList<FilterResult<T>> matches, FilterState state)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(matches);

        return new FilterSummary(items.Count, matches.Count, state.Clamp(matches.Count).SelectedIndex);
    }

    private static int ContainsScore(string? text, string query)
    {
        if (string.IsNullOrWhiteSpace(text))
            return 0;

        var index = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        return index < 0 ? 0 : 1000 - Math.Min(500, index);
    }

    private static int FuzzyScore(string? text, string query)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(query))
            return 0;

        var normalizedText = text.ToUpperInvariant();
        var normalizedQuery = query.ToUpperInvariant();

        if (string.Equals(normalizedText, normalizedQuery, StringComparison.Ordinal))
            return 2000;

        if (normalizedText.StartsWith(normalizedQuery, StringComparison.Ordinal))
            return 1700 - Math.Min(300, normalizedText.Length - normalizedQuery.Length);

        var contains = normalizedText.IndexOf(normalizedQuery, StringComparison.Ordinal);
        if (contains >= 0)
            return 1300 - Math.Min(300, contains);

        var queryIndex = 0;
        var firstMatch = -1;
        var lastMatch = -1;
        for (var i = 0; i < normalizedText.Length && queryIndex < normalizedQuery.Length; i++)
        {
            if (normalizedText[i] != normalizedQuery[queryIndex])
                continue;

            if (firstMatch < 0)
                firstMatch = i;
            lastMatch = i;
            queryIndex++;
        }

        if (queryIndex != normalizedQuery.Length)
            return 0;

        var span = lastMatch - firstMatch + 1;
        return 700 + Math.Max(0, 200 - (span - normalizedQuery.Length) * 20) - Math.Min(200, firstMatch);
    }
}

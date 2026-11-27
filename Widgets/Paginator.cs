namespace OpenTail.TUI.Widgets;

/// <summary>How a <see cref="PaginatorView"/> shows the current page.</summary>
public enum PaginatorForm
{
    /// <summary>One glyph per page, the current page filled: "○•○". Use it for short lists only; it does not shrink.</summary>
    Dots,

    /// <summary>The page number over the page count, such as "2/3".</summary>
    Numeric,
}

/// <summary>Current page of a paged list. Pure state, like <see cref="ViewportState"/>: the model keeps it and
/// the view only draws it. Page numbers are zero-based. A paginator always has at least one page, so an empty
/// list has one empty page, and the default value is valid.</summary>
public readonly record struct PaginatorState
{
    private readonly int _pageCount;
    private readonly int _page;

    public PaginatorState(int pageCount, int page = 0)
    {
        if (pageCount < 1)
            throw new ArgumentOutOfRangeException(nameof(pageCount), "A paginator has at least one page.");

        _pageCount = pageCount;
        _page = Math.Clamp(page, 0, pageCount - 1);
    }

    /// <summary>Pages needed for <paramref name="totalItems"/> at <paramref name="perPage"/> items a page.</summary>
    public static PaginatorState ForItems(int totalItems, int perPage, int page = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalItems);
        ArgumentOutOfRangeException.ThrowIfLessThan(perPage, 1);

        // Ceiling division without adding perPage - 1, which overflows for totals near int.MaxValue.
        var pages = Math.Max(1, totalItems / perPage + (totalItems % perPage == 0 ? 0 : 1));
        return new PaginatorState(pages, page);
    }

    /// <summary>Zero-based index of the current page.</summary>
    public int Page => Math.Clamp(_page, 0, PageCount - 1);

    /// <summary>Number of pages; at least 1, even for a default value.</summary>
    public int PageCount => Math.Max(1, _pageCount);

    public bool IsFirst => Page == 0;

    public bool IsLast => Page == PageCount - 1;

    public PaginatorState Next() => new(PageCount, Page + 1);

    public PaginatorState Previous() => new(PageCount, Page - 1);

    public PaginatorState First() => new(PageCount, 0);

    public PaginatorState Last() => new(PageCount, PageCount - 1);

    /// <summary>Index of the first item on the current page, and how many items it holds. The count is 0 when
    /// the list is empty.</summary>
    public (int Start, int Count) ItemRange(int totalItems, int perPage)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalItems);
        ArgumentOutOfRangeException.ThrowIfLessThan(perPage, 1);

        // Computed in 64 bits: a page number and page size can each be large.
        var start = (int)Math.Min((long)Page * perPage, int.MaxValue);
        var count = Math.Clamp(totalItems - start, 0, perPage);
        return (start, count);
    }

    /// <summary>Left and PageUp go back a page, Right and PageDown forward, Home and End jump to the ends.
    /// Other keys leave the state as it is.</summary>
    public PaginatorState HandleKey(KeyMsg key) => key.Key switch
    {
        ConsoleKey.LeftArrow or ConsoleKey.PageUp => Previous(),
        ConsoleKey.RightArrow or ConsoleKey.PageDown => Next(),
        ConsoleKey.Home => First(),
        ConsoleKey.End => Last(),
        _ => this,
    };
}

public sealed class PaginatorView(PaginatorState state, PaginatorForm form, Style style) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        buffer.SetText(area.X, area.Y, Text(state, form), style, area.Width);
    }

    /// <summary>The paginator as plain text, for splicing into a status line.</summary>
    public static string Text(PaginatorState state, PaginatorForm form) => form switch
    {
        PaginatorForm.Numeric =>
            (state.Page + 1).ToString(CultureInfo.InvariantCulture) + "/" +
            state.PageCount.ToString(CultureInfo.InvariantCulture),
        _ => string.Concat(Enumerable.Range(0, state.PageCount).Select(i => i == state.Page ? "•" : "○")),
    };
}

using System.Collections.Immutable;

namespace OpenTail.TUI.Runtime;

/// <summary>
/// The focus order of a screen and the control that has focus, held as ordinary model state. A model keeps one ring
/// per screen, or one per modal, and updates it from keys and clicks: Tab calls <see cref="Next"/>, Shift+Tab calls
/// <see cref="Previous"/>, a click calls <see cref="Focus"/>. Each operation returns a new ring and changes nothing in
/// place, so a modal can store the ring it was opened from and restore it when it closes.
/// </summary>
/// <remarks>
/// A disabled control keeps its place in <see cref="Order"/> but is skipped by <see cref="Next"/>, <see cref="Previous"/>
/// and <see cref="Focus"/>. <see cref="Order"/> and <see cref="Disabled"/> are immutable arrays, so a caller cannot change
/// a ring through them. Two rings are equal when their focus and their orders are equal, id by id.
/// </remarks>
public readonly record struct FocusRing
{
    private readonly ImmutableArray<string> _order;
    private readonly ImmutableArray<string> _disabled;

    private FocusRing(ImmutableArray<string> order, ImmutableArray<string> disabled, string? focused)
    {
        _order = order;
        _disabled = disabled;
        Focused = focused;
    }

    /// <summary>The id of the control that has focus, or null when no enabled control does.</summary>
    public string? Focused { get; }

    /// <summary>Every control in tab order, enabled or not.</summary>
    public ImmutableArray<string> Order => _order.IsDefault ? ImmutableArray<string>.Empty : _order;

    /// <summary>The ids of controls that cannot take focus.</summary>
    public ImmutableArray<string> Disabled => _disabled.IsDefault ? ImmutableArray<string>.Empty : _disabled;

    /// <summary>A ring over <paramref name="order"/>, with the first enabled control focused. Repeated ids are kept once.</summary>
    public static FocusRing Create(IEnumerable<string> order)
    {
        var items = order.Distinct(StringComparer.Ordinal).ToImmutableArray();
        var ring = new FocusRing(items, ImmutableArray<string>.Empty, null);
        return ring.WithFocused(ring.EnabledOrder().FirstOrDefault());
    }

    public bool IsFocused(string id) => Focused is not null && string.Equals(Focused, id, StringComparison.Ordinal);

    public bool IsEnabled(string id) => Order.Contains(id, StringComparer.Ordinal) && !Disabled.Contains(id, StringComparer.Ordinal);

    /// <summary>Moves focus to the next enabled control in tab order, wrapping at the end. With no focus, the first is taken.</summary>
    public FocusRing Next() => Step(1);

    /// <summary>Moves focus to the previous enabled control, wrapping at the start. With no focus, the last is taken.</summary>
    public FocusRing Previous() => Step(-1);

    /// <summary>Moves focus to <paramref name="id"/> if it is an enabled control. Anything else leaves the ring as it is,
    /// so a click on a disabled or unknown control does not move focus.</summary>
    public FocusRing Focus(string id) => IsEnabled(id) ? WithFocused(id) : this;

    /// <summary>Enables or disables a control. A control that is disabled while focused gives up focus to the next enabled one.</summary>
    public FocusRing SetEnabled(string id, bool enabled)
    {
        if (!Order.Contains(id, StringComparer.Ordinal))
            return this;

        var disabled = Disabled.Where(d => !string.Equals(d, id, StringComparison.Ordinal)).ToList();
        if (!enabled)
            disabled.Add(id);

        var updated = new FocusRing(Order, disabled.ToImmutableArray(), Focused);
        return IsFocused(id) && !enabled ? updated.WithFocused(updated.NextEnabledAfter(id)) : updated.KeepFocusIfEnabled();
    }

    /// <summary>A ring over only the controls in <paramref name="ids"/>, in their original order: the focus trap for a modal.
    /// Focus stays where it was when that control is in the modal, and otherwise goes to the first enabled control in it.</summary>
    public FocusRing Restrict(IEnumerable<string> ids)
    {
        var keep = ids.ToHashSet(StringComparer.Ordinal);
        var order = Order.Where(keep.Contains).ToImmutableArray();
        var disabled = Disabled.Where(keep.Contains).ToImmutableArray();
        return new FocusRing(order, disabled, Focused).KeepFocusIfEnabled();
    }

    /// <summary>True when the rings have the same focus and the same orders, id by id.</summary>
    public bool Equals(FocusRing other) =>
        string.Equals(Focused, other.Focused, StringComparison.Ordinal)
        && Order.SequenceEqual(other.Order, StringComparer.Ordinal)
        && Disabled.SequenceEqual(other.Disabled, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Focused);
        foreach (var id in Order)
            hash.Add(id);

        hash.Add(-1); // separates the order from the disabled ids
        foreach (var id in Disabled)
            hash.Add(id);

        return hash.ToHashCode();
    }

    private FocusRing Step(int direction)
    {
        var enabled = EnabledOrder();
        if (enabled.Count == 0)
            return WithFocused(null);

        var current = Focused is null ? -1 : enabled.IndexOf(Focused);
        var next = current < 0
            ? (direction > 0 ? 0 : enabled.Count - 1)
            : ((current + direction) % enabled.Count + enabled.Count) % enabled.Count;

        return WithFocused(enabled[next]);
    }

    private string? NextEnabledAfter(string id)
    {
        var enabled = EnabledOrder();
        if (enabled.Count == 0)
            return null;

        var order = Order;
        var position = order.IndexOf(id);
        for (var offset = 1; offset <= order.Length; offset++)
        {
            var candidate = order[(position + offset) % order.Length];
            if (enabled.Contains(candidate, StringComparer.Ordinal))
                return candidate;
        }

        return enabled[0];
    }

    private FocusRing KeepFocusIfEnabled() =>
        Focused is not null && IsEnabled(Focused) ? this : WithFocused(EnabledOrder().FirstOrDefault());

    private List<string> EnabledOrder()
    {
        var disabled = Disabled;
        return Order.Where(id => !disabled.Contains(id, StringComparer.Ordinal)).ToList();
    }

    private FocusRing WithFocused(string? id) => new(Order, Disabled, id);
}

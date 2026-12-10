namespace OpenTail.TUI.Widgets;

using System;
using System.Collections.Generic;
using System.Linq;
using OpenTail.TUI.Core;

public abstract record Constraint
{
    public sealed record Length(int Value) : Constraint;
    public sealed record Percentage(int Value) : Constraint;
    public sealed record Min(int Value) : Constraint;
    public sealed record Max(int Value) : Constraint;
    public sealed record Fill(int Weight = 1) : Constraint;
    
    private Constraint() { }
}

public sealed class Layout
{
    private readonly bool _horizontal;
    private readonly List<Constraint> _constraints = new();

    private Layout(bool horizontal)
    {
        _horizontal = horizontal;
    }

    public static Layout Horizontal() => new Layout(true);
    public static Layout Vertical() => new Layout(false);

    public Layout Constraints(params Constraint[] constraints)
    {
        _constraints.AddRange(constraints.Select(Sanitize));
        return this;
    }

    public Layout Constraints(IEnumerable<Constraint> constraints)
    {
        _constraints.AddRange(constraints.Select(Sanitize));
        return this;
    }

    /// <summary>A negative size or weight has no meaning, so it is read as zero. Without this a split could allocate
    /// outside the parent area: Fill(-1) beside Fill(2) in 100 columns gave the second child 200 columns.</summary>
    private static Constraint Sanitize(Constraint constraint) => constraint switch
    {
        Constraint.Length l when l.Value < 0 => new Constraint.Length(0),
        Constraint.Percentage p when p.Value < 0 => new Constraint.Percentage(0),
        Constraint.Min m when m.Value < 0 => new Constraint.Min(0),
        Constraint.Max m when m.Value < 0 => new Constraint.Max(0),
        Constraint.Fill f when f.Weight < 0 => new Constraint.Fill(0),
        _ => constraint,
    };

    public Rect[] Split(Rect area)
    {
        if (_constraints.Count == 0) return Array.Empty<Rect>();

        var results = new Rect[_constraints.Count];
        int availableSpace = _horizontal ? area.Width : area.Height;
        int[] allocations = new int[_constraints.Count];
        
        // 1. Hard constraints (Length, Percentage)
        for (int i = 0; i < _constraints.Count; i++)
        {
            // A fixed size never takes more than is left of the area, so children stay inside it.
            if (_constraints[i] is Constraint.Length l)
            {
                var take = Math.Clamp(l.Value, 0, Math.Max(0, availableSpace));
                allocations[i] = take;
                availableSpace -= take;
            }
            else if (_constraints[i] is Constraint.Percentage p)
            {
                // The product is taken in long: a wide area times a large percentage is more than int.MaxValue.
                var size = _horizontal ? area.Width : area.Height;
                var wanted = (int)Math.Clamp((long)size * p.Value / 100, 0, int.MaxValue);
                var take = Math.Clamp(wanted, 0, Math.Max(0, availableSpace));
                allocations[i] = take;
                availableSpace -= take;
            }
        }

        // 2. Min / Max (Initial pass)
        for (int i = 0; i < _constraints.Count; i++)
        {
            if (_constraints[i] is Constraint.Min min)
            {
                var take = Math.Clamp(min.Value, 0, Math.Max(0, availableSpace));
                allocations[i] = take;
                availableSpace -= take;
            }
            // Max doesn't pre-allocate size
        }

        // 3. Fill and remaining space for Min/Max
        int fillTotalWeight = _constraints.Sum(c => c is Constraint.Fill f ? f.Weight : 0);
        int flexibleCount = _constraints.Count(c => c is Constraint.Max || c is Constraint.Min);
        
        if (availableSpace > 0)
        {
            if (fillTotalWeight > 0)
            {
                // Max slots take up to their limit before the Fill slots share what is left. Before this, a Max
                // beside a Fill got no space at all and was drawn at width 0.
                var maxSlots = _constraints.Count(c => c is Constraint.Max);
                var maxBudget = availableSpace;
                for (int i = 0; i < _constraints.Count && maxSlots > 0; i++)
                {
                    if (_constraints[i] is Constraint.Max max)
                    {
                        var share = Math.Min(maxBudget / maxSlots, max.Value);
                        allocations[i] = share;
                        availableSpace -= share;
                        maxBudget -= share;
                        maxSlots--;
                    }
                }

                int fillBudget = availableSpace;
                int fillAllocated = 0;
                int lastFill = -1;
                for (int i = 0; i < _constraints.Count; i++)
                {
                    if (_constraints[i] is Constraint.Fill f)
                    {
                        int share = (int)((fillBudget * (double)f.Weight) / fillTotalWeight);
                        allocations[i] = share;
                        fillAllocated += share;
                        lastFill = i;
                    }
                }

                // Integer rounding can leave a remainder unallocated (e.g. 10 columns split
                // three ways at weight 1 gives 3+3+3, dropping a column) — hand it to the last
                // Fill constraint so the split always sums exactly, mirroring Table.ResolveWidths.
                if (lastFill >= 0)
                    allocations[lastFill] += fillBudget - fillAllocated;

                availableSpace -= fillBudget;
            }
            else if (flexibleCount > 0)
            {
                int flexBudget = availableSpace;
                for (int i = 0; i < _constraints.Count; i++)
                {
                    if (_constraints[i] is Constraint.Max max)
                    {
                        int share = Math.Min(flexBudget / flexibleCount, max.Value);
                        allocations[i] = share;
                        availableSpace -= share;
                        flexibleCount--;
                        flexBudget -= share;
                    }
                    else if (_constraints[i] is Constraint.Min min)
                    {
                        int share = flexBudget / flexibleCount;
                        allocations[i] += share;
                        availableSpace -= share;
                        flexibleCount--;
                        flexBudget -= share;
                    }
                }
            }
        }

        // Generate output Rects
        int currentPos = _horizontal ? area.X : area.Y;
        for (int i = 0; i < _constraints.Count; i++)
        {
            int size = Math.Max(0, allocations[i]);
            if (_horizontal)
            {
                results[i] = new Rect(currentPos, area.Y, size, area.Height);
            }
            else
            {
                results[i] = new Rect(area.X, currentPos, area.Width, size);
            }
            currentPos += size;
        }

        return results;
    }
}

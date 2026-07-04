namespace OpenTail.TUI.Widgets;

using System.Collections.Generic;
using OpenTail.TUI.Core;

public sealed class GridLayout
{
    private readonly List<Constraint> _rows = new();
    private readonly List<Constraint> _cols = new();

    public GridLayout AddRow(Constraint row)
    {
        _rows.Add(row);
        return this;
    }

    public GridLayout AddColumn(Constraint col)
    {
        _cols.Add(col);
        return this;
    }

    public GridLayout AddRows(IEnumerable<Constraint> rows)
    {
        _rows.AddRange(rows);
        return this;
    }

    public GridLayout AddColumns(IEnumerable<Constraint> cols)
    {
        _cols.AddRange(cols);
        return this;
    }

    public Rect[,] Split(Rect area)
    {
        if (_rows.Count == 0 || _cols.Count == 0)
            return new Rect[0, 0];

        var colRects = Layout.Horizontal().Constraints(_cols).Split(area);
        var rowRects = Layout.Vertical().Constraints(_rows).Split(area);
        
        var result = new Rect[_rows.Count, _cols.Count];

        for (int r = 0; r < _rows.Count; r++)
        {
            for (int c = 0; c < _cols.Count; c++)
            {
                result[r, c] = new Rect(
                    colRects[c].X, 
                    rowRects[r].Y, 
                    colRects[c].Width, 
                    rowRects[r].Height
                );
            }
        }

        return result;
    }
}

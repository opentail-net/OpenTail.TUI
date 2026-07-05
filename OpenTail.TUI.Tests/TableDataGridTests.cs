namespace OpenTail.TUI.Tests;

using Xunit;
using OpenTail.TUI.Core;
using OpenTail.TUI.Widgets;
using System.Collections.Generic;

public class TableDataGridTests
{
    [Fact]
    public void Table_Virtualization_SkipsOffsetRows()
    {
        var columns = new[] { new TableColumn("ID", ColumnWidth.Fixed(5)) };
        var rows = new List<IReadOnlyList<Span>>();
        for (int i = 0; i < 20; i++)
        {
            rows.Add(new[] { new Span(i.ToString(), Style.Default) });
        }

        var buffer = new CellBuffer(10, 5);
        var state = new ViewportState(5, 0); // Offset 5

        new Table(columns, rows, Style.Default, bordered: false, state: state)
            .Render(new Rect(0, 0, 10, 5), buffer);

        // Header is at Y=0. Data row 0 is at Y=1.
        // Because offset is 5, rows[5] (which is "5") should be rendered at Y=2.
        Assert.Equal('5', buffer[0, 2].Rune.Value);
    }
}

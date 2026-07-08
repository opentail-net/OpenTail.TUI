namespace OpenTail.TUI.Tests;

public class FormLayoutTests
{
    private static string[] ToRows(CellBuffer buffer)
    {
        var rows = new string[buffer.Height];
        for (var y = 0; y < buffer.Height; y++)
        {
            var sb = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++)
            {
                var cell = buffer[x, y];
                if (cell.Rune == TextWidth.WideContinuation)
                    continue;

                sb.Append(cell.Rune.ToString());
            }

            rows[y] = sb.ToString();
        }

        return rows;
    }

    [Fact]
    public void Render_DrawsLabelsEditorsHelpAndErrors()
    {
        var buffer = new CellBuffer(50, 5);
        var theme = Theme.Dark;

        new FormLayout(
            [
                new FormField("Name", new Text("Ada", theme.Text), Help: "Display name"),
                new FormField("Email", new Text("ada@", theme.Text), Error: "Email is incomplete"),
            ],
            new FormState(1),
            theme,
            labelWidth: 8)
            .Render(new Rect(0, 0, 50, 5), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("Name", rows[0], StringComparison.Ordinal);
        Assert.Contains("Ada", rows[0], StringComparison.Ordinal);
        Assert.Contains("Display name", rows[1], StringComparison.Ordinal);
        Assert.Contains("Email", rows[2], StringComparison.Ordinal);
        Assert.Contains("ada@", rows[2], StringComparison.Ordinal);
        Assert.Contains("Email is incomplete", rows[3], StringComparison.Ordinal);
        Assert.Equal(theme.Accent.WithBold(), buffer[0, 2].Style);
        Assert.Equal(theme.Error, buffer[11, 3].Style);
    }

    [Fact]
    public void Render_DisabledFieldDimsLabel()
    {
        var buffer = new CellBuffer(30, 1);
        var theme = Theme.Dark;

        new FormLayout(
            [new FormField("Api key", new Text("locked", theme.Text), IsDisabled: true)],
            new FormState(),
            theme)
            .Render(new Rect(0, 0, 30, 1), buffer);

        Assert.True(buffer[2, 0].Style.Dim);
    }

    [Fact]
    public void FormState_MovesAndWrapsFocus()
    {
        var state = new FormState(0);

        Assert.Equal(1, state.MoveNext(2).FocusedIndex);
        Assert.Equal(0, new FormState(1).MoveNext(2).FocusedIndex);
        Assert.Equal(1, state.MovePrevious(2).FocusedIndex);
        Assert.Equal(1, new FormState(99).Clamp(2).FocusedIndex);
    }

    [Fact]
    public void HitTest_ReturnsFieldIndexAcrossHelpAndErrorRows()
    {
        var fields = new[]
        {
            new FormField("Name", new Text("Ada", Style.Default), Help: "Display name"),
            new FormField("Email", new Text("ada@", Style.Default), Error: "Email is incomplete"),
        };
        var area = new Rect(0, 10, 40, 4);

        Assert.Equal(0, FormLayout.HitTest(area, fields, rowGap: 0, clickY: 10));
        Assert.Equal(0, FormLayout.HitTest(area, fields, rowGap: 0, clickY: 11));
        Assert.Equal(1, FormLayout.HitTest(area, fields, rowGap: 0, clickY: 12));
        Assert.Equal(1, FormLayout.HitTest(area, fields, rowGap: 0, clickY: 13));
        Assert.Null(FormLayout.HitTest(area, fields, rowGap: 0, clickY: 14));
    }

    [Fact]
    public void HitTest_DefaultOverloadUsesNoRowGap()
    {
        var fields = new[]
        {
            new FormField("Name", new Text("Ada", Style.Default)),
            new FormField("Email", new Text("ada@example.com", Style.Default)),
        };
        var area = new Rect(0, 10, 40, 2);

        Assert.Equal(0, FormLayout.HitTest(area, fields, clickY: 10));
        Assert.Equal(1, FormLayout.HitTest(area, fields, clickY: 11));
    }

    [Fact]
    public void HitTest_ClickInRowGapReturnsNull()
    {
        var fields = new[]
        {
            new FormField("Name", new Text("Ada", Style.Default)),
            new FormField("Email", new Text("ada@example.com", Style.Default)),
        };
        var area = new Rect(0, 10, 40, 4);

        Assert.Equal(0, FormLayout.HitTest(area, fields, rowGap: 1, clickY: 10));
        Assert.Null(FormLayout.HitTest(area, fields, rowGap: 1, clickY: 11));
        Assert.Equal(1, FormLayout.HitTest(area, fields, rowGap: 1, clickY: 12));
    }
}

namespace OpenTail.TUI.Tests;

public class PlaceholderTests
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
    public void Render_CentersTitleMessageAndActionHint()
    {
        var buffer = new CellBuffer(40, 5);

        new Placeholder("No files", "Try another folder", Theme.Dark, actionHint: "R refresh")
            .Render(new Rect(0, 0, 40, 5), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("- No files", rows[1], StringComparison.Ordinal);
        Assert.Contains("Try another folder", rows[2], StringComparison.Ordinal);
        Assert.Contains("R refresh", rows[3], StringComparison.Ordinal);
        Assert.StartsWith("               ", rows[1]);
    }

    [Fact]
    public void Render_ErrorUsesErrorStyle()
    {
        var buffer = new CellBuffer(30, 1);
        var theme = Theme.Dark;

        new Placeholder("Failed", null, theme, PlaceholderKind.Error)
            .Render(new Rect(0, 0, 30, 1), buffer);

        var firstPainted = Enumerable.Range(0, buffer.Width).First(x => buffer[x, 0].Rune.Value != ' ');
        Assert.Equal(theme.Error.WithBold(), buffer[firstPainted, 0].Style);
    }

    [Fact]
    public void Render_LoadingUsesPrimaryStyle()
    {
        var buffer = new CellBuffer(30, 1);
        var theme = Theme.Dark;

        new Placeholder("Loading", null, theme, PlaceholderKind.Loading)
            .Render(new Rect(0, 0, 30, 1), buffer);

        var firstPainted = Enumerable.Range(0, buffer.Width).First(x => buffer[x, 0].Rune.Value != ' ');
        Assert.Equal(theme.Primary.WithBold(), buffer[firstPainted, 0].Style);
    }

    [Fact]
    public void Render_TruncatesLongLinesWithinArea()
    {
        var buffer = new CellBuffer(10, 1);

        new Placeholder("This title is too long", null, Theme.Dark)
            .Render(new Rect(0, 0, 10, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.Contains("…", row, StringComparison.Ordinal);
        Assert.Equal(10, row.Length);
    }

    [Fact]
    public void Render_ZeroAreaDoesNotThrow()
    {
        var buffer = new CellBuffer(10, 1);

        var exception = Record.Exception(() => new Placeholder("Empty", null, Theme.Dark).Render(new Rect(0, 0, 0, 1), buffer));

        Assert.Null(exception);
    }
}

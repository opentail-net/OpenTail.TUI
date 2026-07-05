namespace OpenTail.TUI.Tests;

using Xunit;
using OpenTail.TUI.Core;
using OpenTail.TUI.Widgets;
using System.Text;

public class PasswordAndNumberInputTests
{
    private static string RowText(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString().TrimEnd();
    }

    [Fact]
    public void PasswordInput_RendersAsterisks()
    {
        var buffer = new CellBuffer(10, 1);
        var state = new TextInputState("secret", 6);
        new PasswordInput(state, Style.Default, Style.Default).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal("******", RowText(buffer, 0));
    }

    [Fact]
    public void NumberInput_RendersNumbers()
    {
        var buffer = new CellBuffer(10, 1);
        var state = new NumberInputState(123);
        new NumberInput(state, Style.Default, Style.Default).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.Equal("123", RowText(buffer, 0));
    }
}

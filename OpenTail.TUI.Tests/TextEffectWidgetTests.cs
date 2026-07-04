namespace OpenTail.TUI.Tests;

public class MarqueeTests
{
    [Fact]
    public void Render_ShortTextThatFits_IsNotThrownOnOrClipped()
    {
        var buffer = new CellBuffer(20, 1);

        var exception = Record.Exception(() => new Marquee("hi", phase: 0).Render(new Rect(0, 0, 20, 1), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_EmptyText_DoesNotThrow()
    {
        var buffer = new CellBuffer(20, 1);

        var exception = Record.Exception(() => new Marquee("", phase: 0).Render(new Rect(0, 0, 20, 1), buffer));

        Assert.Null(exception);
    }

    [Fact]
    public void Render_DifferentPhases_ProduceDifferentScrollPositions()
    {
        var first = new CellBuffer(5, 1);
        var second = new CellBuffer(5, 1);
        var text = "a much longer marquee string than the viewport";

        new Marquee(text, phase: 0).Render(new Rect(0, 0, 5, 1), first);
        new Marquee(text, phase: 20).Render(new Rect(0, 0, 5, 1), second);

        var firstRow = string.Concat(Enumerable.Range(0, 5).Select(x => first[x, 0].Rune.ToString()));
        var secondRow = string.Concat(Enumerable.Range(0, 5).Select(x => second[x, 0].Rune.ToString()));
        Assert.NotEqual(firstRow, secondRow);
    }
}

public class RainbowTextTests
{
    [Fact]
    public void Render_ProducesDifferentColorsAcrossTheText()
    {
        var buffer = new CellBuffer(10, 1);

        new RainbowText("abcdefghij", phase: 0, spread: 30).Render(new Rect(0, 0, 10, 1), buffer);

        Assert.NotEqual(buffer[0, 0].Style.Foreground, buffer[9, 0].Style.Foreground);
    }

    [Fact]
    public void Render_EmptyText_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 1);

        var exception = Record.Exception(() => new RainbowText("", phase: 0).Render(new Rect(0, 0, 10, 1), buffer));

        Assert.Null(exception);
    }
}

public class PulseRevealTextTests
{
    [Fact]
    public void Render_DoesNotThrowAcrossAFullPulseCycle()
    {
        var buffer = new CellBuffer(20, 1);

        for (var phase = 0.0; phase < 10; phase += 0.5)
        {
            var exception = Record.Exception(() => new PulseRevealText("hello", phase, Style.Default).Render(new Rect(0, 0, 20, 1), buffer));
            Assert.Null(exception);
        }
    }

    [Fact]
    public void Render_ZeroHeightArea_DoesNotThrow()
    {
        var buffer = new CellBuffer(20, 0);

        var exception = Record.Exception(() => new PulseRevealText("hello", 0, Style.Default).Render(new Rect(0, 0, 20, 0), buffer));

        Assert.Null(exception);
    }
}

public class MarkdownBlockTests
{
    private static string[] ToRows(CellBuffer buffer)
    {
        var rows = new string[buffer.Height];
        for (var y = 0; y < buffer.Height; y++)
        {
            var sb = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
            rows[y] = sb.ToString();
        }
        return rows;
    }

    [Fact]
    public void Render_HeaderLine_UsesHeaderStyle()
    {
        var buffer = new CellBuffer(40, 1);
        var headerStyle = Style.Default.WithForeground(Color.Cyan).WithBold();

        new MarkdownBlock("# Title", headerStyle: headerStyle).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(headerStyle, buffer[0, 0].Style);
        Assert.Contains("# Title", ToRows(buffer)[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Render_ListItem_StylesTheBulletSeparatelyFromTheText()
    {
        var buffer = new CellBuffer(40, 1);
        var listStyle = Style.Default.WithForeground(Color.Yellow);

        new MarkdownBlock("- item one", listStyle: listStyle).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(listStyle, buffer[0, 0].Style); // the "-"
    }

    [Fact]
    public void Render_BoldMarkers_ApplyBoldStyleToTheEnclosedText()
    {
        var buffer = new CellBuffer(40, 1);
        var boldStyle = Style.Default.WithBold();

        new MarkdownBlock("plain **bold** plain", boldStyle: boldStyle).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(boldStyle, buffer[6, 0].Style); // 'b' of "bold", after "plain "
    }

    [Fact]
    public void Render_MultipleLines_EachRendersOnItsOwnRow()
    {
        var buffer = new CellBuffer(40, 2);

        new MarkdownBlock("line one\nline two").Render(new Rect(0, 0, 40, 2), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("line one", rows[0], StringComparison.Ordinal);
        Assert.Contains("line two", rows[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Render_EmptyText_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 1);

        var exception = Record.Exception(() => new MarkdownBlock("").Render(new Rect(0, 0, 10, 1), buffer));

        Assert.Null(exception);
    }
}

public class CodeBlockTests
{
    private static string[] ToRows(CellBuffer buffer)
    {
        var rows = new string[buffer.Height];
        for (var y = 0; y < buffer.Height; y++)
        {
            var sb = new StringBuilder();
            for (var x = 0; x < buffer.Width; x++) sb.Append(buffer[x, y].Rune.ToString());
            rows[y] = sb.ToString();
        }
        return rows;
    }

    [Fact]
    public void Render_StringLiteral_UsesStringStyle()
    {
        var buffer = new CellBuffer(40, 1);
        var stringStyle = Style.Default.WithForeground(Color.Green);

        new CodeBlock("\"hello\"", stringStyle: stringStyle).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(stringStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void Render_NumberLiteral_UsesNumberStyle()
    {
        var buffer = new CellBuffer(40, 1);
        var numberStyle = Style.Default.WithForeground(Color.Yellow);

        new CodeBlock("42", numberStyle: numberStyle).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(numberStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void Render_BooleanKeyword_UsesKeywordStyle()
    {
        var buffer = new CellBuffer(40, 1);
        var keywordStyle = Style.Default.WithForeground(Color.Blue);

        new CodeBlock("true", keywordStyle: keywordStyle).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(keywordStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void Render_PlainIdentifier_UsesDefaultStyle()
    {
        var buffer = new CellBuffer(40, 1);
        var defaultStyle = Style.Default.WithForeground(Color.White);

        new CodeBlock("someVar", defaultStyle).Render(new Rect(0, 0, 40, 1), buffer);

        Assert.Equal(defaultStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void Render_MultipleLines_SplitsOntoSeparateRows()
    {
        var buffer = new CellBuffer(40, 2);

        new CodeBlock("var a = 1;\nvar b = 2;").Render(new Rect(0, 0, 40, 2), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("var a = 1;", rows[0], StringComparison.Ordinal);
        Assert.Contains("var b = 2;", rows[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Render_EmptyCode_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 1);

        var exception = Record.Exception(() => new CodeBlock("").Render(new Rect(0, 0, 10, 1), buffer));

        Assert.Null(exception);
    }
}

namespace OpenTail.TUI.Tests;

public class TextWidthTests
{
    [Theory]
    [InlineData("hello", 5)]
    [InlineData("", 0)]
    [InlineData("a", 1)]
    public void MeasureText_AsciiIsOneColumnPerChar(string text, int expected)
    {
        Assert.Equal(expected, TextWidth.MeasureText(text));
    }

    [Fact]
    public void MeasureText_WideCjkCharacterCountsAsTwoColumns()
    {
        Assert.Equal(2, TextWidth.MeasureText("界"));
        Assert.Equal(4, TextWidth.MeasureText("日本"));
    }

    [Fact]
    public void MeasureText_CombiningMarkContributesZeroWidth()
    {
        // "e" + combining acute accent (U+0301) — one visual column, two code points.
        var text = "é";
        Assert.Equal(1, TextWidth.MeasureText(text));
    }

    [Fact]
    public void Truncate_ShorterThanMaxWidth_ReturnsUnchanged()
    {
        Assert.Equal("hi", TextWidth.Truncate("hi", 10));
    }

    [Fact]
    public void Truncate_ExactlyMaxWidth_ReturnsUnchanged()
    {
        Assert.Equal("hello", TextWidth.Truncate("hello", 5));
    }

    [Fact]
    public void Truncate_LongerThanMaxWidth_ReservesSpaceForEllipsis()
    {
        Assert.Equal("hel…", TextWidth.Truncate("hello world", 4));
    }

    [Fact]
    public void Truncate_MaxWidthZeroOrNegative_ReturnsEmpty()
    {
        Assert.Equal("", TextWidth.Truncate("hello", 0));
        Assert.Equal("", TextWidth.Truncate("hello", -5));
    }

    [Fact]
    public void Truncate_MaxWidthOne_DropsEllipsisWhenItWouldConsumeTheWholeBudget()
    {
        // Ellipsis itself measures width 1, so reserving space for it would leave nothing —
        // the implementation should still produce non-empty output rather than "" or just "…".
        var result = TextWidth.Truncate("hello", 1);
        Assert.Equal(1, TextWidth.MeasureText(result));
    }

    [Fact]
    public void Truncate_CustomEllipsis_IsUsedInsteadOfDefault()
    {
        Assert.Equal("he..", TextWidth.Truncate("hello world", 4, ".."));
    }

    [Fact]
    public void Truncate_NullText_ReturnsEmpty()
    {
        Assert.Equal("", TextWidth.Truncate(null!, 5));
    }

    [Fact]
    public void Truncate_WideRuneNeverSplitAcrossTheBoundary()
    {
        // "界" is 2 columns wide; truncating a string of them to width 3 must not emit a lone
        // half-wide glyph — the result's measured width should never exceed the requested max.
        var result = TextWidth.Truncate("界界界", 3);
        Assert.True(TextWidth.MeasureText(result) <= 3);
    }

    [Fact]
    public void Truncate_EllipsisWiderThanMaxWidth_HardTruncatesWithoutEllipsis()
    {
        // A 2-column ellipsis would never fit in a maxWidth of 1 alongside any content.
        var result = TextWidth.Truncate("hello", 1, "……");
        Assert.DoesNotContain('…', result);
        Assert.True(TextWidth.MeasureText(result) <= 1);
    }
}

public class VisualEffectsTests
{
    [Fact]
    public void Lerp_AtZero_ReturnsFromColor()
    {
        var from = new Color(10, 20, 30);
        var to = new Color(200, 210, 220);

        Assert.Equal(from, VisualEffects.Lerp(from, to, 0));
    }

    [Fact]
    public void Lerp_AtOne_ReturnsToColor()
    {
        var from = new Color(10, 20, 30);
        var to = new Color(200, 210, 220);

        Assert.Equal(to, VisualEffects.Lerp(from, to, 1));
    }

    [Fact]
    public void Lerp_ClampsAmountOutsideZeroToOneRange()
    {
        var from = new Color(0, 0, 0);
        var to = new Color(100, 100, 100);

        Assert.Equal(from, VisualEffects.Lerp(from, to, -5));
        Assert.Equal(to, VisualEffects.Lerp(from, to, 5));
    }

    [Fact]
    public void Lerp_Halfway_AveragesChannels()
    {
        var from = new Color(0, 0, 0);
        var to = new Color(100, 100, 100);

        var mid = VisualEffects.Lerp(from, to, 0.5);

        Assert.Equal(50, mid.R);
        Assert.Equal(50, mid.G);
        Assert.Equal(50, mid.B);
    }

    [Fact]
    public void SinePulse_OscillatesBetweenZeroAndOne()
    {
        for (var phase = 0.0; phase < 20; phase += 0.37)
        {
            var value = VisualEffects.SinePulse(phase);
            Assert.InRange(value, 0.0, 1.0);
        }
    }

    [Fact]
    public void Flash_ZeroOpacity_ReturnsBaseStyleUnchanged()
    {
        var baseStyle = Style.Default.WithForeground(Color.Green);

        var result = VisualEffects.Flash(baseStyle, new Color(255, 0, 0), new Color(0, 255, 0), 0);

        Assert.Equal(baseStyle, result);
    }

    [Fact]
    public void Flash_ZeroOpacity_DoesNotSynthesizeABackgroundWhenNoneWasSet()
    {
        // The whole point of the early-return: an unset (terminal-default) Background must not
        // be replaced by an explicit black just because Flash ran with opacity 0.
        var baseStyle = Style.Default;

        var result = VisualEffects.Flash(baseStyle, new Color(0, 100, 0), new Color(255, 255, 255), 0);

        Assert.Null(result.Background);
    }

    [Fact]
    public void Flash_FullOpacity_ReachesTheFlashColors()
    {
        var baseStyle = Style.Default.WithForeground(Color.White).WithBackground(Color.Black);
        var flashBg = new Color(0, 100, 0);
        var flashFg = new Color(152, 251, 152);

        var result = VisualEffects.Flash(baseStyle, flashBg, flashFg, 1.0);

        Assert.Equal(flashBg, result.Background);
        Assert.Equal(flashFg, result.Foreground);
    }

    [Fact]
    public void HsvToRgb_ZeroSaturation_ProducesGray()
    {
        var color = VisualEffects.HsvToRgb(180, 0, 1);

        Assert.Equal(color.R, color.G);
        Assert.Equal(color.G, color.B);
    }

    [Fact]
    public void HsvToRgb_RedHueAtFullSaturationAndValue_IsPureRed()
    {
        var color = VisualEffects.HsvToRgb(0, 1, 1);

        Assert.Equal(255, color.R);
        Assert.Equal(0, color.G);
        Assert.Equal(0, color.B);
    }
}

public class ThemeTests
{
    [Fact]
    public void ForRatio_AllPassed_IsSuccess()
    {
        Assert.Equal(Theme.Dark.Success, Theme.Dark.ForRatio(5, 5));
    }

    [Fact]
    public void ForRatio_NonePassed_IsError()
    {
        Assert.Equal(Theme.Dark.Error, Theme.Dark.ForRatio(0, 5));
    }

    [Fact]
    public void ForRatio_PartiallyPassed_IsWarning()
    {
        Assert.Equal(Theme.Dark.Warning, Theme.Dark.ForRatio(2, 5));
    }

    [Fact]
    public void ForRatio_NoDataYet_IsMuted()
    {
        Assert.Equal(Theme.Dark.Muted, Theme.Dark.ForRatio(0, 0));
    }
}

public class RectTests
{
    [Fact]
    public void RightAndBottom_AreExclusiveUpperBounds()
    {
        var rect = new Rect(2, 3, 10, 5);

        Assert.Equal(12, rect.Right);
        Assert.Equal(8, rect.Bottom);
    }

    [Fact]
    public void Inset_UniformAmount_ShrinksAllSides()
    {
        var rect = new Rect(0, 0, 10, 10).Inset(2);

        Assert.Equal(new Rect(2, 2, 6, 6), rect);
    }

    [Fact]
    public void Inset_LargerThanRect_ClampsToZeroRatherThanGoingNegative()
    {
        var rect = new Rect(0, 0, 4, 4).Inset(10);

        Assert.Equal(0, rect.Width);
        Assert.Equal(0, rect.Height);
    }

    [Fact]
    public void SplitRows_FirstPortionAndRemainderTileWithoutOverlap()
    {
        var (first, remainder) = new Rect(0, 0, 10, 10).SplitRows(3);

        Assert.Equal(new Rect(0, 0, 10, 3), first);
        Assert.Equal(new Rect(0, 3, 10, 7), remainder);
    }

    [Fact]
    public void SplitRows_ClampsRequestedHeightToAvailableHeight()
    {
        var (first, remainder) = new Rect(0, 0, 10, 5).SplitRows(999);

        Assert.Equal(5, first.Height);
        Assert.Equal(0, remainder.Height);
    }

    [Fact]
    public void SplitColumns_FirstPortionAndRemainderTileWithoutOverlap()
    {
        var (first, remainder) = new Rect(0, 0, 10, 10).SplitColumns(4);

        Assert.Equal(new Rect(0, 0, 4, 10), first);
        Assert.Equal(new Rect(4, 0, 6, 10), remainder);
    }
}

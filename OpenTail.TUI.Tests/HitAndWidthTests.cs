namespace OpenTail.TUI.Tests;

using System.Reflection;
using OpenTail.TUI.Terminal;

// Three groups: the driver's Stop waits for the input reader; the display widths the library relies on, with the
// known limits written down as skipped tests; and clicks landing on the row or segment that is drawn.

[Collection("TerminalOwner")]
public class TerminalStopTests
{
    [Fact]
    public void Stop_WaitsForTheInputReaderBeforeItRestoresTheTerminal()
    {
        var type = typeof(Cell).Assembly.GetType("OpenTail.TUI.Terminal.TerminalDriver", throwOnError: true)!;
        var ctor = type.GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(ChannelWriter<IMsg>), typeof(TextWriter), typeof(TerminalProfile) },
            null)!;
        // Start only launches the reader for an interactive terminal, so this test needs one to have a reader to wait for.
        var profile = TuiAppFactory.Interactive;
        var driver = ctor.Invoke(new object[] { Channel.CreateUnbounded<IMsg>().Writer, new StringWriter(), profile });

        using var cancel = new CancellationTokenSource();
        type.GetMethod("Start")!.Invoke(driver, new object?[] { cancel.Token, null });
        var reader = (Task)type.GetField("_inputTask", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(driver)!;

        cancel.Cancel();
        type.GetMethod("Stop")!.Invoke(driver, Array.Empty<object>());

        // Stop returned only after the reader finished, so no reader can change the console mode after the restore.
        // The reader may end cancelled rather than completed, which still counts as finished.
        Assert.True(reader.IsCompleted);
    }
}

public class UnicodeWidthTests
{
    [Theory]
    [InlineData("a", 1)]
    [InlineData("é", 1)]     // precomposed U+00E9
    [InlineData("日", 2)]    // CJK ideograph
    [InlineData("한", 2)]    // Hangul syllable
    [InlineData("Ａ", 2)]    // fullwidth Latin A
    [InlineData("ｱ", 1)]     // halfwidth katakana
    [InlineData("👨", 2)]    // a single emoji
    [InlineData("🇯🇵", 2)]   // a flag: two regional indicators, one column each in our table, two in a terminal
    public void MeasureText_MatchesTheColumnsATerminalUses(string text, int columns) =>
        Assert.Equal(columns, TextWidth.MeasureText(text));

    [Theory]
    [InlineData("✅", 2)]     // U+2705 white heavy check mark: East Asian Wide, emoji presentation by default
    [InlineData("❌", 2)]     // U+274C cross mark
    [InlineData("⭐", 2)]     // U+2B50 white medium star
    [InlineData("⌚", 2)]     // U+231A watch
    [InlineData("⌛", 2)]     // U+231B hourglass done
    [InlineData("︱", 2)] // U+FE31 vertical em dash, in the CJK compatibility forms
    [InlineData("🈀", 2)]     // U+1F200 square hiragana hoka, in the enclosed ideographic supplement
    [InlineData("🀄", 2)]     // U+1F004 mahjong red dragon
    [InlineData("🇯", 1)]     // a lone regional indicator takes one column; a pair is two (tested above)
    [InlineData("🌡", 1)]     // U+1F321 thermometer: narrow without U+FE0F, though it sits in the emoji block
    [InlineData("❤", 1)]      // U+2764 heavy black heart: text presentation by default
    [InlineData("©", 1)]      // U+00A9 copyright sign
    public void WideAndNarrowSymbols_FollowTheEastAsianWidthTable(string text, int columns) =>
        Assert.Equal(columns, TextWidth.MeasureText(text));

    [Fact]
    public void WideSymbol_TakesTwoCells_AndLeavesAContinuationAfterIt()
    {
        var buffer = new CellBuffer(4, 1);

        buffer.SetText(0, 0, "✅x", Style.Default, 4);

        Assert.Equal(new Rune(0x2705), buffer[0, 0].Rune);
        Assert.Equal(TextWidth.WideContinuation, buffer[1, 0].Rune);
        Assert.Equal(new Rune('x'), buffer[2, 0].Rune);
    }

    [Theory]
    [InlineData("é", 1)] // combining acute accent takes no column of its own
    [InlineData("​", 0)]  // zero-width space
    [InlineData("‍", 0)]  // zero-width joiner
    [InlineData("️", 0)]  // variation selector
    public void MarksAndInvisibleCharacters_TakeNoColumns(string text, int columns) =>
        Assert.Equal(columns, TextWidth.MeasureText(text));

    [Fact]
    public void ZwjEmojiSequence_MeasuresAsOneGlyph() =>
        Assert.Equal(2, TextWidth.MeasureText("👨‍👩‍👧"));

    [Fact]
    public void EmojiPresentationWithVariationSelector_MeasuresTwoColumns() =>
        Assert.Equal(2, TextWidth.MeasureText("❤️"));

    [Fact]
    public void Truncate_NeverSplitsAWideGlyph()
    {
        // "日本語" is six columns. Three columns hold one glyph and the ellipsis.
        Assert.Equal("日…", TextWidth.Truncate("日本語", 3));
    }

    [Fact]
    public void CjkText_OccupiesTwoCellsPerGlyph()
    {
        var buffer = new CellBuffer(6, 1);

        buffer.SetText(0, 0, "日本", Style.Default, 6);

        Assert.Equal('日', buffer[0, 0].Rune.Value);
        Assert.Equal(TextWidth.WideContinuation, buffer[1, 0].Rune);
        Assert.Equal('本', buffer[2, 0].Rune.Value);
        Assert.Equal(TextWidth.WideContinuation, buffer[3, 0].Rune);
    }
}

// Grapheme clusters: a joined emoji, a flag and an emoji with VS16 are each one glyph, cut and drawn whole.
public class ClusterTests
{
    private static readonly MethodInfo Build = typeof(Cell).Assembly
        .GetType("OpenTail.TUI.Terminal.AnsiWriter", throwOnError: true)!
        .GetMethod("BuildPatches", BindingFlags.Public | BindingFlags.Static)!;

    [Fact]
    public void Truncate_NeverSplitsAJoinedEmoji()
    {
        // The family is one two-column glyph. Three columns hold it and the ellipsis.
        Assert.Equal("👨‍👩‍👧…", TextWidth.Truncate("👨‍👩‍👧abc", 3));
        // Two columns cannot hold the family and the ellipsis, so only the ellipsis is left.
        Assert.Equal("…", TextWidth.Truncate("👨‍👩‍👧abc", 2));
    }

    [Fact]
    public void SetText_JoinedEmoji_IsOneTwoCellGlyph()
    {
        var buffer = new CellBuffer(4, 1);

        buffer.SetText(0, 0, "👨‍👩‍👧x", Style.Default, 4);

        Assert.Equal(new Rune(0x1F468), buffer[0, 0].Rune);
        Assert.Equal(TextWidth.WideContinuation, buffer[1, 0].Rune);
        Assert.Equal(new Rune('x'), buffer[2, 0].Rune);
        Assert.Contains("‍", buffer[0, 0].Marks, StringComparison.Ordinal);
    }

    [Fact]
    public void LineBreak_KeepsTheColumnsItAlwaysHad()
    {
        // CR LF is one grapheme cluster under UAX #29, but each control character has always taken a column.
        // Joining them would change the width of text that contains line breaks.
        Assert.Equal(4, TextWidth.MeasureText("a\r\nb"));
    }

    [Fact]
    public void SetText_ZeroWidthPrefixInACluster_DoesNotHideTheLetter()
    {
        // U+0600 (Arabic number sign) can open a cluster that holds a letter. The letter must still be drawn.
        var buffer = new CellBuffer(3, 1);

        buffer.SetText(0, 0, "؀a", Style.Default, 3);

        Assert.Equal(new Rune('a'), buffer[0, 0].Rune);
        Assert.Equal(1, TextWidth.MeasureText("؀a"));
    }

    [Fact]
    public void SetText_Flag_IsOneTwoCellGlyph()
    {
        var buffer = new CellBuffer(4, 1);

        buffer.SetText(0, 0, "🇯🇵x", Style.Default, 4);

        Assert.Equal(new Rune('x'), buffer[2, 0].Rune);
    }

    [Fact]
    public void Writer_EmojiWithVariationSelector_AdvancesTwoColumns()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "❤️x", Style.Default, 4);

        var output = (string)Build.Invoke(null, new object[] { buffer.Diff(new CellBuffer(4, 1)), Type.Missing })!;

        // The heart takes columns 1 and 2, so 'x' follows it with no cursor move.
        Assert.Contains("❤️x", output, StringComparison.Ordinal);
        Assert.DoesNotContain("\u001b[1;3H", output, StringComparison.Ordinal);
    }
}

public class HitTestAgreementTests
{
    private static string Row(CellBuffer buffer, int y)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++)
            sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString().Trim();
    }

    [Fact]
    public void ListView_EveryDrawnRow_HitTestsToTheItemOnThatRow()
    {
        var items = Enumerable.Range(0, 10).Select(i => $"item{i}").ToArray();
        var area = new Rect(2, 3, 20, 4);
        var buffer = new CellBuffer(40, 10);
        new ListView(items, 7, Style.Default, Style.Default).Render(area, buffer);

        for (var y = area.Y; y < area.Bottom; y++)
        {
            var index = ListView.HitTest(area, items.Length, 7, y);
            Assert.NotNull(index);
            Assert.Equal(items[index.Value], Row(buffer, y));
        }
    }

    [Fact]
    public void FilePicker_EveryDrawnRow_HitTestsToTheEntryOnThatRow()
    {
        var entries = Enumerable.Range(0, 8).Select(i => new FileEntry($"file{i}", IsDirectory: false)).ToArray();
        var area = new Rect(0, 1, 20, 3);
        var buffer = new CellBuffer(30, 6);
        new FilePicker(entries, 5, Style.Default, Style.Default).Render(area, buffer);

        for (var y = area.Y; y < area.Bottom; y++)
        {
            var index = FilePicker.HitTest(area, entries.Length, 5, y);
            Assert.NotNull(index);
            Assert.Equal(entries[index.Value].Name, Row(buffer, y));
        }
    }

    [Fact]
    public void CheckboxList_EveryDrawnRow_HitTestsToTheItemOnThatRow()
    {
        var items = Enumerable.Range(0, 6).Select(i => new CheckboxItem($"opt{i}", IsChecked: false)).ToArray();
        var area = new Rect(0, 0, 20, 3);
        var buffer = new CellBuffer(30, 4);
        new CheckboxList(new CheckboxListState(items, 4)).Render(area, buffer);

        for (var y = area.Y; y < area.Bottom; y++)
        {
            var index = CheckboxList.HitTest(area, items.Length, 4, y);
            Assert.NotNull(index);
            Assert.EndsWith(items[index.Value].Label, Row(buffer, y), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Breadcrumbs_ClicksOnWideSegments_LandOnTheSegmentDrawnThere()
    {
        // "日本" 0-3, separator 4-6, "テキスト" 7-14 (four glyphs, eight columns), separator 15-17, "end" 18-20.
        var path = new[] { "日本", "テキスト", "end" };
        var area = new Rect(0, 0, 30, 1);
        var buffer = new CellBuffer(30, 1);
        new Breadcrumbs(path).Render(area, buffer);
        Assert.Equal('テ', buffer[7, 0].Rune.Value);

        Assert.Equal(0, Breadcrumbs.HitTest(area, path, " > ", 0));
        Assert.Equal(0, Breadcrumbs.HitTest(area, path, " > ", 3));
        Assert.Equal(1, Breadcrumbs.HitTest(area, path, " > ", 7));
        Assert.Equal(1, Breadcrumbs.HitTest(area, path, " > ", 14));
        Assert.Equal(2, Breadcrumbs.HitTest(area, path, " > ", 18));
        Assert.Equal(2, Breadcrumbs.HitTest(area, path, " > ", 20));
        Assert.Null(Breadcrumbs.HitTest(area, path, " > ", 4));
        Assert.Null(Breadcrumbs.HitTest(area, path, " > ", 15));
        Assert.Null(Breadcrumbs.HitTest(area, path, " > ", 17));
        Assert.Null(Breadcrumbs.HitTest(area, path, " > ", 21));
    }
}

// Directional overrides and isolates can reorder the text after them on a terminal, so they are never written.
// The left-to-right mark and other needed marks still are.
public class DirectionalControlTests
{
    [Fact]
    public void RightToLeftOverride_IsNotWrittenIntoTheText()
    {
        var buffer = new CellBuffer(6, 1);

        buffer.SetText(0, 0, "a‮b", Style.Default, 6);

        Assert.Null(buffer[0, 0].Marks);
        Assert.Equal('b', buffer[1, 0].Rune.Value);
    }

    [Fact]
    public void Isolates_AreDropped()
    {
        var buffer = new CellBuffer(6, 1);

        buffer.SetText(0, 0, "⁦x⁩", Style.Default, 6);

        Assert.Equal('x', buffer[0, 0].Rune.Value);
        Assert.Null(buffer[0, 0].Marks);
    }

    [Fact]
    public void LeftToRightMark_IsKept()
    {
        var buffer = new CellBuffer(6, 1);

        buffer.SetText(0, 0, "a‎", Style.Default, 6);

        Assert.Equal("‎", buffer[0, 0].Marks);
    }
}

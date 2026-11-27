namespace OpenTail.TUI.Tests;

public class RenderToStringTests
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
    public void Text_RendersContentAtGivenPosition()
    {
        var buffer = new CellBuffer(10, 1);
        new Text("hello", Style.Default).Render(new Rect(2, 0, 8, 1), buffer);

        var rows = ToRows(buffer);
        Assert.Equal("  hello   ", rows[0]);
    }

    [Fact]
    public void Box_DrawsBorderAndTitle()
    {
        var buffer = new CellBuffer(10, 3);
        new Box("hi").Render(new Rect(0, 0, 10, 3), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("╭", rows[0]);
        Assert.EndsWith("╮", rows[0]);
        Assert.StartsWith("│", rows[1]);
        Assert.EndsWith("│", rows[1]);
        Assert.StartsWith("╰", rows[2]);
        Assert.EndsWith("╯", rows[2]);
    }

    [Fact]
    public void ListView_HighlightsSelectedItem()
    {
        var buffer = new CellBuffer(10, 3);
        var selectedStyle = Style.Default.WithBold();
        new ListView(["one", "two", "three"], 1, Style.Default, selectedStyle).Render(new Rect(0, 0, 10, 3), buffer);

        Assert.Equal(selectedStyle, buffer[0, 1].Style);
        Assert.NotEqual(selectedStyle, buffer[0, 0].Style);
    }

    [Fact]
    public void TextInputState_HandlesTypingAndBackspace()
    {
        var state = TextInputState.Empty;
        state = state.HandleKey(new KeyMsg(ConsoleKey.A, 'a', false, false, false));
        state = state.HandleKey(new KeyMsg(ConsoleKey.B, 'b', false, false, false));
        Assert.Equal("ab", state.Value);
        Assert.Equal(2, state.Cursor);

        state = state.HandleKey(new KeyMsg(ConsoleKey.Backspace, '\b', false, false, false));
        Assert.Equal("a", state.Value);
        Assert.Equal(1, state.Cursor);
    }

    [Fact]
    public void TextInput_ScrollsToKeepCursorVisibleForLongValue()
    {
        var buffer = new CellBuffer(5, 1);
        var state = new TextInputState("abcdefghij", 8);
        new TextInput(state, Style.Default, Style.Default.WithReverse()).Render(new Rect(0, 0, 5, 1), buffer);

        var rows = ToRows(buffer);
        Assert.Equal("efghi", rows[0]);
        Assert.Equal(Style.Default.WithReverse(), buffer[4, 0].Style);
    }

    [Fact]
    public void TextInput_HitTest_MapsClickThroughScrollOffset()
    {
        var area = new Rect(0, 0, 5, 1);
        var state = new TextInputState("abcdefghij", 8);

        Assert.Equal(4, TextInput.HitTest(area, state, clickX: 0));
        Assert.Equal(8, TextInput.HitTest(area, state, clickX: 4));
    }

    [Fact]
    public void TextInput_Backspace_RemovesWholeSurrogatePair()
    {
        var state = new TextInputState("a😀b", 3);

        state = state.HandleKey(new KeyMsg(ConsoleKey.Backspace, '\b', false, false, false));

        Assert.Equal("ab", state.Value);
        Assert.Equal(1, state.Cursor);
    }

    [Fact]
    public void Viewport_ShowsSliceStartingAtScrollOffset()
    {
        var buffer = new CellBuffer(10, 2);
        var lines = new[] { "line0", "line1", "line2", "line3" };
        new Viewport(lines, new ViewportState(1), Style.Default, showScrollbar: false)
            .Render(new Rect(0, 0, 10, 2), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("line1", rows[0]);
        Assert.StartsWith("line2", rows[1]);
    }

    [Fact]
    public void ViewportState_EndKeyScrollsToBottom()
    {
        var state = ViewportState.Top.HandleKey(
            new KeyMsg(ConsoleKey.End, '\0', false, false, false), contentHeight: 10, visibleHeight: 4);

        Assert.Equal(6, state.Offset);
    }

    [Fact]
    public void Viewport_DrawsScrollbarOnlyWhenContentOverflows()
    {
        var overflowing = new CellBuffer(10, 4);
        var manyLines = Enumerable.Range(0, 20).Select(i => $"line{i}").ToArray();
        new Viewport(manyLines, ViewportState.Top, Style.Default).Render(new Rect(0, 0, 10, 4), overflowing);
        var trackChar = overflowing[9, 0].Rune;
        Assert.True(trackChar == new Rune('█') || trackChar == new Rune('│'));

        var fitting = new CellBuffer(10, 4);
        new Viewport(["a", "b"], ViewportState.Top, Style.Default).Render(new Rect(0, 0, 10, 4), fitting);
        Assert.Equal(new Rune(' '), fitting[9, 0].Rune);
    }

    [Fact]
    public void Table_TwoStarColumns_SplitEvenlyAndFillWidth()
    {
        var columns = new[]
        {
            new TableColumn("Left", ColumnWidth.Star()),
            new TableColumn("Right", ColumnWidth.Star()),
        };
        var buffer = new CellBuffer(21, 1);
        new Table(columns, Array.Empty<IReadOnlyList<Span>>(), Style.Default, Style.Default)
            .Render(new Rect(0, 0, 21, 1), buffer);

        var row = ToRows(buffer)[0];
        // 21 columns = two 10-wide columns and the one-column separator, so the split is even and fills the width.
        Assert.Equal("Left", row[..4]);
        Assert.Equal('│', row[10]);
        Assert.Equal("Right", row.Substring(11, 5));
    }

    [Fact]
    public void ListView_HitTest_ReturnsClickedIndex_OrNullOutsideItems()
    {
        var area = new Rect(0, 0, 10, 5);

        Assert.Equal(2, ListView.HitTest(area, itemCount: 4, selectedIndex: 0, clickY: 2));
        Assert.Null(ListView.HitTest(area, itemCount: 4, selectedIndex: 0, clickY: 4));
    }

    [Fact]
    public void Table_StarColumnsResolveProportionallyToAvailableWidth()
    {
        var columns = new[]
        {
            new TableColumn("Name", ColumnWidth.Star(2)),
            new TableColumn("Status", ColumnWidth.Fixed(6)),
            new TableColumn("Notes", ColumnWidth.Star(1)),
        };
        var rows = Array.Empty<IReadOnlyList<Span>>();

        var narrow = new CellBuffer(30, 1);
        new Table(columns, rows, Style.Default, Style.Default).Render(new Rect(0, 0, 30, 1), narrow);
        var narrowRow = ToRows(narrow)[0];

        var wide = new CellBuffer(60, 1);
        new Table(columns, rows, Style.Default, Style.Default).Render(new Rect(0, 0, 60, 1), wide);
        var wideRow = ToRows(wide)[0];

        // Columns fill the full width: 14+1+6+1+8 = 30 and 34+1+6+1+18 = 60. The old values (14 and 34) came from
        // subtracting the separators twice, which left the last column short.
        Assert.Equal(15, narrowRow.IndexOf("Status", StringComparison.Ordinal));
        Assert.Equal(35, wideRow.IndexOf("Status", StringComparison.Ordinal));
    }

    [Fact]
    public void ProgressBar_FractionalBlocks_ShowSubCellProgress()
    {
        var buffer = new CellBuffer(4, 1);

        new ProgressBar(0.3125, Style.Default.WithForeground(Color.Green), Style.Default.WithForeground(Color.DarkGray))
            .UseFractionalBlocks()
            .Render(new Rect(0, 0, 4, 1), buffer);

        Assert.Equal(new Rune('█'), buffer[0, 0].Rune);
        Assert.Equal(new Rune('▎'), buffer[1, 0].Rune);
        Assert.Equal(new Rune(' '), buffer[2, 0].Rune);
    }

    [Fact]
    public void StatusBar_RendersLeftAndRightSegments()
    {
        var buffer = new CellBuffer(20, 1);

        new StatusBar(
            [new Span(" left", Style.Default.WithForeground(Color.Cyan))],
            [new Span("right ", Style.Default.WithForeground(Color.Yellow))],
            Style.Default.WithForeground(Color.DarkGray))
            .Render(new Rect(0, 0, 20, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.StartsWith(" left", row);
        Assert.EndsWith("right ", row);
    }

    [Fact]
    public void LogViewport_AppliesHighlightStyleToMatchingText()
    {
        var buffer = new CellBuffer(20, 1);
        var errorStyle = Style.Default.WithForeground(Color.Red).WithBold();

        new LogViewport(["12:00 ERROR boom"], ViewportState.Top, Style.Default, [new LogHighlightRule("ERROR", errorStyle)], showScrollbar: false)
            .Render(new Rect(0, 0, 20, 1), buffer);

        Assert.Equal(errorStyle, buffer[6, 0].Style);
        Assert.Equal(errorStyle, buffer[10, 0].Style);
        Assert.Equal(Style.Default, buffer[0, 0].Style);
    }

    [Fact]
    public void TaskList_RendersProgressAndStateStyles()
    {
        var buffer = new CellBuffer(40, 2);
        var theme = Theme.Dark;

        new TaskList(
            [
                new TaskListItem("download", 0.5, TaskListItemState.Running),
                new TaskListItem("config", 1.0, TaskListItemState.Succeeded),
            ],
            spinnerFrame: 0,
            theme)
            .Render(new Rect(0, 0, 40, 2), buffer);

        Assert.Equal(theme.Primary, buffer[0, 0].Style);
        Assert.Equal(theme.Success, buffer[0, 1].Style);
        Assert.Contains("50%", ToRows(buffer)[0], StringComparison.Ordinal);
    }

    [Fact]
    public void CommandMenu_RendersGroupsShortcutsMarkerAndActiveBadge()
    {
        var buffer = new CellBuffer(40, 5);
        var theme = Theme.Dark;

        new CommandMenu(
            [
                new CommandMenuItem("Models", "Roster", '1', Active: true),
                new CommandMenuItem("Models", "Find Models", '2'),
            ],
            selectedIndex: 0,
            theme)
            .Render(new Rect(0, 0, 40, 5), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("Models", rows[0]);
        Assert.Contains("▶", rows[1], StringComparison.Ordinal);
        Assert.Contains("1.", rows[1], StringComparison.Ordinal);
        Assert.Contains("(active)", rows[1], StringComparison.Ordinal);
        Assert.Equal(theme.Accent.WithBold(), buffer[1, 1].Style);
        Assert.Equal(theme.Text.WithBold(), buffer[6, 1].Style);
    }

    [Fact]
    public void CommandMenu_HitTest_RejectsClicksOutsideHorizontalBounds()
    {
        var area = new Rect(5, 10, 40, 5);
        var items = new[]
        {
            new CommandMenuItem("Models", "Roster", '1'),
            new CommandMenuItem("Models", "Find Models", '2'),
        };

        Assert.Equal(0, CommandMenu.HitTest(area, items, clickX: 5, clickY: 11));
        Assert.Null(CommandMenu.HitTest(area, items, clickX: 4, clickY: 11));
        Assert.Null(CommandMenu.HitTest(area, items, clickX: 45, clickY: 11));
    }

    [Fact]
    public void ActionRequiredPanel_RendersSummaryDetailsAndActions()
    {
        var buffer = new CellBuffer(50, 8);
        var theme = Theme.Dark;

        new ActionRequiredPanel(
            "Approval",
            "Run shell command?",
            [
                new ActionChoice("Allow", 'y', IsDefault: true),
                new ActionChoice("Deny", 'n', IsDestructive: true),
            ],
            new ActionRequiredState(1),
            theme,
            ActionRequiredSeverity.Danger,
            ["dotnet test", "This may take a while"])
            .Render(new Rect(0, 0, 50, 8), buffer);

        var rows = ToRows(buffer);
        Assert.Contains("Approval", rows[0], StringComparison.Ordinal);
        Assert.Contains("[danger]", rows[1], StringComparison.Ordinal);
        Assert.Contains("Run shell command?", rows[1], StringComparison.Ordinal);
        Assert.Contains("dotnet test", rows[2], StringComparison.Ordinal);
        Assert.Contains("[y] Allow", rows[5], StringComparison.Ordinal);
        Assert.Contains("[n] Deny", rows[6], StringComparison.Ordinal);
        Assert.Equal(theme.Error.WithBold(), buffer[1, 6].Style);
    }

    [Fact]
    public void ActionRequiredPanel_HitTest_ReturnsBottomAlignedActionIndex()
    {
        var area = new Rect(0, 0, 40, 6);

        Assert.Null(ActionRequiredPanel.HitTest(area, actionCount: 2, clickY: 2));
        Assert.Equal(0, ActionRequiredPanel.HitTest(area, actionCount: 2, clickY: 3));
        Assert.Equal(1, ActionRequiredPanel.HitTest(area, actionCount: 2, clickY: 4));
        Assert.Null(ActionRequiredPanel.HitTest(area, actionCount: 2, clickY: 5));
    }

    [Fact]
    public void ActionRequiredPanel_HitTest_RejectsClicksOutsideHorizontalBounds()
    {
        var area = new Rect(10, 0, 40, 6);

        Assert.Equal(0, ActionRequiredPanel.HitTest(area, actionCount: 2, clickX: 10, clickY: 3));
        Assert.Null(ActionRequiredPanel.HitTest(area, actionCount: 2, clickX: 9, clickY: 3));
        Assert.Null(ActionRequiredPanel.HitTest(area, actionCount: 2, clickX: 50, clickY: 3));
    }

    [Fact]
    public void ActionRequiredState_HandlesNavigationAndShortcuts()
    {
        var state = new ActionRequiredState(0);

        state = state.HandleKey(new KeyMsg(ConsoleKey.DownArrow, '\0', false, false, false), actionCount: 2);
        Assert.Equal(1, state.SelectedIndex);

        state = state.HandleKey(new KeyMsg(ConsoleKey.DownArrow, '\0', false, false, false), actionCount: 2);
        Assert.Equal(0, state.SelectedIndex);

        state = state.HandleKey(new KeyMsg(ConsoleKey.End, '\0', false, false, false), actionCount: 3);
        Assert.Equal(2, state.SelectedIndex);

        var shortcut = ActionRequiredState.ShortcutIndex(
            [new ActionChoice("Allow", 'y'), new ActionChoice("Deny", 'n')],
            new KeyMsg(ConsoleKey.N, 'N', false, false, false));

        Assert.Equal(1, shortcut);
    }

    [Fact]
    public void TranscriptView_RendersRoleHeadersAndWrappedBodies()
    {
        var buffer = new CellBuffer(12, 5);
        var theme = Theme.Dark;

        new TranscriptView(
            [new TranscriptEntry(TranscriptRole.User, "one two three", "Prompt")],
            ViewportState.Top,
            theme,
            showScrollbar: false)
            .Render(new Rect(0, 0, 12, 5), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("You: Prompt", rows[0]);
        Assert.StartsWith("  one two", rows[1]);
        Assert.StartsWith("  three", rows[2]);
        Assert.Equal(theme.Warning.WithBold(), buffer[0, 0].Style);
        Assert.Equal(theme.Text, buffer[2, 1].Style);
    }

    [Fact]
    public void TranscriptView_RendersAssistantTitleWithoutRolePrefix()
    {
        var buffer = new CellBuffer(20, 3);

        new TranscriptView(
            [new TranscriptEntry(TranscriptRole.Assistant, "streamed answer", "qwen3-coder")],
            ViewportState.Top,
            Theme.Dark,
            showScrollbar: false)
            .Render(new Rect(0, 0, 20, 3), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("qwen3-coder", rows[0]);
        Assert.False(rows[0].StartsWith("Assistant:", StringComparison.Ordinal));
    }

    [Fact]
    public void TranscriptView_RendersCollapsedEntriesWithoutBody()
    {
        var buffer = new CellBuffer(20, 3);

        new TranscriptView(
            [new TranscriptEntry(TranscriptRole.Tool, "hidden output", "Shell", Collapsed: true)],
            ViewportState.Top,
            Theme.Dark,
            showScrollbar: false)
            .Render(new Rect(0, 0, 20, 3), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("Tool: Shell", rows[0]);
        Assert.StartsWith("  ...", rows[1]);
        Assert.DoesNotContain("hidden", rows[1], StringComparison.Ordinal);
    }

    [Fact]
    public void TranscriptView_RendersOptionalDisclosureControls()
    {
        var buffer = new CellBuffer(24, 5);

        new TranscriptView(
            [
                new TranscriptEntry(TranscriptRole.User, "visible input", "You"),
                new TranscriptEntry(TranscriptRole.Tool, "hidden output", "Shell", Collapsed: true)
            ],
            ViewportState.Top,
            Theme.Dark,
            showScrollbar: false,
            showDisclosureControls: true)
            .Render(new Rect(0, 0, 24, 5), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("▾ You", rows[0]);
        Assert.StartsWith("▸ Tool: Shell", rows[3]);
    }

    [Fact]
    public void TranscriptView_RendersTimelineRows()
    {
        var buffer = new CellBuffer(32, 6);

        new TranscriptView(
            [
                new TranscriptEntry(TranscriptRole.System, "Task finished.", "Complete"),
                new TranscriptEntry(TranscriptRole.Tool, "full diagnostic output", "compile_check", Collapsed: true)
            ],
            ViewportState.Top,
            Theme.Dark,
            showScrollbar: false,
            showDisclosureControls: true,
            timelineStyle: true)
            .Render(new Rect(0, 0, 32, 6), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("▾ ✓ SYSTEM: Complete: Task", rows[0]);
        Assert.StartsWith("▸ ▣ TOOL: compile_check: full", rows[3]);
        Assert.DoesNotContain("full diagnostic", rows[4], StringComparison.Ordinal);
    }

    [Fact]
    public void TranscriptView_TimelineSuppressesGenericHumanAndAssistantOperationLabels()
    {
        var buffer = new CellBuffer(48, 5);

        new TranscriptView(
            [
                new TranscriptEntry(TranscriptRole.User, "hello", "You"),
                new TranscriptEntry(TranscriptRole.Assistant, "hello back", "qwen3-coder:30b")
            ],
            ViewportState.Top,
            Theme.Dark,
            showScrollbar: false,
            showDisclosureControls: true,
            timelineStyle: true)
            .Render(new Rect(0, 0, 48, 5), buffer);

        var rows = ToRows(buffer);
        Assert.StartsWith("▾ ● YOU: hello", rows[0]);
        Assert.DoesNotContain("Prompt", rows[0], StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("▾ ◆ qwen3-coder:30b: hello back", rows[3]);
        Assert.DoesNotContain("ASSISTANT", rows[3], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TranscriptView_MeasuresWrappedHeightAndDrawsScrollbarWhenOverflowing()
    {
        var entries = new[]
        {
            new TranscriptEntry(TranscriptRole.Assistant, "one two three four five six"),
            new TranscriptEntry(TranscriptRole.Error, "boom"),
        };
        var buffer = new CellBuffer(16, 3);

        new TranscriptView(entries, ViewportState.Top, Theme.Dark)
            .Render(new Rect(0, 0, 16, 3), buffer);

        Assert.True(TranscriptView.MeasureHeight(entries, width: 15) > 3);
        Assert.NotEqual(new Rune(' '), buffer[15, 0].Rune);
    }

    [Fact]
    public void TranscriptView_MeasureHeight_AccountsForReservedScrollbarColumn()
    {
        var entries = new[]
        {
            new TranscriptEntry(TranscriptRole.Assistant, "abcd efgh"),
        };

        var withScrollbar = TranscriptView.MeasureHeight(entries, width: 11, showScrollbar: true);
        var withoutScrollbar = TranscriptView.MeasureHeight(entries, width: 11, showScrollbar: false);

        Assert.True(withScrollbar > withoutScrollbar);
    }

    [Fact]
    public void TranscriptView_HitTest_ReturnsEntryIndexForRenderedRows()
    {
        var entries = new[]
        {
            new TranscriptEntry(TranscriptRole.User, "one two three", "Prompt"),
            new TranscriptEntry(TranscriptRole.Assistant, "answer"),
        };
        var area = new Rect(0, 0, 12, 5);

        Assert.Equal(0, TranscriptView.HitTest(area, entries, ViewportState.Top, clickX: 0, clickY: 0, showScrollbar: false));
        Assert.Equal(0, TranscriptView.HitTest(area, entries, ViewportState.Top, clickX: 2, clickY: 2, showScrollbar: false));
        Assert.Null(TranscriptView.HitTest(area, entries, ViewportState.Top, clickX: 0, clickY: 3, showScrollbar: false));
        Assert.Equal(1, TranscriptView.HitTest(area, entries, ViewportState.Top, clickX: 0, clickY: 4, showScrollbar: false));
    }

    [Fact]
    public void TranscriptView_HitTest_UsesScrollOffsetAndIgnoresScrollbarColumn()
    {
        var entries = new[]
        {
            new TranscriptEntry(TranscriptRole.User, "first"),
            new TranscriptEntry(TranscriptRole.Assistant, "second"),
        };
        var area = new Rect(0, 0, 12, 2);

        Assert.Equal(1, TranscriptView.HitTest(area, entries, new ViewportState(3), clickX: 0, clickY: 1));
        Assert.Null(TranscriptView.HitTest(area, entries, new ViewportState(3), clickX: 11, clickY: 1));
    }

    [Fact]
    public void TypewriterText_RevealsTextElementPrefix()
    {
        var buffer = new CellBuffer(10, 1);

        new TypewriterText("a😀b", visibleTextElements: 2, Style.Default)
            .Render(new Rect(0, 0, 10, 1), buffer);

        Assert.StartsWith("a😀", ToRows(buffer)[0]);
    }

    [Fact]
    public void CountdownLine_RendersActionAndRemainingSeconds()
    {
        var buffer = new CellBuffer(50, 1);

        new CountdownLine(3, "Launch", Style.Default)
            .Render(new Rect(0, 0, 50, 1), buffer);

        var row = ToRows(buffer)[0];
        Assert.Contains("Launch", row, StringComparison.Ordinal);
        Assert.Contains("3s", row, StringComparison.Ordinal);
    }

    [Fact]
    public void GlowText_ChangesStyleAcrossPhase()
    {
        var low = new Color(10, 20, 30);
        var high = new Color(200, 210, 220);
        var first = new CellBuffer(10, 1);
        var second = new CellBuffer(10, 1);

        new GlowText("glow", 0, low, high).Render(new Rect(0, 0, 10, 1), first);
        new GlowText("glow", Math.PI / 2, low, high).Render(new Rect(0, 0, 10, 1), second);

        Assert.NotEqual(first[0, 0].Style, second[0, 0].Style);
    }
}

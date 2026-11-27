namespace OpenTail.TUI.Tests;

using System.Reflection;

// Regression tests for the must-fix and should-fix items from the Sonnet review of the library at fc89e57.
public class SecondPassFixTests
{
    private static string Row(CellBuffer buffer, int y = 0)
    {
        var sb = new StringBuilder();
        for (var x = 0; x < buffer.Width; x++)
            sb.Append(buffer[x, y].Rune.ToString());
        return sb.ToString();
    }

    private static KeyMsg Key(ConsoleKey key, char ch = '\0') => new(key, ch, false, false, false);

    // ---- VisualEffects / RainbowText (must-fix) ----------------------------------------------

    [Fact]
    public void HsvToRgb_NonFiniteHue_DoesNotThrow()
    {
        var exception = Record.Exception(() =>
        {
            VisualEffects.HsvToRgb(double.NaN, 1, 1);
            VisualEffects.HsvToRgb(double.PositiveInfinity, 1, 1);
            VisualEffects.HsvToRgb(double.NegativeInfinity, 1, 1);
        });

        Assert.Null(exception);
    }

    [Fact]
    public void HsvToRgb_SaturationAndValueOutsideTheRange_AreClamped()
    {
        // Saturation 2 is clamped to 1, which gives pure red for hue 0.
        var color = VisualEffects.HsvToRgb(0, 2, 1);

        Assert.Equal(255, color.R);
        Assert.Equal(0, color.G);
        Assert.Equal(0, color.B);
    }

    [Fact]
    public void RainbowText_NaNPhase_RendersWithoutThrowing()
    {
        var buffer = new CellBuffer(10, 1);

        var exception = Record.Exception(() =>
            new RainbowText("hello", phase: double.NaN).Render(new Rect(0, 0, 10, 1), buffer));

        Assert.Null(exception);
        Assert.Equal('h', buffer[0, 0].Rune.Value);
    }

    // ---- SubModel (must-fix area; should-fix) ------------------------------------------------

    private sealed record ChildModel(bool Quit) : IModel
    {
        public Cmd? Init() => Quit ? Cmds.Quit() : Cmds.Batch(Echo('a'), Echo('b'));

        public (IModel Model, Cmd? Cmd) Update(IMsg msg) => (this, null);

        public void View(Rect area, CellBuffer buffer)
        {
        }

        private static Cmd Echo(char c) =>
            _ => Task.FromResult<IMsg?>(new KeyMsg(ConsoleKey.NoName, c, false, false, false));
    }

    [Fact]
    public async Task SubModel_ChildBatch_EachCommandIsWrappedAndRuns()
    {
        var sub = new SubModel<ChildModel>(new ChildModel(Quit: false));

        var init = sub.Init();
        var batch = await init!(TestContext.Current.CancellationToken);

        // The batch reaches MessageLoop unwrapped, so each child command has to be routed by itself. Before the
        // fix, the whole batch was wrapped in one SubModelMsg and the child ignored it.
        var wrapped = Assert.IsType<BatchMsg>(batch);
        Assert.Equal(2, wrapped.Cmds.Count);
        foreach (var cmd in wrapped.Cmds)
            Assert.IsType<SubModelMsg>(await cmd(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SubModel_ChildQuit_ReachesTheAppUnwrapped()
    {
        var sub = new SubModel<ChildModel>(new ChildModel(Quit: true));

        var result = await sub.Init()!(TestContext.Current.CancellationToken);

        // A child quitting quits the app. Wrapping QuitMsg meant nothing above the child saw it.
        Assert.IsType<QuitMsg>(result);
    }

    // ---- PastePreview (should-fix) -----------------------------------------------------------

    [Fact]
    public void PastePreview_OneLineInATwoRowArea_ShowsTheLine()
    {
        var buffer = new CellBuffer(20, 2);

        new PastePreview(PasteSummary.FromText("alpha"), Theme.Dark).Render(new Rect(0, 0, 20, 2), buffer);

        var rendered = Row(buffer, 1);
        Assert.Contains("alpha", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("more", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void PastePreview_HiddenLines_ReserveARowForTheCount()
    {
        var buffer = new CellBuffer(30, 4);

        // Header plus three rows: two lines shown, then a row counting the three hidden ones.
        new PastePreview(PasteSummary.FromText("a\nb\nc\nd\ne"), Theme.Dark).Render(new Rect(0, 0, 30, 4), buffer);

        Assert.Contains("3 more lines", Row(buffer, 3), StringComparison.Ordinal);
    }

    // ---- ActionRequiredPanel (should-fix) ----------------------------------------------------

    [Fact]
    public void ActionRequiredPanel_HitTestWithoutSelection_AnswersOnlyWhenEveryActionIsShown()
    {
        var area = new Rect(0, 0, 40, 6);

        // Three action rows for five actions: the window depends on the selection, so no answer.
        Assert.Null(ActionRequiredPanel.HitTest(area, 5, 1, 4));
        // Two actions fit: the answer is the same as before.
        Assert.Equal(1, ActionRequiredPanel.HitTest(area, 2, 1, 4));
    }

    // ---- InputModal (should-fix) -------------------------------------------------------------

    [Fact]
    public void InputModal_WidthLargerThanTheContainer_DrawsNothingBeyondIt()
    {
        var buffer = new CellBuffer(40, 10);

        InputModal.Draw(
            new Rect(0, 0, 30, 10), buffer, width: 60, height: 7,
            title: "Title", titleStyle: Style.Default, prompt: "Prompt", promptStyle: Style.Default,
            fillStyle: Style.Default, inputState: new TextInputState("a long value that scrolls", 26),
            textStyle: Style.Default, cursorStyle: Style.Default);

        for (var y = 0; y < 10; y++)
            for (var x = 30; x < 40; x++)
                Assert.Equal(Cell.Empty, buffer[x, y]);
    }

    // ---- NumberInput (should-fix) ------------------------------------------------------------

    [Fact]
    public void NumberInput_NegatingOutsideTheRange_ClampsToTheRange()
    {
        var state = new NumberInputState(-100, Min: -100, Max: 10).HandleKey(Key(ConsoleKey.NoName, '-'));

        Assert.Equal(10, state.Value);
    }

    // ---- TextInput / TextArea default state (should-fix) -------------------------------------

    [Fact]
    public void DefaultTextInputState_ReadsAsEmptyAndHandlesKeys()
    {
        var state = default(TextInputState);

        Assert.Equal(string.Empty, state.Value);
        Assert.Equal(0, state.HandleKey(Key(ConsoleKey.RightArrow)).Cursor);
    }

    [Fact]
    public void DefaultTextAreaState_ReadsAsEmptyAndRenders()
    {
        var state = default(TextAreaState);
        var buffer = new CellBuffer(5, 2);

        var exception = Record.Exception(() =>
        {
            new TextArea(state, Style.Default, Style.Default).Render(new Rect(0, 0, 5, 2), buffer);
            state.HandleKey(Key(ConsoleKey.Enter, '\n'));
        });

        Assert.Null(exception);
        Assert.Equal(string.Empty, state.Value);
    }

    // ---- Calendar (should-fix) ---------------------------------------------------------------

    [Fact]
    public void Calendar_MonthWithSixWeekRows_DoesNotDrawBelowTheArea()
    {
        // Find a 2026 month whose days need six week rows.
        var month = Enumerable.Range(1, 12)
            .Select(m => new DateTime(2026, m, 1))
            .First(d => (int)d.DayOfWeek + DateTime.DaysInMonth(d.Year, d.Month) > 35);
        var buffer = new CellBuffer(22, 9);

        new Calendar(month).Render(new Rect(0, 0, 22, 8), buffer);

        for (var x = 0; x < 22; x++)
            Assert.Equal(Cell.Empty, buffer[x, 8]);
    }

    // ---- Layout (should-fix) -----------------------------------------------------------------

    [Fact]
    public void Layout_MaxBesideFill_GivesTheMaxItsLimit()
    {
        var parts = Layout.Horizontal()
            .Constraints(new Constraint.Max(20), new Constraint.Fill())
            .Split(new Rect(0, 0, 100, 5));

        Assert.Equal(20, parts[0].Width);
        Assert.Equal(80, parts[1].Width);
    }

    // ---- TextArea horizontal scroll (should-fix) ---------------------------------------------

    [Fact]
    public void TextArea_LineLongerThanTheArea_ScrollsSoTheCursorStaysVisible()
    {
        var buffer = new CellBuffer(10, 1);
        var state = new TextAreaState("abcdefghijklmnopqrstuvwxyzABCD", 30);

        new TextArea(state, Style.Default, Style.Default).Render(new Rect(0, 0, 10, 1), buffer);

        // The cursor sits after the last character, so the visible window ends there: 9 characters and the cursor cell.
        Assert.StartsWith("vwxyzABCD", Row(buffer), StringComparison.Ordinal);
    }

    // ---- CellBuffer combining marks (should-fix) ---------------------------------------------

    [Fact]
    public void SetText_CombiningMark_StaysOnItsBaseCell()
    {
        var buffer = new CellBuffer(4, 1);

        buffer.SetText(0, 0, "éx", Style.Default, 4);

        Assert.Equal('e', buffer[0, 0].Rune.Value);
        Assert.Equal("́", buffer[0, 0].Marks);
        Assert.Equal('x', buffer[1, 0].Rune.Value);
    }

    [Fact]
    public void AnsiWriter_CombiningMark_IsWrittenAfterItsBase()
    {
        var buffer = new CellBuffer(4, 1);
        buffer.SetText(0, 0, "éx", Style.Default, 4);

        var writer = typeof(Cell).Assembly.GetType("OpenTail.TUI.Terminal.AnsiWriter", throwOnError: true)!;
        var build = writer.GetMethod("BuildPatches", BindingFlags.Public | BindingFlags.Static)!;
        var output = (string)build.Invoke(null, new object[] { buffer.Diff(new CellBuffer(4, 1)), Type.Missing })!;

        Assert.Contains("éx", output, StringComparison.Ordinal);
    }

    // ---- Wide glyphs at the last column (should-fix) -----------------------------------------

    [Fact]
    public void RainbowText_WideGlyphWithOneColumnLeft_IsNotDrawn()
    {
        var buffer = new CellBuffer(3, 1);

        new RainbowText("日").Render(new Rect(0, 0, 1, 1), buffer);

        Assert.Equal(Cell.Empty, buffer[0, 0]);
    }

    [Fact]
    public void Marquee_WideGlyphWithOneColumnLeft_IsNotDrawn()
    {
        var buffer = new CellBuffer(3, 1);

        new Marquee("日本語").Render(new Rect(0, 0, 1, 1), buffer);

        Assert.Equal(Cell.Empty, buffer[0, 0]);
    }
}

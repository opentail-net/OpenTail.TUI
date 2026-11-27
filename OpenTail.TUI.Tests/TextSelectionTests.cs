namespace OpenTail.TUI.Tests;

using OpenTail.TUI.Terminal;

// Selection in a single-line field, and the copy, cut and paste that act on it. The keys are the ones a terminal sends: Shift
// with an arrow extends the selection, Ctrl+A selects everything, and Ctrl+C, Ctrl+X and Ctrl+V are the clipboard commands.
public class TextSelectionTests
{
    private static KeyMsg Key(ConsoleKey key, bool shift = false, bool control = false, char c = '\0') =>
        new(key, c, shift, false, control);

    private static KeyMsg Typed(char c) => new(ConsoleKey.A, c, false, false, false);

    private sealed class FakeClipboard : IClipboard
    {
        public string? Stored;

        public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(Stored);

        public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
        {
            Stored = text;
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public void ShiftRight_ExtendsTheSelection()
    {
        var state = new TextInputState("abc", 0);

        state = state.HandleKey(Key(ConsoleKey.RightArrow, shift: true));
        Assert.Equal("a", state.SelectedText);

        state = state.HandleKey(Key(ConsoleKey.RightArrow, shift: true));
        Assert.Equal("ab", state.SelectedText);
    }

    [Fact]
    public void ARightArrowWithoutShift_EndsTheSelectionAtItsEnd()
    {
        var state = new TextInputState("abc", 0)
            .HandleKey(Key(ConsoleKey.RightArrow, shift: true))
            .HandleKey(Key(ConsoleKey.RightArrow, shift: true))
            .HandleKey(Key(ConsoleKey.RightArrow));

        Assert.False(state.HasSelection);
        Assert.Equal(2, state.Cursor);
    }

    [Fact]
    public void ALeftArrowWithASelection_CollapsesToItsStart()
    {
        var state = new TextInputState("abc", 0).SelectAll().HandleKey(Key(ConsoleKey.LeftArrow));

        Assert.False(state.HasSelection);
        Assert.Equal(0, state.Cursor);
    }

    [Fact]
    public void ShiftHome_SelectsBackToTheStart()
    {
        var state = new TextInputState("abcd", 4).HandleKey(Key(ConsoleKey.Home, shift: true));

        Assert.Equal("abcd", state.SelectedText);
    }

    [Fact]
    public void CtrlA_SelectsEverything()
    {
        var state = new TextInputState("hello", 2).HandleKey(Key(ConsoleKey.A, control: true, c: '\u0001'));

        Assert.Equal("hello", state.SelectedText);
    }

    [Fact]
    public void TypedText_ReplacesTheSelection()
    {
        var state = new TextInputState("hello", 0).SelectAll().HandleKey(Typed('x'));

        Assert.Equal("x", state.Value);
        Assert.False(state.HasSelection);
    }

    [Fact]
    public void Backspace_DeletesOnlyTheSelection()
    {
        var state = new TextInputState("abcd", 0)
            .HandleKey(Key(ConsoleKey.RightArrow, shift: true))
            .HandleKey(Key(ConsoleKey.RightArrow, shift: true))
            .HandleKey(Key(ConsoleKey.Backspace));

        Assert.Equal("cd", state.Value);
    }

    [Fact]
    public void Paste_ReplacesTheSelection()
    {
        var state = new TextInputState("hello world", 0).SelectAll().Insert("bye");

        Assert.Equal("bye", state.Value);
    }

    [Fact]
    public void MoveCursorTo_EndsTheSelection()
    {
        var state = new TextInputState("abc", 0).SelectAll().MoveCursorTo(1);

        Assert.False(state.HasSelection);
    }

    [Fact]
    public void Render_DrawsTheSelectedCellsInReverse()
    {
        var buffer = new CellBuffer(6, 1);
        var state = new TextInputState("abc", 3).SelectAll();

        new TextInput(state, Style.Default, Style.Default).Render(new Rect(0, 0, 6, 1), buffer);

        Assert.True(buffer[0, 0].Style.Reverse);
        Assert.True(buffer[1, 0].Style.Reverse);
        Assert.True(buffer[2, 0].Style.Reverse);
        Assert.False(buffer[4, 0].Style.Reverse);
    }

    [Fact]
    public void FormInputs_CtrlA_ThenCut_RemovesTheText_AndSelectedTextIsWhatCopiesIt()
    {
        var form = FormInputs.Create(new[] { new FormInputField("name", "Name", "abc") });

        var selected = form.Update(Key(ConsoleKey.A, control: true, c: '\u0001'));
        Assert.Equal("abc", selected.SelectedText);

        var cut = selected.Cut();
        Assert.Equal(string.Empty, cut.ValueOf("name"));
        Assert.Null(cut.SelectedText);
    }

    [Fact]
    public async Task SetClipboard_CopiesTheText_AndProducesNoMessage()
    {
        var clipboard = new FakeClipboard();

        var message = await Cmds.SetClipboard(clipboard, "copied")(TestContext.Current.CancellationToken);

        Assert.Equal("copied", clipboard.Stored);
        Assert.Null(message);
    }

    [Fact]
    public async Task ReadClipboardAsPaste_ProducesThePasteMessage_OrNothingWhenEmpty()
    {
        var clipboard = new FakeClipboard { Stored = "from elsewhere" };

        var message = await Cmds.ReadClipboardAsPaste(clipboard)(TestContext.Current.CancellationToken);
        Assert.Equal(new PasteMsg("from elsewhere"), message);

        clipboard.Stored = string.Empty;
        Assert.Null(await Cmds.ReadClipboardAsPaste(clipboard)(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CtrlV_ReadsTheClipboard_AndTheTextArrivesAsAPaste()
    {
        var clipboard = new FakeClipboard { Stored = "pasted" };
        var host = new TuiTestHost(new CopyPasteModel(FormInputs.Create(new[] { new FormInputField("name", "Name") }), clipboard), 40, 4);

        host.Send(Key(ConsoleKey.V, control: true, c: '\u0016'));

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (host.DrainPending() == 0)
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("the paste command did not produce its message");

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal("pasted", ((CopyPasteModel)host.Model).Inputs.ValueOf("name"));
    }

    private sealed class CopyPasteModel(FormInputs inputs, IClipboard clipboard) : IModel
    {
        public FormInputs Inputs { get; private set; } = inputs;

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg)
        {
            if (msg is KeyMsg { Key: ConsoleKey.V, Control: true })
                return (this, Cmds.ReadClipboardAsPaste(clipboard));

            Inputs = Inputs.Update(msg);
            return (this, null);
        }

        public void View(Rect area, CellBuffer buffer)
        {
        }
    }
}

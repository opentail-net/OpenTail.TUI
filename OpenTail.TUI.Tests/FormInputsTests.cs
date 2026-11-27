namespace OpenTail.TUI.Tests;

// A form of text fields as a model keeps it: keys go to the focused field, Tab moves focus, paste goes into the focused field,
// and the rows drawn follow the focus. The model examples use only Update and Fields, which is the simple path.
public class FormInputsTests
{
    private static KeyMsg Typed(char c) => new(ConsoleKey.A, c, false, false, false);

    private static KeyMsg Key(ConsoleKey key, char c = '\0') => new(key, c, false, false, false);

    private static KeyMsg Tab(bool shift = false) => new(ConsoleKey.Tab, '\t', shift, false, false);

    private static FormInputs TwoFields(string name = "", string email = "") => FormInputs.Create(
    [
        new FormInputField("name", "Name", name),
        new FormInputField("email", "Email", email),
    ]);

    [Fact]
    public void Create_FocusesTheFirstEnabledField_AndSkipsADisabledOne()
    {
        var form = FormInputs.Create(
        [
            new FormInputField("a", "A", IsDisabled: true),
            new FormInputField("b", "B"),
            new FormInputField("c", "C"),
        ]);

        Assert.Equal("b", form.Focus.Focused);
        Assert.Equal("c", form.Update(Tab()).Focus.Focused);
    }

    [Fact]
    public void TypedKeys_GoToTheFocusedField_AndTabMovesTheFocus()
    {
        var form = TwoFields();

        form = form.Update(Typed('a'));
        form = form.Update(Tab());
        form = form.Update(Typed('b'));

        Assert.Equal("a", form.ValueOf("name"));
        Assert.Equal("b", form.ValueOf("email"));
    }

    [Fact]
    public void ShiftTab_MovesBack()
    {
        var form = TwoFields().Update(Tab()).Update(Tab(shift: true));

        Assert.Equal("name", form.Focus.Focused);
    }

    [Fact]
    public void Backspace_RemovesFromTheFocusedField()
    {
        var form = TwoFields("ab").Update(Key(ConsoleKey.Backspace, '\b'));

        Assert.Equal("a", form.ValueOf("name"));
    }

    [Fact]
    public void Enter_IsLeftForTheModel_AndIsNotTyped()
    {
        var form = TwoFields("ab").Update(Key(ConsoleKey.Enter, '\r'));

        Assert.Equal("ab", form.ValueOf("name"));
    }

    [Fact]
    public void Paste_GoesIntoTheFocusedField_AtTheCursor_WithLineBreaksAsSpaces()
    {
        var form = TwoFields("hello").Update(new PasteMsg("\nworld"));

        Assert.Equal("hello world", form.ValueOf("name"));
        Assert.Equal("", form.ValueOf("email"));
    }

    [Fact]
    public void Paste_DropsEscapesAndOtherControlCharacters()
    {
        var form = TwoFields().Update(new PasteMsg("a\u001b[31mb\u0007"));

        Assert.Equal("a[31mb", form.ValueOf("name"));
    }

    [Fact]
    public void Paste_AfterTab_GoesToTheNewFocusedField()
    {
        var form = TwoFields().Update(Tab()).Update(new PasteMsg("me@example.com"));

        Assert.Equal("me@example.com", form.ValueOf("email"));
        Assert.Equal("", form.ValueOf("name"));
    }

    [Fact]
    public void AnyOtherMessage_ReturnsTheFormUnchanged()
    {
        var form = TwoFields("x");

        Assert.Equal("x", form.Update(new ResizeMsg(10, 4)).ValueOf("name"));
    }

    [Fact]
    public void Fields_MarksTheFocusedRow_AndShowsTheText()
    {
        var form = TwoFields("Ada").Update(Tab());
        var buffer = new CellBuffer(40, 4);

        new FormLayout(form.Fields(Theme.Dark), form.Focus, Theme.Dark).Render(new Rect(0, 0, 40, 4), buffer);

        Assert.Equal(new Rune(' '), buffer[0, 0].Rune);
        Assert.Equal(new Rune('>'), buffer[0, 1].Rune);
        Assert.Contains("Ada", RowText(buffer, 0), StringComparison.Ordinal);
    }

    [Fact]
    public void Click_FocusesTheFieldUnderIt()
    {
        var form = FormInputs.Create(
        [
            new FormInputField("a", "A"),
            new FormInputField("b", "B"),
            new FormInputField("c", "C"),
        ]);

        var clicked = form.Click(new Rect(0, 0, 40, 6), Theme.Dark, rowGap: 0, clickX: 5, clickY: 2);

        Assert.Equal("c", clicked.Focus.Focused);
    }

    [Fact]
    public void DuplicateIds_AreRefused()
    {
        Assert.Throws<ArgumentException>(() => FormInputs.Create(
        [
            new FormInputField("name", "Name"),
            new FormInputField("name", "Other"),
        ]));
    }

    [Fact]
    public void AnUnknownField_IsAnError()
    {
        Assert.Throws<KeyNotFoundException>(() => TwoFields().ValueOf("nope"));
    }

    [Fact]
    public void ATypedAndPastedForm_ThroughTheHeadlessHost()
    {
        var host = new TuiTestHost(new FormModel(TwoFields()), 40, 4);
        host.Render();

        host.Send(Typed('j'));
        host.Send(Tab());
        host.Send(new PasteMsg("jane@example.com"));
        host.Render();

        var model = (FormModel)host.Model;
        Assert.Equal("j", model.Inputs.ValueOf("name"));
        Assert.Equal("jane@example.com", model.Inputs.ValueOf("email"));
        Assert.Contains("jane@example.com", RowText(host.Frame, 1), StringComparison.Ordinal);
    }

    [Fact]
    public void TextInput_Insert_MakesTabsAndLineBreaksSpaces()
    {
        var state = new TextInputState(string.Empty, 0).Insert("x\ty\r\nz");

        Assert.Equal("x y z", state.Value);
        Assert.Equal(5, state.Cursor);
    }

    [Fact]
    public void TextArea_Insert_KeepsLineBreaks_AndNormalisesThem()
    {
        var state = new TextAreaState(string.Empty, 0).Insert("a\r\nb\rc");

        Assert.Equal("a\nb\nc", state.Value);
        Assert.Equal(5, state.Cursor);
    }

    private static string RowText(CellBuffer buffer, int y)
    {
        var text = new System.Text.StringBuilder();
        for (var x = 0; x < buffer.Width; x++)
            text.Append(buffer[x, y].Rune.ToString());

        return text.ToString();
    }

    private sealed class FormModel(FormInputs inputs) : IModel
    {
        public FormInputs Inputs { get; private set; } = inputs;

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg)
        {
            Inputs = Inputs.Update(msg);
            return (this, null);
        }

        public void View(Rect area, CellBuffer buffer) =>
            new FormLayout(Inputs.Fields(Theme.Dark), Inputs.Focus, Theme.Dark).Render(area, buffer);
    }
}

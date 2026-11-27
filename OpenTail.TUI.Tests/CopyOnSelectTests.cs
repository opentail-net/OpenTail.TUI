namespace OpenTail.TUI.Tests;

using OpenTail.TUI.Terminal;

public class CopyOnSelectTests
{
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

    private static KeyMsg Key(ConsoleKey key, bool shift = false, bool control = false) => new(key, '\0', shift, false, control);

    private static KeyMsg Typed(char ch) => new(ConsoleKey.None, ch, false, false, false);

    [Fact]
    public void TextInput_WhenDisabled_CopiesNothing()
    {
        var before = new TextInputState("hello", 0);
        var after = before.HandleKey(Key(ConsoleKey.RightArrow, shift: true));

        Assert.Null(TextInputState.CopyOnSelect(false, before, after, new FakeClipboard()));
    }

    [Fact]
    public async Task TextInput_ShiftArrows_CopyTheSelectionAsItGrows()
    {
        var clipboard = new FakeClipboard();
        var s0 = new TextInputState("hello", 0);
        var s1 = s0.HandleKey(Key(ConsoleKey.RightArrow, shift: true));
        var s2 = s1.HandleKey(Key(ConsoleKey.RightArrow, shift: true));

        var first = TextInputState.CopyOnSelect(true, s0, s1, clipboard);
        Assert.NotNull(first);
        await first!(TestContext.Current.CancellationToken);
        Assert.Equal("h", clipboard.Stored);

        var second = TextInputState.CopyOnSelect(true, s1, s2, clipboard);
        Assert.NotNull(second);
        await second!(TestContext.Current.CancellationToken);
        Assert.Equal("he", clipboard.Stored);
    }

    [Fact]
    public void TextInput_SelectingTheSameTextAgain_CopiesNothing()
    {
        var selected = new TextInputState("hi", 0).SelectAll();

        Assert.Null(TextInputState.CopyOnSelect(true, selected, selected.HandleKey(Key(ConsoleKey.A, control: true)), new FakeClipboard()));
    }

    [Fact]
    public void TextInput_CollapsingOrTyping_CopiesNothing()
    {
        var selected = new TextInputState("hello", 0).SelectAll();

        Assert.Null(TextInputState.CopyOnSelect(true, selected, selected.HandleKey(Key(ConsoleKey.LeftArrow)), new FakeClipboard()));
        Assert.Null(TextInputState.CopyOnSelect(true, selected, selected.HandleKey(Typed('x')), new FakeClipboard()));
    }

    [Fact]
    public async Task Form_CopiesTheFocusedFieldsSelection()
    {
        var clipboard = new FakeClipboard();
        var form = FormInputs.Create([new FormInputField("name", "Name", "hello")]);
        var after = form.Update(Key(ConsoleKey.LeftArrow, shift: true));

        var cmd = FormInputs.CopyOnSelect(true, form, after, clipboard);
        Assert.NotNull(cmd);
        await cmd!(TestContext.Current.CancellationToken);

        Assert.Equal("o", clipboard.Stored);
    }

    [Fact]
    public void Form_MovingFocus_CopiesNothing()
    {
        var form = FormInputs.Create(
        [
            new FormInputField("name", "Name", "hello"),
            new FormInputField("email", "Email", "x"),
        ]);
        var moved = form.Update(Key(ConsoleKey.Tab));

        Assert.NotEqual(form.Focus.Focused, moved.Focus.Focused);
        Assert.Null(FormInputs.CopyOnSelect(true, form, moved, new FakeClipboard()));
    }

    [Fact]
    public void Form_WhenDisabled_CopiesNothing()
    {
        var form = FormInputs.Create([new FormInputField("name", "Name", "hello")]);
        var after = form.Update(Key(ConsoleKey.LeftArrow, shift: true));

        Assert.Null(FormInputs.CopyOnSelect(false, form, after, new FakeClipboard()));
    }
}

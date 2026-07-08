namespace OpenTail.TUI.Tests;

public class KeyMapTests
{
    [Fact]
    public void Match_ReturnsCommandIdForMatchingKey()
    {
        var map = new KeyMap(
        [
            new KeyBinding("quit", ConsoleKey.Q, "Q", "Quit", 'q'),
            new KeyBinding("refresh", ConsoleKey.F5, "F5", "Refresh"),
        ]);

        var command = map.Match(new KeyMsg(ConsoleKey.Q, 'Q', false, false, false));

        Assert.Equal("quit", command);
    }

    [Fact]
    public void Match_RequiresModifiers()
    {
        var map = new KeyMap([new KeyBinding("save", ConsoleKey.S, "S", "Save", 's', Control: true)]);

        Assert.Null(map.Match(new KeyMsg(ConsoleKey.S, 's', false, false, false)));
        Assert.Equal("save", map.Match(new KeyMsg(ConsoleKey.S, 's', false, false, true)));
    }

    [Fact]
    public void Match_ModifiedBindingDoesNotRequireDisplayChar()
    {
        var map = new KeyMap([new KeyBinding("save", ConsoleKey.S, "S", "Save", 's', Control: true)]);

        Assert.Equal("save", map.Match(new KeyMsg(ConsoleKey.S, '\u0013', false, false, true)));
    }

    [Fact]
    public void Match_RequiresCharWhenBindingSpecifiesOne()
    {
        var map = new KeyMap([new KeyBinding("one", ConsoleKey.D1, "1", "Pick first", '1')]);

        Assert.Null(map.Match(new KeyMsg(ConsoleKey.D1, '!', false, false, false)));
        Assert.Equal("one", map.Match(new KeyMsg(ConsoleKey.D1, '1', false, false, false)));
    }

    [Fact]
    public void ToShortcuts_ProducesShortcutBarItems()
    {
        var shortcuts = new KeyMap([new KeyBinding("quit", ConsoleKey.Q, "Q", "Quit", 'q')]).ToShortcuts();

        var shortcut = Assert.Single(shortcuts);
        Assert.Equal(ConsoleKey.Q, shortcut.Key);
        Assert.Equal("Q", shortcut.Label);
        Assert.Equal("Quit", shortcut.Action);
        Assert.Equal('q', shortcut.Char);
    }

    [Fact]
    public void ToCommands_ProducesCommandPaletteItemsWithChordDetails()
    {
        var commands = new KeyMap([new KeyBinding("save", ConsoleKey.S, "S", "Save", 's', Control: true)]).ToCommands("File");

        var command = Assert.Single(commands);
        Assert.Equal("save", command.Id);
        Assert.Equal("File", command.Group);
        Assert.Equal("Save", command.Label);
        Assert.Equal('s', command.Shortcut);
        Assert.Equal("Ctrl+S", command.Detail);
    }
}

namespace OpenTail.TUI.Tests;

public class CommandRegistryTests
{
    [Fact]
    public void Search_EmptyQueryPreservesRegistrationOrder()
    {
        var registry = new CommandRegistry(
        [
            new CommandDescriptor("open", "File", "Open"),
            new CommandDescriptor("save", "File", "Save"),
        ]);

        var matches = registry.Search("");

        Assert.Equal(["open", "save"], matches.Select(match => match.Command.Id));
    }

    [Fact]
    public void Search_MatchesAliases()
    {
        var registry = new CommandRegistry(
        [
            new CommandDescriptor("models.find", "Models", "Find Models", aliases: ["provider", "catalog"]),
            new CommandDescriptor("settings.open", "Settings", "Open Settings"),
        ]);

        var matches = registry.Search("catalog");

        Assert.Single(matches);
        Assert.Equal("models.find", matches[0].Command.Id);
    }

    [Fact]
    public void Search_MatchesFuzzySubsequence()
    {
        var registry = new CommandRegistry(
        [
            new CommandDescriptor("models.find", "Models", "Find Models"),
            new CommandDescriptor("models.roster", "Models", "Roster"),
        ]);

        var matches = registry.Search("fm");

        Assert.Equal("models.find", matches[0].Command.Id);
    }

    [Fact]
    public void Search_MatchesShortcut()
    {
        var registry = new CommandRegistry(
        [
            new CommandDescriptor("allow", "Approval", "Allow once", shortcut: 'y'),
            new CommandDescriptor("deny", "Approval", "Deny", shortcut: 'n'),
        ]);

        var matches = registry.Search("n");

        Assert.Equal("deny", matches[0].Command.Id);
    }

    [Fact]
    public void Search_RespectsLimit()
    {
        var registry = new CommandRegistry(
        [
            new CommandDescriptor("one", "General", "One"),
            new CommandDescriptor("two", "General", "Two"),
        ]);

        Assert.Single(registry.Search("", limit: 1));
        Assert.Empty(registry.Search("", limit: 0));
        Assert.Empty(registry.Search("", limit: -1));
    }

    [Fact]
    public void ToMenuItems_PreservesRenderableFields()
    {
        var command = new CommandDescriptor(
            "models.roster",
            "Models",
            "Roster",
            shortcut: '1',
            badge: "local",
            active: true,
            detail: "Current model list");
        var items = CommandRegistry.ToMenuItems([new CommandMatch(command, 100)]);

        Assert.Equal("Models", items[0].Group);
        Assert.Equal("Roster", items[0].Label);
        Assert.Equal('1', items[0].Shortcut);
        Assert.Equal("local", items[0].Badge);
        Assert.True(items[0].Active);
        Assert.Equal("Current model list", items[0].Detail);
    }
}

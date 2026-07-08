namespace OpenTail.TUI.Widgets;

public sealed record CommandDescriptor
{
    public CommandDescriptor(
        string id,
        string group,
        string label,
        char shortcut = '\0',
        string? badge = null,
        bool active = false,
        string? detail = null,
        IReadOnlyList<string>? aliases = null)
    {
        Id = id;
        Group = group;
        Label = label;
        Shortcut = shortcut;
        Badge = badge;
        Active = active;
        Detail = detail;
        Aliases = aliases ?? [];
    }

    public string Id { get; }
    public string Group { get; }
    public string Label { get; }
    public char Shortcut { get; }
    public string? Badge { get; }
    public bool Active { get; }
    public string? Detail { get; }
    public IReadOnlyList<string> Aliases { get; }

    public CommandMenuItem ToMenuItem() => new(Group, Label, Shortcut, Badge, Active, Detail);
}

public readonly record struct CommandMatch(CommandDescriptor Command, int Score)
{
    public CommandMenuItem ToMenuItem() => Command.ToMenuItem();
}

public sealed class CommandRegistry(IEnumerable<CommandDescriptor> commands)
{
    private readonly IReadOnlyList<CommandDescriptor> _commands = [.. commands];

    public IReadOnlyList<CommandDescriptor> Commands => _commands;

    public IReadOnlyList<CommandMatch> Search(string? query, int limit = int.MaxValue)
    {
        limit = Math.Max(0, limit);
        if (limit == 0 || _commands.Count == 0)
            return [];

        if (string.IsNullOrWhiteSpace(query))
        {
            return _commands
                .Take(limit)
                .Select(command => new CommandMatch(command, 0))
                .ToArray();
        }

        return _commands
            .Select(command => new CommandMatch(command, Score(command, query)))
            .Where(match => match.Score > 0)
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.Command.Group, StringComparer.Ordinal)
            .ThenBy(match => match.Command.Label, StringComparer.Ordinal)
            .Take(limit)
            .ToArray();
    }

    public static IReadOnlyList<CommandMenuItem> ToMenuItems(IEnumerable<CommandMatch> matches)
    {
        return matches.Select(match => match.ToMenuItem()).ToArray();
    }

    private static int Score(CommandDescriptor command, string query)
    {
        var best = ScoreText(command.Label, query);
        best = Math.Max(best, ScoreText(command.Id, query) - 25);
        best = Math.Max(best, ScoreText(command.Group, query) - 50);
        foreach (var alias in command.Aliases)
            best = Math.Max(best, ScoreText(alias, query) - 10);

        if (command.Shortcut != '\0' && query.Length == 1 && char.ToUpperInvariant(command.Shortcut) == char.ToUpperInvariant(query[0]))
            best = Math.Max(best, 900);

        return best;
    }

    private static int ScoreText(string text, string query)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(query))
            return 0;

        var normalizedText = text.ToUpperInvariant();
        var normalizedQuery = query.ToUpperInvariant();

        if (string.Equals(normalizedText, normalizedQuery, StringComparison.Ordinal))
            return 1000;

        if (normalizedText.StartsWith(normalizedQuery, StringComparison.Ordinal))
            return 850 - Math.Min(200, normalizedText.Length - normalizedQuery.Length);

        var contains = normalizedText.IndexOf(normalizedQuery, StringComparison.Ordinal);
        if (contains >= 0)
            return 650 - Math.Min(200, contains);

        return ScoreSubsequence(normalizedText, normalizedQuery);
    }

    private static int ScoreSubsequence(string text, string query)
    {
        var queryIndex = 0;
        var firstMatch = -1;
        var lastMatch = -1;

        for (var i = 0; i < text.Length && queryIndex < query.Length; i++)
        {
            if (text[i] != query[queryIndex])
                continue;

            if (firstMatch < 0)
                firstMatch = i;
            lastMatch = i;
            queryIndex++;
        }

        if (queryIndex != query.Length)
            return 0;

        var span = lastMatch - firstMatch + 1;
        var compactness = Math.Max(0, 100 - (span - query.Length) * 10);
        return 300 + compactness - Math.Min(100, firstMatch);
    }
}

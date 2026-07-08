namespace OpenTail.TUI.Widgets;

public readonly record struct KeyBinding(
    string CommandId,
    ConsoleKey Key,
    string Label,
    string Action,
    char Char = '\0',
    bool Shift = false,
    bool Alt = false,
    bool Control = false)
{
    public Shortcut ToShortcut() => new(Key, Label, Action, Char);
}

public sealed class KeyMap(IEnumerable<KeyBinding> bindings)
{
    private readonly IReadOnlyList<KeyBinding> _bindings = [.. bindings];

    public IReadOnlyList<KeyBinding> Bindings => _bindings;

    public string? Match(KeyMsg key)
    {
        foreach (var binding in _bindings)
        {
            if (Matches(binding, key))
                return binding.CommandId;
        }

        return null;
    }

    public IReadOnlyList<Shortcut> ToShortcuts()
    {
        return _bindings.Select(binding => binding.ToShortcut()).ToArray();
    }

    public IReadOnlyList<CommandDescriptor> ToCommands(string group = "Shortcuts")
    {
        return _bindings
            .Select(binding => new CommandDescriptor(
                binding.CommandId,
                group,
                binding.Action,
                binding.Char,
                detail: FormatChord(binding)))
            .ToArray();
    }

    private static bool Matches(KeyBinding binding, KeyMsg key)
    {
        if (binding.Key != key.Key)
            return false;

        if (binding.Shift != key.Shift || binding.Alt != key.Alt || binding.Control != key.Control)
            return false;

        if (binding.Shift || binding.Alt || binding.Control || binding.Char == '\0')
            return true;

        return char.ToUpperInvariant(binding.Char) == char.ToUpperInvariant(key.Char);
    }

    private static string FormatChord(KeyBinding binding)
    {
        var parts = new List<string>(4);
        if (binding.Control)
            parts.Add("Ctrl");
        if (binding.Alt)
            parts.Add("Alt");
        if (binding.Shift)
            parts.Add("Shift");
        parts.Add(binding.Label);
        return string.Join("+", parts);
    }
}

namespace OpenTail.TUI.Widgets;

using System.Collections.Immutable;

/// <summary>One single-line text field of a <see cref="FormInputs"/>: its id, the label beside it, the text it starts with, and
/// whether it can take focus.</summary>
public readonly record struct FormInputField(string Id, string Label, string Value = "", bool IsDisabled = false);

/// <summary>
/// A form of single-line text fields, as a value a model keeps. It holds which field has focus and the text in each.
/// <see cref="Update"/> moves focus with Tab and Shift+Tab, sends other keys to the focused field, and inserts pasted text
/// there. <see cref="Fields"/> builds the rows for a <see cref="FormLayout"/>, so a form takes a few lines in the model:
/// <code>
/// Inputs = Inputs.Update(msg);                       // in Update
/// new FormLayout(Inputs.Fields(theme), Inputs.Focus, theme).Render(area, buffer);   // in View
/// </code>
/// </summary>
/// <remarks>
/// Each change returns a new value and changes nothing in place. Equality compares the text dictionary by reference, so
/// compare the text with <see cref="ValueOf"/> when two forms need to agree.
/// </remarks>
public readonly record struct FormInputs
{
    private readonly ImmutableArray<FormInputField> _definitions;
    private readonly ImmutableDictionary<string, TextInputState>? _texts;

    private FormInputs(FocusRing focus, ImmutableArray<FormInputField> definitions, ImmutableDictionary<string, TextInputState> texts)
    {
        Focus = focus;
        _definitions = definitions;
        _texts = texts;
    }

    /// <summary>The focus of the form: which field has it, and which fields can take it.</summary>
    public FocusRing Focus { get; }

    /// <summary>The fields in form order, with their labels and starting text.</summary>
    public ImmutableArray<FormInputField> Definitions => _definitions.IsDefault ? ImmutableArray<FormInputField>.Empty : _definitions;

    private ImmutableDictionary<string, TextInputState> Texts =>
        _texts ?? ImmutableDictionary<string, TextInputState>.Empty.WithComparers(StringComparer.Ordinal);

    /// <summary>A form over <paramref name="fields"/>. Each field starts with its text and the cursor at its end, and the first enabled
    /// field has focus.</summary>
    /// <exception cref="ArgumentException">Two fields have the same id.</exception>
    public static FormInputs Create(IEnumerable<FormInputField> fields)
    {
        var definitions = fields.ToImmutableArray();
        var ids = definitions.Select(f => f.Id).ToList();
        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Count)
            throw new ArgumentException("Field ids must be unique.", nameof(fields));

        var focus = FocusRing.Create(ids);
        foreach (var field in definitions)
        {
            if (field.IsDisabled)
                focus = focus.SetEnabled(field.Id, false);
        }

        var texts = definitions.ToImmutableDictionary(
            f => f.Id,
            f => new TextInputState(f.Value, f.Value.Length),
            StringComparer.Ordinal);

        return new FormInputs(focus, definitions, texts);
    }

    /// <summary>The text of the field <paramref name="id"/>.</summary>
    /// <exception cref="KeyNotFoundException">There is no field with that id.</exception>
    public string ValueOf(string id) => StateOf(id).Value;

    /// <summary>The text state of the field <paramref name="id"/>: its text and cursor.</summary>
    /// <exception cref="KeyNotFoundException">There is no field with that id.</exception>
    public TextInputState StateOf(string id) =>
        Texts.TryGetValue(id, out var state) ? state : throw new KeyNotFoundException($"There is no form field '{id}'.");

    /// <summary>The text selected in the focused field, or null when nothing is selected. A model copies it with
    /// <see cref="Cmds.SetClipboard"/>.</summary>
    public string? SelectedText =>
        Focus.Focused is { } id && StateOf(id).SelectedText is { Length: > 0 } selected ? selected : null;

    /// <summary>The form with the selected text in the focused field removed. Unchanged when nothing is selected.</summary>
    public FormInputs Cut() => Edit(state => state.DeleteSelection());

    /// <summary>Copy-on-select for a form, an option that is off unless <paramref name="enabled"/> is true. It applies the rule of
    /// <see cref="TextInputState.CopyOnSelect"/> to the focused field. Moving focus copies nothing.</summary>
    public static Cmd? CopyOnSelect(bool enabled, FormInputs before, FormInputs after, IClipboard clipboard)
    {
        if (!enabled || after.Focus.Focused is not { } id || before.Focus.Focused != id)
            return null;

        return TextInputState.CopyOnSelect(enabled, before.StateOf(id), after.StateOf(id), clipboard);
    }

    /// <summary>The form after one message. Tab and Shift+Tab move focus between the enabled fields. Other keys go to the focused
    /// field, so Enter and the other control keys are left for the model to decide on. Pasted text is inserted into the
    /// focused field. Any other message returns the form unchanged.</summary>
    public FormInputs Update(IMsg msg)
    {
        switch (msg)
        {
            case KeyMsg key when FormLayout.MoveFocus(Focus, key) is { } moved:
                return new FormInputs(moved, Definitions, Texts);

            case KeyMsg key:
                return Edit(state => state.HandleKey(key));

            case PasteMsg paste:
                return Edit(state => state.Insert(paste.Text));

            default:
                return this;
        }
    }

    /// <summary>The rows for a <see cref="FormLayout"/>: a text field per definition, showing its text. The focused field shows its
    /// cursor, and the others draw none.</summary>
    public IReadOnlyList<FormField> Fields(Theme theme)
    {
        var rows = new List<FormField>(Definitions.Length);
        foreach (var definition in Definitions)
        {
            var cursor = Focus.IsFocused(definition.Id) ? theme.Text.WithReverse() : theme.Text;
            var editor = new TextInput(StateOf(definition.Id), theme.Text, cursor);
            rows.Add(new FormField(definition.Label, editor, Id: definition.Id, IsDisabled: definition.IsDisabled));
        }

        return rows;
    }

    /// <summary>The form after a click at (<paramref name="clickX"/>, <paramref name="clickY"/>) in <paramref name="area"/>. The field under
    /// the click takes focus. A click on a disabled field, or on no field, leaves the focus where it was.</summary>
    public FormInputs Click(Rect area, Theme theme, int rowGap, int clickX, int clickY)
    {
        var index = FormLayout.HitTest(area, Fields(theme), rowGap, clickX, clickY);
        return index is { } i
            ? new FormInputs(Focus.Focus(Definitions[i].Id), Definitions, Texts)
            : this;
    }

    private FormInputs Edit(Func<TextInputState, TextInputState> change)
    {
        if (Focus.Focused is not { } id)
            return this;

        return new FormInputs(Focus, Definitions, Texts.SetItem(id, change(StateOf(id))));
    }
}

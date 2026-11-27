namespace OpenTail.TUI.Widgets;

/// <summary>One row of a form. <see cref="Id"/> names the field for focus; when it is null the label is the id, so ids
/// must be unique within a form.</summary>
public readonly record struct FormField(
    string Label,
    IWidget Editor,
    string? Help = null,
    string? Error = null,
    bool IsDisabled = false,
    string? Id = null)
{
    /// <summary>The id focus uses: <see cref="Id"/> when it is set, otherwise the label.</summary>
    public string FocusId => Id ?? Label;
}

/// <summary>The focused field as an index. Kept for existing code; <see cref="FocusRing"/> is the focus model to use, and
/// <see cref="FormLayout"/> accepts either.</summary>
public readonly record struct FormState(int FocusedIndex = 0)
{
    public FormState MoveNext(int fieldCount)
    {
        if (fieldCount <= 0)
            return this with { FocusedIndex = 0 };

        return this with { FocusedIndex = (Math.Clamp(FocusedIndex, 0, fieldCount - 1) + 1) % fieldCount };
    }

    public FormState MovePrevious(int fieldCount)
    {
        if (fieldCount <= 0)
            return this with { FocusedIndex = 0 };

        var focused = Math.Clamp(FocusedIndex, 0, fieldCount - 1);
        return this with { FocusedIndex = (focused + fieldCount - 1) % fieldCount };
    }

    public FormState Clamp(int fieldCount)
    {
        return fieldCount <= 0
            ? this with { FocusedIndex = 0 }
            : this with { FocusedIndex = Math.Clamp(FocusedIndex, 0, fieldCount - 1) };
    }
}

/// <summary>A form of labelled editors. The focused field is marked and highlighted. Focus comes from a <see cref="FocusRing"/>
/// that the model owns, or from a <see cref="FormState"/> index. The ring is the one to use: it skips disabled fields, and it
/// is what <see cref="MoveFocus"/> and <see cref="Click"/> return.</summary>
public sealed class FormLayout : IWidget
{
    private readonly IReadOnlyList<FormField> _fields;
    private readonly FormState _state;
    private readonly FocusRing? _focus;
    private readonly Theme _theme;
    private readonly int _labelWidth;
    private readonly int _rowGap;

    public FormLayout(IReadOnlyList<FormField> fields, FormState state, Theme theme, int labelWidth = 16, int rowGap = 0)
    {
        _fields = fields;
        _state = state;
        _theme = theme;
        _labelWidth = labelWidth;
        _rowGap = rowGap;
    }

    /// <summary>A form whose focus is the model's <see cref="FocusRing"/>. Build the ring with <see cref="CreateFocus"/>.</summary>
    public FormLayout(IReadOnlyList<FormField> fields, FocusRing focus, Theme theme, int labelWidth = 16, int rowGap = 0)
    {
        _fields = fields;
        _focus = focus;
        _theme = theme;
        _labelWidth = labelWidth;
        _rowGap = rowGap;
    }

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || _fields.Count == 0)
            return;

        var actualLabelWidth = Math.Clamp(_labelWidth, 0, Math.Max(0, area.Width - 1));
        var focusedIndex = FocusedIndex();
        var y = area.Y;

        for (var i = 0; i < _fields.Count && y < area.Bottom; i++)
        {
            var field = _fields[i];
            var focused = i == focusedIndex;
            var disabled = field.IsDisabled || (_focus is { } ring && !ring.IsEnabled(field.FocusId));
            var labelStyle = disabled ? _theme.Muted.WithDim() : focused ? _theme.Accent.WithBold() : _theme.Muted;
            var marker = focused ? ">" : " ";
            buffer.SetText(area.X, y, marker, labelStyle, Math.Min(1, area.Width));

            var labelX = area.X + 2;
            var labelBudget = Math.Max(0, Math.Min(actualLabelWidth, area.Right - labelX));
            buffer.SetText(labelX, y, field.Label, labelStyle, labelBudget, TextOverflow.Ellipsis);

            var editorX = area.X + actualLabelWidth + 3;
            var editorWidth = Math.Max(0, area.Right - editorX);
            field.Editor.Render(new Rect(editorX, y, editorWidth, 1), buffer);

            y++;
            if (!string.IsNullOrWhiteSpace(field.Error) && y < area.Bottom)
            {
                buffer.SetText(editorX, y, field.Error, _theme.Error, editorWidth, TextOverflow.Ellipsis);
                y++;
            }
            else if (!string.IsNullOrWhiteSpace(field.Help) && y < area.Bottom)
            {
                buffer.SetText(editorX, y, field.Help, _theme.Muted, editorWidth, TextOverflow.Ellipsis);
                y++;
            }

            y += Math.Max(0, _rowGap);
        }
    }

    /// <summary>The index of the focused field, or -1 when the ring has no enabled control focused.</summary>
    private int FocusedIndex()
    {
        if (_focus is not { } ring)
            return _state.Clamp(_fields.Count).FocusedIndex;

        if (ring.Focused is null)
            return -1;

        for (var i = 0; i < _fields.Count; i++)
        {
            if (string.Equals(_fields[i].FocusId, ring.Focused, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    /// <summary>A focus ring over the fields, in order. Fields marked <see cref="FormField.IsDisabled"/> keep their place but
    /// cannot take focus. The first enabled field is focused.</summary>
    /// <exception cref="ArgumentException">Two fields have the same id.</exception>
    public static FocusRing CreateFocus(IReadOnlyList<FormField> fields)
    {
        var ids = fields.Select(f => f.FocusId).ToList();
        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Count)
            throw new ArgumentException("Form field ids must be unique. Give a field its own Id when two labels are the same.", nameof(fields));

        var ring = FocusRing.Create(ids);
        foreach (var field in fields)
        {
            if (field.IsDisabled)
                ring = ring.SetEnabled(field.FocusId, false);
        }

        return ring;
    }

    /// <summary>The focus change a key asks for: Tab moves to the next field and Shift+Tab to the previous one. Any other key
    /// returns null, so the model can pass it on to the focused editor.</summary>
    public static FocusRing? MoveFocus(FocusRing ring, KeyMsg key)
    {
        if (key.Key != ConsoleKey.Tab)
            return null;

        return key.Shift ? ring.Previous() : ring.Next();
    }

    /// <summary>The ring after a click: the field under the click takes focus. A click on a disabled field, or on no field,
    /// leaves the focus where it was.</summary>
    public static FocusRing Click(FocusRing ring, IReadOnlyList<FormField> fields, Rect area, int rowGap, int clickX, int clickY)
    {
        var index = HitTest(area, fields, rowGap, clickX, clickY);
        return index is { } i ? ring.Focus(fields[i].FocusId) : ring;
    }

    public static int? HitTest(Rect area, IReadOnlyList<FormField> fields, int clickY) =>
        HitTest(area, fields, rowGap: 0, clickY);

    public static int? HitTest(Rect area, IReadOnlyList<FormField> fields, int rowGap, int clickY)
    {
        return HitTest(area, fields, rowGap, area.X, clickY);
    }

    public static int? HitTest(Rect area, IReadOnlyList<FormField> fields, int rowGap, int clickX, int clickY)
    {
        if (area.Width <= 0 || area.Height <= 0 || fields.Count == 0)
            return null;
        if (clickX < area.X || clickX >= area.Right)
            return null;

        var y = area.Y;
        for (var i = 0; i < fields.Count && y < area.Bottom; i++)
        {
            var fieldTop = y;
            y++;
            if (!string.IsNullOrWhiteSpace(fields[i].Error) || !string.IsNullOrWhiteSpace(fields[i].Help))
                y++;

            if (clickY >= fieldTop && clickY < y)
                return i;

            y += Math.Max(0, rowGap);
        }

        return null;
    }
}

namespace OpenTail.TUI.Widgets;

public readonly record struct FormField(
    string Label,
    IWidget Editor,
    string? Help = null,
    string? Error = null,
    bool IsDisabled = false);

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

public sealed class FormLayout(
    IReadOnlyList<FormField> fields,
    FormState state,
    Theme theme,
    int labelWidth = 16,
    int rowGap = 0) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0 || fields.Count == 0)
            return;

        var actualLabelWidth = Math.Clamp(labelWidth, 0, Math.Max(0, area.Width - 1));
        var focusedIndex = state.Clamp(fields.Count).FocusedIndex;
        var y = area.Y;

        for (var i = 0; i < fields.Count && y < area.Bottom; i++)
        {
            var field = fields[i];
            var focused = i == focusedIndex;
            var labelStyle = field.IsDisabled ? theme.Muted.WithDim() : focused ? theme.Accent.WithBold() : theme.Muted;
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
                buffer.SetText(editorX, y, field.Error, theme.Error, editorWidth, TextOverflow.Ellipsis);
                y++;
            }
            else if (!string.IsNullOrWhiteSpace(field.Help) && y < area.Bottom)
            {
                buffer.SetText(editorX, y, field.Help, theme.Muted, editorWidth, TextOverflow.Ellipsis);
                y++;
            }

            y += Math.Max(0, rowGap);
        }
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

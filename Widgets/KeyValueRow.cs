namespace OpenTail.TUI.Widgets;

/// <summary>Read-only "label: value" row — a fixed-width label column followed by one or more
/// styled value segments packed left-to-right with a small gap between them. The static-display
/// counterpart to <see cref="FormLayout"/>, which is built for editable/focusable fields; this is
/// for plain property-sheet rows (detail panels, summary cards) that never need focus or hit-testing.</summary>
public static class KeyValueRow
{
    public static void Draw(CellBuffer buffer, int x, int y, int labelWidth, int maxRight, string label, Style labelStyle, params Span[] value)
    {
        buffer.SetText(x, y, label, labelStyle, labelWidth);
        InlineText.Render(buffer, x + labelWidth, y, maxRight, value, gap: 2);
    }
}

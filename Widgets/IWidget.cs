namespace OpenTail.TUI.Widgets;

/// <summary>Widgets are stateless renderers, constructed fresh with whatever data/style they
/// need and called once per frame from the owning model's View — not a retained tree.</summary>
public interface IWidget
{
    void Render(Rect area, CellBuffer buffer);
}

namespace OpenTail.TUI.Runtime;

/// <summary>
/// Elm-architecture model. <see cref="Update"/> is pure — given a message it returns the next
/// model plus an optional effect, with no I/O of its own — so screens are unit-testable without
/// a real console. <see cref="View"/> paints into an in-memory <see cref="CellBuffer"/>, which
/// is likewise testable by asserting on cell contents directly.
/// </summary>
public interface IModel
{
    Cmd? Init();

    (IModel Model, Cmd? Cmd) Update(IMsg msg);

    void View(Rect area, CellBuffer buffer);
}

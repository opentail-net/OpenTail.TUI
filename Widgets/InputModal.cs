namespace OpenTail.TUI.Widgets;

/// <summary>Title + prompt + single-line <see cref="TextInput"/> popup — the data-entry
/// counterpart to <see cref="MessageModal"/>. Centers over its container via
/// <see cref="ModalHelper"/>, writes a title and prompt line, then renders the input row.
/// <paramref name="secret"/> masks the displayed value (e.g. API keys) without altering
/// <paramref name="inputState"/> itself — the caller still owns the real value/cursor.</summary>
public static class InputModal
{
    public static Rect Draw(
        Rect container,
        CellBuffer buffer,
        int width,
        int height,
        string title,
        Style titleStyle,
        string prompt,
        Style promptStyle,
        Style fillStyle,
        TextInputState inputState,
        Style textStyle,
        Style cursorStyle,
        bool secret = false)
    {
        var modal = ModalHelper.FillCentered(container, width, height, fillStyle, buffer);

        // Sized from the modal as it was actually placed. The requested width can be larger than the container,
        // and using it wrote the text and the cursor past the modal's right edge.
        var innerWidth = Math.Max(0, modal.Width - 4);
        buffer.SetText(modal.X + 2, modal.Y + 1, title, titleStyle, innerWidth);
        buffer.SetText(modal.X + 2, modal.Y + 2, prompt, promptStyle, innerWidth);

        if (modal.Height >= 5)
        {
            var displayState = secret
                ? new TextInputState(new string('*', inputState.Value.Length), inputState.Cursor)
                : inputState;
            new TextInput(displayState, textStyle, cursorStyle).Render(new Rect(modal.X + 2, modal.Y + 4, innerWidth, 1), buffer);
        }

        return modal;
    }
}

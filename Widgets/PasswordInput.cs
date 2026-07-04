namespace OpenTail.TUI.Widgets;

using System;
using OpenTail.TUI.Core;

public sealed class PasswordInput(TextInputState state, Style style, Style cursorStyle, char mask = '*') : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        string maskedValue = new string(mask, state.Value.Length);
        var maskedState = new TextInputState(maskedValue, state.Cursor);
        
        new TextInput(maskedState, style, cursorStyle).Render(area, buffer);
    }

    public static int HitTest(Rect area, TextInputState state, int clickX)
    {
        string maskedValue = new string('*', state.Value.Length); 
        var maskedState = new TextInputState(maskedValue, state.Cursor);
        
        return TextInput.HitTest(area, maskedState, clickX);
    }
}

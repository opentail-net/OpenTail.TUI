namespace OpenTail.TUI.Tests;

using System;
using OpenTail.TUI.Core;
using OpenTail.TUI.Widgets;
using Xunit;

public class ConfirmModalTests
{
    [Fact]
    public void Draw_FillsBufferAndOutputsButtonRects()
    {
        var container = new Rect(0, 0, 80, 24);
        var buffer = new CellBuffer(80, 24);

        ConfirmModal.Draw(
            container,
            buffer,
            "Quit?",
            "Are you sure?",
            "Data will be lost.",
            " [Y] Yes ",
            " [N] No ",
            Style.Default,
            Style.Default,
            Style.Default,
            Style.Default,
            Style.Default,
            out var yesRect,
            out var noRect);

        // Verify button rects are returned inside the container
        Assert.True(yesRect.Width > 0);
        Assert.True(noRect.Width > 0);
        Assert.True(yesRect.X >= 0);
        Assert.True(noRect.X >= yesRect.Right);

        // Verify double border characters '═' or '║' are drawn
        bool foundBorder = false;
        for (var y = 0; y < buffer.Height; y++)
        {
            for (var x = 0; x < buffer.Width; x++)
            {
                char val = (char)buffer[x, y].Rune.Value;
                if (val == '═' || val == '║' || val == '╔' || val == '╗' || val == '╚' || val == '╝')
                {
                    foundBorder = true;
                    break;
                }
            }
        }
        Assert.True(foundBorder);
    }
}

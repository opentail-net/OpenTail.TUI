namespace OpenTail.TUI.Tests;

using Xunit;
using OpenTail.TUI.Core;
using OpenTail.TUI.Widgets;

public class OverlayAndFeedbackTests
{
    [Fact]
    public void ToastOverlay_DrawsAtBottomRight_ByDefault()
    {
        var buffer = new CellBuffer(100, 100);
        ToastOverlay.Draw(
            new[] { new Toast("Title", "Message", ToastType.Info) },
            buffer,
            Style.Default, Style.Default, Style.Default, Style.Default,
            ToastAnchor.BottomRight);

        // Bottom right toast is height 3. 
        // y starts at 99. y -= 3 => y = 96.
        Assert.NotEqual(Cell.Empty, buffer[90, 96]); // Top left border of the toast
    }

    [Fact]
    public void ToastOverlay_DrawsAtTopCenter_WhenSpecified()
    {
        var buffer = new CellBuffer(100, 100);
        ToastOverlay.Draw(
            new[] { new Toast("Title", "Message", ToastType.Info) },
            buffer,
            Style.Default, Style.Default, Style.Default, Style.Default,
            ToastAnchor.TopCenter);

        // Top center toast is height 3. 
        // y starts at 1. Top border is at y=1.
        Assert.NotEqual(Cell.Empty, buffer[40, 1]); // Top border of the toast
    }
    
    [Fact]
    public void Skeleton_Render_DoesNotThrow()
    {
        var buffer = new CellBuffer(10, 10);
        new Skeleton(10, Style.Default, SkeletonAnimation.HorizontalPulse).Render(new Rect(0,0,10,10), buffer);
        Assert.NotEqual(' ', buffer[0,0].Rune.Value); // should be drawn
    }
}

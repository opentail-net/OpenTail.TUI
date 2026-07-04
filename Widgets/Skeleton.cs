namespace OpenTail.TUI.Widgets;

using System;
using System.Text;
using OpenTail.TUI.Core;

public enum SkeletonAnimation
{
    DiagonalWave,
    HorizontalPulse,
    Blink
}

public sealed class Skeleton(int tickFrame, Style style, SkeletonAnimation animation = SkeletonAnimation.DiagonalWave) : IWidget
{
    private static readonly char[] Shades = [' ', '░', '▒', '▓', '█', '▓', '▒', '░'];
    private static readonly char[] BlinkShades = [' ', '░', '▒', '░'];

    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0) return;

        var animFrame = tickFrame / 2;

        for (int y = 0; y < area.Height; y++)
        {
            for (int x = 0; x < area.Width; x++)
            {
                int index;
                char[] palette = Shades;

                switch (animation)
                {
                    case SkeletonAnimation.HorizontalPulse:
                        index = (x - animFrame) % Shades.Length;
                        break;
                    case SkeletonAnimation.Blink:
                        palette = BlinkShades;
                        index = animFrame % palette.Length;
                        break;
                    case SkeletonAnimation.DiagonalWave:
                    default:
                        index = (x + y - animFrame) % Shades.Length;
                        break;
                }

                if (index < 0) index += palette.Length;
                
                buffer.SetCell(area.X + x, area.Y + y, new Rune(palette[index]), style);
            }
        }
    }
}

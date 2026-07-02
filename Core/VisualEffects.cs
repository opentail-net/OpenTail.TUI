namespace OpenTail.TUI.Core;

public static class VisualEffects
{
    public static double SinePulse(double phase, double speed = 1.0) =>
        (Math.Sin(phase * speed) + 1.0) / 2.0;

    public static Color Lerp(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return new Color(
            (byte)Math.Round(from.R + ((to.R - from.R) * amount)),
            (byte)Math.Round(from.G + ((to.G - from.G) * amount)),
            (byte)Math.Round(from.B + ((to.B - from.B) * amount)));
    }

    public static Style Glow(Color low, Color high, double phase, double speed = 1.0) =>
        Style.Default.WithForeground(Lerp(low, high, SinePulse(phase, speed)));
}

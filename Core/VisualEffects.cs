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

    public static Color HsvToRgb(double h, double s, double v)
    {
        h = h % 360;
        if (h < 0) h += 360;

        int hi = Convert.ToInt32(Math.Floor(h / 60)) % 6;
        double f = h / 60 - Math.Floor(h / 60);

        byte value = (byte)Math.Round(v * 255);
        byte p = (byte)Math.Round(v * (1 - s) * 255);
        byte q = (byte)Math.Round(v * (1 - f * s) * 255);
        byte t = (byte)Math.Round(v * (1 - (1 - f) * s) * 255);

        return hi switch
        {
            0 => new Color(value, t, p),
            1 => new Color(q, value, p),
            2 => new Color(p, value, t),
            3 => new Color(p, q, value),
            4 => new Color(t, p, value),
            _ => new Color(value, p, q)
        };
    }
}

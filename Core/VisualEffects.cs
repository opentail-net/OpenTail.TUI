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

    /// <summary>Blends <paramref name="baseStyle"/> toward <paramref name="flashBackground"/>/
    /// <paramref name="flashForeground"/> by <paramref name="opacity"/> — the "briefly highlight
    /// this cell/line because something just happened" effect, decaying back to
    /// <paramref name="baseStyle"/> as the caller drives <paramref name="opacity"/> toward zero
    /// over subsequent frames. An <paramref name="opacity"/> of zero or less returns
    /// <paramref name="baseStyle"/> untouched, so a caller that never flashes never pays for a
    /// synthesized background/foreground replacing an intentionally-unset (terminal-default) one.</summary>
    public static Style Flash(Style baseStyle, Color flashBackground, Color flashForeground, double opacity)
    {
        if (opacity <= 0)
            return baseStyle;

        var baseBg = baseStyle.Background ?? new Color(0, 0, 0);
        var baseFg = baseStyle.Foreground ?? new Color(200, 200, 200);
        return baseStyle
            .WithBackground(Lerp(baseBg, flashBackground, opacity))
            .WithForeground(Lerp(baseFg, flashForeground, opacity));
    }

    public static Color HsvToRgb(double h, double s, double v)
    {
        // Callers can pass NaN or infinity (a phase or spread that came from arithmetic). Converting a
        // non-finite hue to an integer throws, and out-of-range s or v wraps when cast to a byte.
        // Non-finite values become 0 and s and v are clamped to [0, 1].
        if (!double.IsFinite(h)) h = 0;
        if (!double.IsFinite(s)) s = 0;
        if (!double.IsFinite(v)) v = 0;
        s = Math.Clamp(s, 0, 1);
        v = Math.Clamp(v, 0, 1);

        h = h % 360;
        if (h < 0) h += 360;

        int hi = (int)Math.Floor(h / 60) % 6;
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

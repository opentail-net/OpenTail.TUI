namespace OpenTail.TUI.Core;

/// <summary>24-bit terminal color. Always emitted as truecolor ANSI (ESC[38/48;2;r;g;bm) — no
/// 16/256-color downsampling in this version; modern terminals (Windows Terminal, iTerm2,
/// most Linux emulators) support it natively.</summary>
public readonly record struct Color(byte R, byte G, byte B)
{
    public static readonly Color Black = new(0, 0, 0);
    public static readonly Color White = new(255, 255, 255);
    public static readonly Color Red = new(220, 50, 47);
    public static readonly Color Green = new(90, 186, 71);
    public static readonly Color Yellow = new(203, 175, 34);
    public static readonly Color Blue = new(38, 139, 210);
    public static readonly Color Magenta = new(211, 54, 130);
    public static readonly Color Cyan = new(42, 161, 179);
    public static readonly Color Gray = new(147, 161, 161);
    public static readonly Color DarkGray = new(88, 96, 96);
}

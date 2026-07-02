namespace OpenTail.TUI.Core;

/// <summary>
/// Styling is always a typed value, never text. Every draw call takes a <see cref="Style"/>
/// as a real parameter — there is no markup grammar anywhere in this library to parse, and
/// therefore nothing that can throw on malformed input the way Spectre.Console's "[color]...[/]"
/// strings can.
/// </summary>
public readonly record struct Style(
    Color? Foreground = null,
    Color? Background = null,
    bool Bold = false,
    bool Underline = false,
    bool Dim = false,
    bool Reverse = false)
{
    public static readonly Style Default = new();

    public Style WithForeground(Color color) => this with { Foreground = color };
    public Style WithBackground(Color color) => this with { Background = color };
    public Style WithBold(bool value = true) => this with { Bold = value };
    public Style WithUnderline(bool value = true) => this with { Underline = value };
    public Style WithDim(bool value = true) => this with { Dim = value };
    public Style WithReverse(bool value = true) => this with { Reverse = value };
}

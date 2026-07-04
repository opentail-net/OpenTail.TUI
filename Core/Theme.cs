namespace OpenTail.TUI.Core;

/// <summary>Small semantic palette for application screens. Widgets still accept raw
/// <see cref="Style"/> values; a theme just keeps color choices consistent across a screen.</summary>
public sealed record Theme(
    Style Text,
    Style Meta,
    Style Muted,
    Style Primary,
    Style Accent,
    Style Success,
    Style Warning,
    Style Error,
    Style PanelBorder,
    Style ProgressTrack,
    Style ProgressFill,
    Style Highlight)
{
    public static readonly Theme Dark = new(
        Text: Style.Default.WithForeground(new Color(226, 232, 240)),
        Meta: Style.Default.WithForeground(new Color(183, 200, 217)),
        Muted: Style.Default.WithForeground(new Color(138, 161, 181)),
        Primary: Style.Default.WithForeground(new Color(56, 189, 248)),
        Accent: Style.Default.WithForeground(new Color(167, 139, 250)),
        Success: Style.Default.WithForeground(new Color(74, 222, 128)),
        Warning: Style.Default.WithForeground(new Color(250, 204, 21)),
        Error: Style.Default.WithForeground(new Color(248, 113, 113)),
        PanelBorder: Style.Default.WithForeground(new Color(71, 85, 105)),
        ProgressTrack: Style.Default.WithForeground(new Color(51, 65, 85)),
        ProgressFill: Style.Default.WithForeground(new Color(45, 212, 191)),
        Highlight: Style.Default.WithForeground(new Color(15, 23, 42)).WithBackground(new Color(125, 211, 252)).WithBold());

    /// <summary>Traffic-light coloring for a pass/fail ratio: all passed is <see cref="Success"/>,
    /// none passed is <see cref="Error"/>, anything in between is <see cref="Warning"/>, and no
    /// data yet (<paramref name="total"/> is zero) is <see cref="Muted"/>. Centralizes a judgment
    /// call several screens were each making slightly differently — some collapsed "0 passed" into
    /// the same color as "partial" instead of giving it its own alarm color.</summary>
    public Style ForRatio(int passed, int total) =>
        total <= 0 ? Muted
        : passed >= total ? Success
        : passed > 0 ? Warning
        : Error;
}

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
        Text:          Style.Default.WithForeground(new Color(242, 238, 230)),   // warm cream #F2EEE6
        Meta:          Style.Default.WithForeground(new Color(183, 193, 205)),   // text_secondary #B7C1CD
        Muted:         Style.Default.WithForeground(new Color(126, 141, 161)),   // text_muted #7E8DA1
        Primary:       Style.Default.WithForeground(new Color(134, 175, 200)),   // technical_blue #86AFC8
        Accent:        Style.Default.WithForeground(new Color(228, 106, 104)),   // brand_coral #E46A68
        Success:       Style.Default.WithForeground(new Color(121, 179, 140)),   // sage #79B38C
        Warning:       Style.Default.WithForeground(new Color(208, 181, 106)),   // warm amber #D0B56A
        Error:         Style.Default.WithForeground(new Color(217, 122, 122)),   // soft error #D97A7A
        PanelBorder:   Style.Default.WithForeground(new Color(34, 58, 85)),      // border #223A55
        ProgressTrack: Style.Default.WithForeground(new Color(21, 40, 62)),      // progress_track #15283E
        ProgressFill:  Style.Default.WithForeground(new Color(121, 179, 140)),   // sage fill
        Highlight:     Style.Default.WithForeground(new Color(242, 238, 230)).WithBackground(new Color(19, 43, 73)).WithBold());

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

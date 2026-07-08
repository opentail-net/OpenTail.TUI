namespace OpenTail.TUI.Tests;

using System.Text;
using OpenTail.TUI.Terminal;

public class TerminalProfileTests
{
    [Fact]
    public void FromEnvironment_RedirectedOutputDisablesInteractiveCapabilities()
    {
        var profile = TerminalProfile.FromEnvironment(_ => null, isOutputRedirected: true, Encoding.UTF8);

        Assert.False(profile.IsInteractive);
        Assert.False(profile.SupportsAnsi);
        Assert.False(profile.SupportsUnicode);
        Assert.False(profile.SupportsColor);
    }

    [Fact]
    public void FromEnvironment_DumbTerminalDisablesAnsi()
    {
        var profile = TerminalProfile.FromEnvironment(Env(("TERM", "dumb")), isOutputRedirected: false, Encoding.UTF8);

        Assert.False(profile.IsInteractive);
        Assert.False(profile.SupportsAnsi);
    }

    [Fact]
    public void FromEnvironment_NoColorDisablesColorUnlessForced()
    {
        var noColor = TerminalProfile.FromEnvironment(Env(("TERM", "xterm-256color"), ("NO_COLOR", "1")), false, Encoding.UTF8);
        var forced = TerminalProfile.FromEnvironment(Env(("TERM", "xterm-256color"), ("NO_COLOR", "1"), ("CLICOLOR_FORCE", "1")), false, Encoding.UTF8);

        Assert.False(noColor.SupportsColor);
        Assert.True(forced.SupportsColor);
    }

    [Fact]
    public void FromEnvironment_TrueColorDetectsCommonSignals()
    {
        var profile = TerminalProfile.FromEnvironment(
            Env(("TERM", "xterm-256color"), ("COLORTERM", "truecolor")),
            isOutputRedirected: false,
            Encoding.UTF8);

        Assert.True(profile.SupportsTrueColor);
    }

    [Fact]
    public void Choose_FallsBackWhenUnicodeIsUnavailable()
    {
        var profile = new TerminalProfile(true, true, false, true, false);

        Assert.Equal("ascii", profile.Choose("unicode", "ascii"));
        Assert.Equal(">", profile.Glyph("▶", ">"));
    }

    [Fact]
    public void Choose_PreservesUnicodeWhenAvailable()
    {
        var profile = new TerminalProfile(true, true, true, true, false);

        Assert.Equal("unicode", profile.Choose("unicode", "ascii"));
        Assert.Equal("▶", profile.Glyph("▶", ">"));
    }

    private static Func<string, string?> Env(params (string Key, string Value)[] values)
    {
        var map = values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        return key => map.GetValueOrDefault(key);
    }
}

namespace OpenTail.TUI.Tests;

using System.Reflection;
using OpenTail.TUI.Terminal;

// The colour mode follows the terminal profile: NO_COLOR removes colour, a terminal without 24-bit colour gets the
// 256-colour palette, and a full-colour terminal gets exact 24-bit colour. The writer and driver are internal, so
// they are reached by reflection, as in the other terminal tests.
public class ColorPolicyTests
{
    private static readonly Assembly Library = typeof(Cell).Assembly;
    private static readonly Type ModeType = Library.GetType("OpenTail.TUI.Terminal.ColorMode", throwOnError: true)!;
    private static readonly MethodInfo Build = Library
        .GetType("OpenTail.TUI.Terminal.AnsiWriter", throwOnError: true)!
        .GetMethod("BuildPatches", BindingFlags.Public | BindingFlags.Static)!;

    private static string Ansi(Style style, string mode)
    {
        var buffer = new CellBuffer(2, 1);
        buffer.SetText(0, 0, "x", style, 2);
        var patches = buffer.Diff(new CellBuffer(2, 1));
        return (string)Build.Invoke(null, new object[] { patches, Enum.Parse(ModeType, mode) })!;
    }

    private static string Output(TerminalProfile profile)
    {
        var type = Library.GetType("OpenTail.TUI.Terminal.TerminalDriver", throwOnError: true)!;
        var ctor = type.GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(ChannelWriter<IMsg>), typeof(TextWriter), typeof(TerminalProfile) },
            null)!;
        var output = new StringWriter();
        var driver = ctor.Invoke(new object[] { Channel.CreateUnbounded<IMsg>().Writer, output, profile });

        var patches = new[]
        {
            new CellPatch(0, 0, new Cell(new Rune('x'), Style.Default.WithForeground(new Color(255, 0, 0)))),
        };
        type.GetMethod("ApplyPatches")!.Invoke(driver, new object[] { patches });
        return output.ToString();
    }

    [Fact]
    public void NoColorMode_KeepsAttributesAndDropsColour()
    {
        var style = Style.Default.WithForeground(Color.Red).WithBackground(Color.Blue).WithBold();

        var output = Ansi(style, "None");

        Assert.Contains("\u001b[1m", output, StringComparison.Ordinal);
        Assert.DoesNotContain("38;", output, StringComparison.Ordinal);
        Assert.DoesNotContain("48;", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Palette256Mode_UsesThe256ColourIndex()
    {
        var output = Ansi(Style.Default.WithForeground(new Color(255, 0, 0)), "Palette256");

        Assert.Contains("38;5;196", output, StringComparison.Ordinal); // pure red is index 196
        Assert.DoesNotContain("38;2;", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Palette256Mode_UsesTheGrayscaleRampForGreys()
    {
        var output = Ansi(Style.Default.WithForeground(new Color(128, 128, 128)), "Palette256");

        Assert.Contains("38;5;244", output, StringComparison.Ordinal); // mid-grey is ramp step 12, index 244
    }

    [Fact]
    public void TrueColorMode_KeepsTheExactColour()
    {
        var output = Ansi(Style.Default.WithForeground(new Color(220, 50, 47)), "TrueColor");

        Assert.Contains("38;2;220;50;47", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Driver_WithColourOff_WritesNoColourCodes()
    {
        var output = Output(new TerminalProfile(true, true, true, false, false));

        Assert.DoesNotContain("38;", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Driver_WithoutTrueColour_WritesThePalette()
    {
        var output = Output(new TerminalProfile(true, true, true, true, false));

        Assert.Contains("38;5;196", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Driver_WithTrueColour_WritesTheExactColour()
    {
        var output = Output(new TerminalProfile(true, true, true, true, true));

        Assert.Contains("38;2;255;0;0", output, StringComparison.Ordinal);
    }

    [Fact]
    public void NoColorEnvironmentVariable_TurnsColourOffEndToEnd()
    {
        var profile = TerminalProfile.FromEnvironment(
            name => name switch
            {
                "NO_COLOR" => "1",
                "TERM" => "xterm-256color",
                _ => null,
            },
            isOutputRedirected: false,
            Encoding.UTF8);

        var output = Output(profile);

        Assert.DoesNotContain("38;", output, StringComparison.Ordinal);
    }
}

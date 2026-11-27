namespace OpenTail.TUI.Tests;

using System.Reflection;
using OpenTail.TUI.Terminal;

/// <summary>Builds a <see cref="TuiApp"/> with a chosen terminal profile and output. The constructor that takes them is
/// internal, so it is reached by reflection, as the other terminal tests do. The public constructor reads the real
/// terminal, which is redirected under the test host.</summary>
internal static class TuiAppFactory
{
    /// <summary>A terminal that draws and reads keys. Output goes to the <see cref="StringWriter"/> the caller passes.</summary>
    public static readonly TerminalProfile Interactive = new(true, true, true, true, true);

    /// <summary>Output redirected to a file or pipe: nothing is drawn and no key is read.</summary>
    public static readonly TerminalProfile Redirected = new(false, false, true, false, false);

    public static TuiApp Create(IModel model, TerminalProfile profile, TextWriter output)
    {
        var ctor = typeof(TuiApp).GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(IModel), typeof(Color?), typeof(TerminalProfile), typeof(TextWriter) },
            null)!;
        return (TuiApp)ctor.Invoke(new object?[] { model, null, profile, output });
    }
}

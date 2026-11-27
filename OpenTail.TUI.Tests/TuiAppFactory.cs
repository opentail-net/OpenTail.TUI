namespace OpenTail.TUI.Tests;

using System.Reflection;
using OpenTail.TUI.Runtime;
using OpenTail.TUI.Terminal;

/// <summary>Builds a <see cref="TuiApp"/> with a chosen terminal profile, output, mode and screen size. The constructors that
/// take them are internal, so they are reached by reflection, as the other terminal tests do. The public constructor reads
/// the real terminal, which is redirected under the test host.</summary>
internal static class TuiAppFactory
{
    /// <summary>A terminal that draws and reads keys. Output goes to the writer the caller passes.</summary>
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

    /// <summary>An app in <paramref name="mode"/>, drawing to a screen of <paramref name="width"/> by <paramref name="height"/>.
    /// The size is fixed, so the test does not depend on the console it runs in.</summary>
    public static TuiApp Create(
        IModel model,
        TuiMode mode,
        int inlineHeight,
        TerminalProfile profile,
        TextWriter output,
        int width,
        int height)
    {
        var ctor = typeof(TuiApp).GetConstructor(
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[]
            {
                typeof(IModel), typeof(Color?), typeof(TuiMode), typeof(int), typeof(TerminalProfile), typeof(TextWriter),
                typeof(Func<(int Width, int Height)>),
            },
            null)!;
        Func<(int Width, int Height)> size = () => (width, height);
        return (TuiApp)ctor.Invoke(new object?[] { model, null, mode, inlineHeight, profile, output, size });
    }
}

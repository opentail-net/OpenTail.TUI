namespace OpenTail.TUI.Tests;

using OpenTail.TUI.Terminal;

public class ClipboardTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FakeClipboard : IClipboard
    {
        public bool Refuses;
        public string? Stored;

        public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Stored);

        public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
        {
            if (Refuses)
                throw new IOException("the clipboard is busy");

            Stored = text;
            return ValueTask.CompletedTask;
        }
    }

    private static readonly Func<string, string?> LocalSession = _ => null;

    private static readonly Func<string, string?> SshSession = name =>
        name == "SSH_CONNECTION" ? "10.0.0.2 51000 10.0.0.1 22" : null;

    /// <summary>The text is base64 in the sequence, so the only escape the terminal sees is the one the clipboard wrote.</summary>
    private static string Osc52For(string text) =>
        "\u001b]52;c;" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text)) + "\u0007";

    [Fact]
    public async Task SystemClipboard_TakesTheText_AndNothingIsWrittenToTheTerminal()
    {
        var output = new StringWriter();
        var system = new FakeClipboard();
        var clipboard = new TerminalClipboard(output, system, ClipboardPolicy.Default, interactive: true, LocalSession);

        await clipboard.SetTextAsync("hello", Ct);

        Assert.Equal("hello", system.Stored);
        Assert.Equal(string.Empty, output.ToString());
    }

    [Fact]
    public async Task WhenTheSystemClipboardRefuses_LocalTerminal_FallsBackToOsc52()
    {
        var output = new StringWriter();
        var clipboard = new TerminalClipboard(output, new FakeClipboard { Refuses = true }, ClipboardPolicy.Default, true, LocalSession);

        await clipboard.SetTextAsync("hello", Ct);

        var terminal = new VirtualTerminal(1, 1);
        terminal.Write(output.ToString());
        Assert.Equal(new[] { "52;c;aGVsbG8=" }, terminal.OscSequences);
    }

    [Fact]
    public async Task NoSystemClipboard_LocalTerminal_UsesOsc52()
    {
        var output = new StringWriter();
        var clipboard = new TerminalClipboard(output, null, ClipboardPolicy.Default, true, LocalSession);

        await clipboard.SetTextAsync("héllo", Ct);

        Assert.Equal(Osc52For("héllo"), output.ToString());
    }

    [Fact]
    public async Task OverSsh_WithTheDefaultPolicy_Osc52IsOff_AndTheCopyFails_Loudly()
    {
        var output = new StringWriter();
        var clipboard = new TerminalClipboard(output, null, ClipboardPolicy.Default, true, SshSession);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => clipboard.SetTextAsync("secret", Ct).AsTask());

        Assert.Contains("OSC 52 is off", exception.Message, StringComparison.Ordinal);
        Assert.Equal(string.Empty, output.ToString());
    }

    [Fact]
    public async Task OverSsh_WhenTheAppTurnsOsc52On_TheTextIsSent()
    {
        var output = new StringWriter();
        var clipboard = new TerminalClipboard(output, null, new ClipboardPolicy(Osc52Mode.Enabled), true, SshSession);

        await clipboard.SetTextAsync("hello", Ct);

        Assert.Equal(Osc52For("hello"), output.ToString());
    }

    [Fact]
    public async Task Osc52Disabled_NeverWritesIt()
    {
        var output = new StringWriter();
        var clipboard = new TerminalClipboard(output, null, new ClipboardPolicy(Osc52Mode.Disabled), true, LocalSession);

        await Assert.ThrowsAsync<InvalidOperationException>(() => clipboard.SetTextAsync("hello", Ct).AsTask());

        Assert.Equal(string.Empty, output.ToString());
    }

    [Fact]
    public async Task OutputThatIsNotATerminal_NeverGetsOsc52_EvenWhenEnabled()
    {
        var output = new StringWriter();
        var clipboard = new TerminalClipboard(output, null, new ClipboardPolicy(Osc52Mode.Enabled), interactive: false, LocalSession);

        await Assert.ThrowsAsync<InvalidOperationException>(() => clipboard.SetTextAsync("hello", Ct).AsTask());

        Assert.Equal(string.Empty, output.ToString());
    }

    [Fact]
    public async Task TextWithEscapes_CannotEndTheSequence_OrStartAnother()
    {
        var text = "a\u001b]52;c;b3Bl\u0007b\u001b\\c";
        var output = new StringWriter();
        var clipboard = new TerminalClipboard(output, null, ClipboardPolicy.Default, true, LocalSession);

        await clipboard.SetTextAsync(text, Ct);

        var terminal = new VirtualTerminal(1, 1);
        terminal.Write(output.ToString());
        Assert.Single(terminal.OscSequences);
        // The only sequence the terminal sees is the clipboard's own, and the text is inside its base64 payload.
        Assert.Equal(Osc52For(text)[2..^1], terminal.OscSequences[0]);
    }

    [Fact]
    public async Task TextTooLongForOsc52_IsRefused_NotCut()
    {
        var output = new StringWriter();
        var clipboard = new TerminalClipboard(output, null, ClipboardPolicy.Default, true, LocalSession);

        await Assert.ThrowsAsync<ArgumentException>(() => clipboard.SetTextAsync(new string('x', 80_000), Ct).AsTask());

        Assert.Equal(string.Empty, output.ToString());
    }

    [Fact]
    public async Task GetText_UsesTheSystemClipboardOnly()
    {
        var system = new FakeClipboard { Stored = "copied earlier" };
        var withSystem = new TerminalClipboard(new StringWriter(), system, ClipboardPolicy.Default, true, LocalSession);
        var withoutSystem = new TerminalClipboard(new StringWriter(), null, ClipboardPolicy.Default, true, LocalSession);

        Assert.Equal("copied earlier", await withSystem.GetTextAsync(Ct));
        Assert.Null(await withoutSystem.GetTextAsync(Ct));
    }

    /// <summary>Opt-in: it writes the real clipboard. Run it with OPENTAIL_TEST_SYSTEM_CLIPBOARD=1 on Windows. It puts the
    /// text the clipboard held back afterwards, when that text was plain text; a clipboard holding something else keeps the
    /// test's marker.</summary>
    public static bool SystemClipboardTestsEnabled => Environment.GetEnvironmentVariable("OPENTAIL_TEST_SYSTEM_CLIPBOARD") == "1";

    [Fact(Skip = "Writes the real Windows clipboard. Set OPENTAIL_TEST_SYSTEM_CLIPBOARD=1 to run it.", SkipUnless = nameof(SystemClipboardTestsEnabled))]
    public async Task WindowsClipboard_RoundTripsText()
    {
        var clipboard = new TerminalClipboard(new StringWriter(), ClipboardPolicy.Default);
        var original = await clipboard.GetTextAsync(Ct);
        var marker = "opentail clipboard test " + Guid.NewGuid();

        try
        {
            await clipboard.SetTextAsync(marker, Ct);
            Assert.Equal(marker, await clipboard.GetTextAsync(Ct));
        }
        finally
        {
            if (original is not null)
                await clipboard.SetTextAsync(original, Ct);
        }
    }
}

// --smoke starts the app and quits at once. CI runs it on the published build.
if (args.Contains("--smoke", StringComparer.OrdinalIgnoreCase))
{
    await new TuiApp(new SmokeModel()).RunAsync();
    return;
}

// --paste-probe <log> logs every key and paste message to the file. CI runs it on a pseudo-terminal.
if (args.Length == 2 && args[0] == "--paste-probe")
{
    await new TuiApp(new PasteProbe(args[1])).RunAsync();
    return;
}

IModel model = args.Contains("submodel", StringComparer.OrdinalIgnoreCase)
    ? SubModelDemo.Initial()
    : DemoModel.Initial();

// --inline draws the demo in a block of 12 rows below the cursor, so the output above it stays in the scrollback.
var app = args.Contains("--inline", StringComparer.OrdinalIgnoreCase)
    ? new TuiApp(model, TuiMode.Inline, inlineHeight: 12)
    : new TuiApp(model);
await app.RunAsync();

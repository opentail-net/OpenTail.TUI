IModel model = args.Contains("submodel", StringComparer.OrdinalIgnoreCase)
    ? SubModelDemo.Initial()
    : DemoModel.Initial();

var app = new TuiApp(model);
await app.RunAsync();

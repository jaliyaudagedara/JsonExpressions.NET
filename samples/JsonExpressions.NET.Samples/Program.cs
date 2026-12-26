using JsonExpressions.NET.Samples;
using JsonExpressions.NET.Samples.JavaScript;

OrderedDictionary<string, Func<Task>> samples = new(StringComparer.OrdinalIgnoreCase)
{
    ["evaluating"] = ToAsync(EvaluatingSample.Run),
    ["options"] = ToAsync(JsonExpressionEvaluatorOptionsSample.Run),
    ["syntax"] = ToAsync(SyntaxSample.Run),
    ["functions"] = ToAsync(FunctionsSample.Run),
    ["libraries"] = ToAsync(LibrariesSample.Run),
    ["errors"] = ToAsync(ErrorsSample.Run),
    ["javascript-options"] = ToAsync(JavaScriptExpressionLanguageOptionsSample.Run),

    // Last, because it needs an internet connection.
    ["external-library"] = ExternalLibrarySample.RunAsync,
};

if (args.Length > 0 && !samples.ContainsKey(args[0]))
{
    Console.WriteLine($"There is no sample named '{args[0]}'. Use one of: {string.Join(", ", samples.Keys)}.");

    return 1;
}

IEnumerable<string> names = args.Length == 0 ? samples.Keys : [args[0]];

foreach (string name in names)
{
    await samples[name]();
}

return 0;

static Func<Task> ToAsync(Action run)
{
    return () =>
    {
        run();

        return Task.CompletedTask;
    };
}

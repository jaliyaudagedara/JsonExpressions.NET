using JsonExpressions.NET.Samples;
using JsonExpressions.NET.Samples.JavaScript;

Dictionary<string, Func<Task>> samples = new(StringComparer.OrdinalIgnoreCase)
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

if (args.Length == 0)
{
    foreach (Func<Task> runSample in samples.Values)
    {
        await runSample();
    }

    return 0;
}

if (!samples.TryGetValue(args[0], out Func<Task>? run))
{
    Console.WriteLine($"There is no sample named '{args[0]}'. Use one of: {string.Join(", ", samples.Keys)}.");

    return 1;
}

await run();

return 0;

static Func<Task> ToAsync(Action run)
{
    return () =>
    {
        run();

        return Task.CompletedTask;
    };
}

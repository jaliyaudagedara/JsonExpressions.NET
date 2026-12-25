using JsonExpressions.NET.Samples;
using JsonExpressions.NET.Samples.JavaScript;

Dictionary<string, Action> samples = new(StringComparer.OrdinalIgnoreCase)
{
    ["evaluating"] = EvaluatingSample.Run,
    ["options"] = JsonExpressionEvaluatorOptionsSample.Run,
    ["syntax"] = SyntaxSample.Run,
    ["functions"] = FunctionsSample.Run,
    ["libraries"] = LibrariesSample.Run,
    ["errors"] = ErrorsSample.Run,
    ["javascript-options"] = JavaScriptExpressionLanguageOptionsSample.Run,
};

if (args.Length == 0)
{
    foreach (Action runSample in samples.Values)
    {
        runSample();
    }

    return 0;
}

if (!samples.TryGetValue(args[0], out Action? run))
{
    Console.WriteLine($"There is no sample named '{args[0]}'. Use one of: {string.Join(", ", samples.Keys)}.");

    return 1;
}

run();

return 0;

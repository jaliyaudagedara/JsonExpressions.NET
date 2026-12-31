using JsonExpressions.NET.Samples.JavaScript;
using JsonExpressions.NET.Samples.Shared;

SampleRunner samples = new SampleRunner()
    .Add("evaluating", EvaluatingSample.Run)
    .Add("validating", ValidatingSample.Run)
    .Add("evaluator-options", JsonExpressionEvaluatorOptionsSample.Run)
    .Add("context", ContextSample.Run)
    .Add("syntax", SyntaxSample.Run)
    .Add("functions", FunctionsSample.Run)
    .Add("libraries", LibrariesSample.Run)
    .Add("language-options", JavaScriptExpressionLanguageOptionsSample.Run)
    .Add("language-builder", JavaScriptExpressionLanguageBuilderSample.Run)
    .Add("services", ServicesSample.Run)
    .Add("errors", ErrorsSample.Run)

    // Last, because it needs an internet connection.
    .Add("library-from-url", LibraryFromUrlSample.RunAsync);

return await samples.RunAsync(args);

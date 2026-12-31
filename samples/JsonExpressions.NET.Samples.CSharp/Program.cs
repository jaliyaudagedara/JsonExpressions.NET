using JsonExpressions.NET.Samples.CSharp;
using JsonExpressions.NET.Samples.Shared;

SampleRunner samples = new SampleRunner()
    .Add("evaluating", EvaluatingSample.Run)
    .Add("validating", ValidatingSample.Run)
    .Add("evaluator-options", JsonExpressionEvaluatorOptionsSample.Run)
    .Add("context", ContextSample.Run)
    .Add("syntax", SyntaxSample.Run)
    .Add("functions", FunctionsSample.Run)
    .Add("libraries", LibrariesSample.Run)
    .Add("language-options", CSharpExpressionLanguageOptionsSample.Run)
    .Add("language-builder", CSharpExpressionLanguageBuilderSample.Run)
    .Add("services", ServicesSample.Run)
    .Add("errors", ErrorsSample.Run);

return await samples.RunAsync(args);

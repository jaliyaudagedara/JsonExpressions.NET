using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

internal static class TestEvaluator
{
    public static JsonNode? EvaluateString(
        string value,
        CSharpExpressionLanguageOptions? options = null,
        JsonExpressionEvaluatorOptions? evaluatorOptions = null)
    {
        return EvaluateString(value, new CSharpExpressionLanguage(options), evaluatorOptions: evaluatorOptions);
    }

    public static JsonNode? EvaluateString(
        string value,
        CSharpExpressionLanguage language,
        ExpressionContext? context = null,
        JsonExpressionEvaluatorOptions? evaluatorOptions = null)
    {
        JsonExpressionEvaluator evaluator = new(language, evaluatorOptions);

        return evaluator.EvaluateString(
            value,
            context ?? new ExpressionContext(),
            TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Evaluates one expression, written without its marker, and gives the result as JSON text.
    /// </summary>
    public static string Evaluate(string expression, ExpressionContext? context = null)
    {
        return Evaluate(expression, new CSharpExpressionLanguage(), context);
    }

    /// <summary>
    /// Evaluates one expression with a language, and gives the result as JSON text.
    /// </summary>
    public static string Evaluate(string expression, CSharpExpressionLanguage language, ExpressionContext? context = null)
    {
        return EvaluateString($"${{{{ {expression} }}}}", language, context)?.ToJsonString() ?? "null";
    }

    /// <summary>
    /// Evaluates one expression with a language that has what the code adds.
    /// </summary>
    public static string Evaluate(string expression, TestCode code, ExpressionContext? context = null)
    {
        return Evaluate(expression, code.BuildLanguage(), context);
    }

    /// <summary>
    /// Evaluates one expression that must fail, and gives the exception it failed with.
    /// </summary>
    public static T EvaluateExpectingFailure<T>(string expression, ExpressionContext? context = null)
        where T : Exception
    {
        return EvaluateExpectingFailure<T>(expression, new CSharpExpressionLanguage(), context);
    }

    public static T EvaluateExpectingFailure<T>(
        string expression,
        CSharpExpressionLanguage language,
        ExpressionContext? context = null)
        where T : Exception
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => Evaluate(expression, language, context));

        return Assert.IsType<T>(exception.InnerException);
    }

    public static T EvaluateExpectingFailure<T>(string expression, TestCode code, ExpressionContext? context = null)
        where T : Exception
    {
        return EvaluateExpectingFailure<T>(expression, code.BuildLanguage(), context);
    }

    /// <summary>
    /// Builds a language with a function, a library or a using that C# cannot use, and gives the cause.
    /// </summary>
    public static Exception BuildExpectingRefused(TestCode code, string kind, string name)
    {
        return SharedFacts.ExpectRefused("C#", kind, name, () => code.BuildLanguage());
    }

    public static ExpressionContext WithJson(string name, string json)
    {
        return new ExpressionContext().WithJson(name, json);
    }
}

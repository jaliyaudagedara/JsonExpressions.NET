using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

internal static class TestEvaluator
{
    public static JsonNode? EvaluateString(string value, JsonExpressionEvaluatorOptions? evaluatorOptions = null)
    {
        return EvaluateString(value, new CSharpExpressionLanguage(), evaluatorOptions: evaluatorOptions);
    }

    public static JsonNode? EvaluateString(
        string value,
        CSharpExpressionLanguage language,
        ExpressionContext? expressionContext = null,
        JsonExpressionEvaluatorOptions? evaluatorOptions = null)
    {
        JsonExpressionEvaluator evaluator = new(language, evaluatorOptions);

        return evaluator.EvaluateString(
            value,
            expressionContext ?? new ExpressionContext(),
            TestContext.Current.CancellationToken);
    }

    public static JsonNode? EvaluateJson(string json)
    {
        JsonExpressionEvaluator evaluator = new(new CSharpExpressionLanguage());

        return evaluator.EvaluateJson(json, new ExpressionContext(), TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Evaluates one expression, written without its marker, and gives the result as JSON text.
    /// </summary>
    public static string Evaluate(string expression, ExpressionContext? expressionContext = null)
    {
        return Evaluate(expression, new CSharpExpressionLanguage(), expressionContext);
    }

    /// <summary>
    /// Evaluates one expression with a language, and gives the result as JSON text.
    /// </summary>
    public static string Evaluate(
        string expression,
        CSharpExpressionLanguage language,
        ExpressionContext? expressionContext = null)
    {
        return EvaluateString($"${{{{ {expression} }}}}", language, expressionContext)?.ToJsonString() ?? "null";
    }

    /// <summary>
    /// Evaluates one expression with a language that has what the code adds.
    /// </summary>
    public static string Evaluate(string expression, TestCode testCode, ExpressionContext? expressionContext = null)
    {
        return Evaluate(expression, testCode.BuildLanguage(), expressionContext);
    }

    /// <summary>
    /// Evaluates one expression that must fail, and gives the exception it failed with.
    /// </summary>
    public static T EvaluateExpectingFailure<T>(string expression, ExpressionContext? expressionContext = null)
        where T : Exception
    {
        return EvaluateExpectingFailure<T>(expression, new CSharpExpressionLanguage(), expressionContext);
    }

    public static T EvaluateExpectingFailure<T>(
        string expression,
        CSharpExpressionLanguage language,
        ExpressionContext? expressionContext = null)
        where T : Exception
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => Evaluate(expression, language, expressionContext));

        return Assert.IsType<T>(exception.InnerException);
    }

    public static T EvaluateExpectingFailure<T>(
        string expression,
        TestCode testCode,
        ExpressionContext? expressionContext = null)
        where T : Exception
    {
        return EvaluateExpectingFailure<T>(expression, testCode.BuildLanguage(), expressionContext);
    }

    /// <summary>
    /// Builds a language with a function, a library or a using that C# cannot use, and gives the cause.
    /// </summary>
    public static Exception BuildExpectingRefused(TestCode testCode, string kind, string name)
    {
        return SharedFacts.ExpectRefused("C#", kind, name, () => testCode.BuildLanguage());
    }

    public static ExpressionContext WithJson(string name, string json)
    {
        return new ExpressionContext()
            .WithJson(name, json);
    }
}

using System.Text.Json.Nodes;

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
    /// Gives the message of the exception for a function that C# cannot use.
    /// </summary>
    public static string RefusedFunction(string name)
    {
        return $"C# cannot use the function '{name}'.";
    }

    /// <summary>
    /// Gives the message of the exception for a library that C# cannot use.
    /// </summary>
    public static string RefusedLibrary(string name)
    {
        return $"C# cannot use the library '{name}'.";
    }

    /// <summary>
    /// Builds a language with a function that C# cannot use, and gives the cause.
    /// </summary>
    public static Exception BuildExpectingRefusedFunction(TestCode code, string name)
    {
        InvalidOperationException exception = BuildExpectingFailure(code);

        Assert.Equal(RefusedFunction(name), exception.Message);

        return exception.InnerException!;
    }

    /// <summary>
    /// Builds a language with a library that C# cannot use, and gives the cause.
    /// </summary>
    public static Exception BuildExpectingRefusedLibrary(TestCode code, string name)
    {
        InvalidOperationException exception = BuildExpectingFailure(code);

        Assert.Equal(RefusedLibrary(name), exception.Message);

        return exception.InnerException!;
    }

    /// <summary>
    /// Builds a language whose functions or libraries C# cannot use, and gives the exception, which always has the
    /// cause as its inner exception.
    /// </summary>
    public static InvalidOperationException BuildExpectingFailure(TestCode code)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(code.BuildLanguage);

        Assert.NotNull(exception.InnerException);

        return exception;
    }

    public static ExpressionContext WithJson(string name, string json)
    {
        return new ExpressionContext().WithJson(name, json);
    }
}

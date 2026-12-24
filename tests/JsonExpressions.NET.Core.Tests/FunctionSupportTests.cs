using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class FunctionSupportTests
{
    private const string Document =
        """
        [
            "${{ today() }}",
            "${{ today() }}"
        ]
        """;

    private static readonly ExpressionContext _context = new ExpressionContext().WithFunction("today", "() => 1");

    [Fact]
    public void EvaluateJson_LanguageSupportsFunctions_ReceivesThemAndIsAskedOncePerCall()
    {
        FakeLanguage language = new(supportsFunctions: true);
        ExpressionContext context = _context.WithFunction("tomorrow", "() => 2");

        new JsonExpressionEvaluator(language).EvaluateJson(Document, context, TestContext.Current.CancellationToken);

        Assert.Equal(2, language.Calls.Count);
        Assert.Same(context, language.LastContext);
        Assert.Equal(
            ["() => 1", "() => 2"],
            language.CheckedFunctions.Select(function => function.Source).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EvaluateJson_ContextWithoutFunctions_DoesNotAskTheLanguage()
    {
        FakeLanguage language = new();

        new JsonExpressionEvaluator(language).EvaluateJson(
            Document,
            new ExpressionContext(),
            TestContext.Current.CancellationToken);

        Assert.Equal(2, language.Calls.Count);
        Assert.Empty(language.CheckedFunctions);
    }

    [Fact]
    public void EvaluateNode_UnsupportedFunctionAndNoMarkers_Throws()
    {
        AssertRefused(evaluator => evaluator.EvaluateNode(1, _context, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void EvaluateString_UnsupportedFunctionAndNoMarkers_Throws()
    {
        AssertRefused(evaluator => evaluator.EvaluateString("text", _context, TestContext.Current.CancellationToken));
    }

    // The function is refused like any other invalid argument, before the text is parsed.
    [Theory]
    [InlineData("1")]
    [InlineData("not JSON")]
    public void EvaluateJson_UnsupportedFunction_ThrowsBeforeParsing(string json)
    {
        AssertRefused(evaluator => evaluator.EvaluateJson(json, _context, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void EvaluateNode_UnsupportedFunctionAndCancelledToken_ThrowsForTheFunction()
    {
        AssertRefused(evaluator => evaluator.EvaluateNode(1, _context, new CancellationToken(canceled: true)));
    }

    [Fact]
    public void EvaluateJson_UnsupportedFunctionAndCancelledToken_ThrowsForTheFunction()
    {
        AssertRefused(evaluator => evaluator.EvaluateJson("1", _context, new CancellationToken(canceled: true)));
    }

    [Fact]
    public void EvaluateString_SupportsFunctionThrows_ExceptionIsNotWrapped()
    {
        JsonExpressionEvaluator evaluator = new(new LanguageThatThrowsForFunctions());

        Assert.Throws<NotSupportedException>(
            () => evaluator.EvaluateString("${{ today() }}", _context, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void EvaluateString_LanguageDoesNotImplementSupportsFunction_Throws()
    {
        JsonExpressionEvaluator evaluator = new(new LanguageWithoutFunctions());

        Assert.Throws<ArgumentException>(
            () => evaluator.EvaluateString("text", _context, TestContext.Current.CancellationToken));
    }

    private static void AssertRefused(Action<JsonExpressionEvaluator> evaluate)
    {
        FakeLanguage language = new();

        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => evaluate(new JsonExpressionEvaluator(language)));

        Assert.Equal("context", exception.ParamName);
        Assert.StartsWith(
            "The 'Fake' language does not support the context function 'today'.",
            exception.Message,
            StringComparison.Ordinal);
        Assert.Empty(language.Calls);
    }

    private sealed class LanguageWithoutFunctions : IExpressionLanguage
    {
        public string Name => "Plain";

        public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
        {
            return null;
        }
    }

    private sealed class LanguageThatThrowsForFunctions : IExpressionLanguage
    {
        public string Name => "Throwing";

        public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
        {
            return null;
        }

        public bool SupportsFunction(ExpressionFunction contextFunction)
        {
            throw new NotSupportedException();
        }
    }
}

using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ContextSupportTests
{
    private const string Document =
        """
        [
            "${{ today() }}",
            "${{ today() }}"
        ]
        """;

    public static TheoryData<string> Kinds =>
    [
        "function",
        "library",
    ];

    [Fact]
    public void EvaluateJson_LanguageSupportsFunctions_ReceivesThemAndIsAskedOncePerCall()
    {
        FakeLanguage language = new(supportsFunctions: true);
        ExpressionContext context = WithEntry("function").WithFunction("tomorrow", "() => 2");

        new JsonExpressionEvaluator(language).EvaluateJson(Document, context, TestContext.Current.CancellationToken);

        Assert.Equal(2, language.Calls.Count);
        Assert.Same(context, language.LastContext);
        Assert.Equal(["() => 1", "() => 2"], language.CheckedSources);
    }

    [Fact]
    public void EvaluateJson_LanguageSupportsLibraries_ReceivesThemAndIsAskedOncePerCall()
    {
        FakeLanguage language = new(supportsLibraries: true);
        ExpressionContext context = WithEntry("library")
            .WithLibrary("tomorrow", ExpressionLibrary.FromText("second text"));

        new JsonExpressionEvaluator(language).EvaluateJson(Document, context, TestContext.Current.CancellationToken);

        Assert.Equal(2, language.Calls.Count);
        Assert.Same(context, language.LastContext);
        Assert.Equal(["library text", "second text"], language.CheckedSources);
    }

    [Fact]
    public void EvaluateString_LanguageSupportsFunctionsOnly_RefusesTheLibrary()
    {
        FakeLanguage language = new(supportsFunctions: true);
        ExpressionContext context = WithEntry("library").WithFunction("tomorrow", "() => 2");

        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => new JsonExpressionEvaluator(language).EvaluateString(
                "text",
                context,
                TestContext.Current.CancellationToken));

        Assert.Contains("library 'today'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EvaluateJson_ContextWithDataOnly_DoesNotAskTheLanguage()
    {
        FakeLanguage language = new();

        new JsonExpressionEvaluator(language).EvaluateJson(
            Document,
            new ExpressionContext().WithData("order", 1),
            TestContext.Current.CancellationToken);

        Assert.Equal(2, language.Calls.Count);
        Assert.Empty(language.CheckedSources);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EvaluateNode_UnsupportedEntryAndNoMarkers_Throws(string kind)
    {
        AssertRefused(
            kind,
            (evaluator, context) => evaluator.EvaluateNode(1, context, TestContext.Current.CancellationToken));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EvaluateString_UnsupportedEntryAndNoMarkers_Throws(string kind)
    {
        AssertRefused(
            kind,
            (evaluator, context) => evaluator.EvaluateString("text", context, TestContext.Current.CancellationToken));
    }

    // The entry is refused like any other invalid argument, before the text is parsed.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void EvaluateJson_UnsupportedEntry_ThrowsBeforeParsing(string kind)
    {
        Assert.All(["1", "not JSON"], json => AssertRefused(
            kind,
            (evaluator, context) => evaluator.EvaluateJson(json, context, TestContext.Current.CancellationToken)));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EvaluateNode_UnsupportedEntryAndCancelledToken_ThrowsForTheEntry(string kind)
    {
        AssertRefused(
            kind,
            (evaluator, context) => evaluator.EvaluateNode(1, context, new CancellationToken(canceled: true)));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EvaluateJson_UnsupportedEntryAndCancelledToken_ThrowsForTheEntry(string kind)
    {
        AssertRefused(
            kind,
            (evaluator, context) => evaluator.EvaluateJson("1", context, new CancellationToken(canceled: true)));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EvaluateString_SupportCheckThrows_ExceptionIsNotWrapped(string kind)
    {
        JsonExpressionEvaluator evaluator = new(new LanguageWithThrowingSupportChecks());

        Assert.Throws<NotSupportedException>(
            () => evaluator.EvaluateString("text", WithEntry(kind), TestContext.Current.CancellationToken));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EvaluateString_LanguageHasNoSupportCheck_Throws(string kind)
    {
        JsonExpressionEvaluator evaluator = new(new LanguageWithoutSupportChecks());

        Assert.Throws<ArgumentException>(
            () => evaluator.EvaluateString("text", WithEntry(kind), TestContext.Current.CancellationToken));
    }

    private static ExpressionContext WithEntry(string kind)
    {
        ExpressionContext context = new();

        return kind switch
        {
            "function" => context.WithFunction("today", "() => 1"),
            "library" => context.WithLibrary("today", ExpressionLibrary.FromText("library text")),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, message: null),
        };
    }

    private static void AssertRefused(string kind, Action<JsonExpressionEvaluator, ExpressionContext> evaluate)
    {
        FakeLanguage language = new();

        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => evaluate(new JsonExpressionEvaluator(language), WithEntry(kind)));

        Assert.Equal("context", exception.ParamName);
        Assert.StartsWith(
            $"The 'Fake' language does not support the context {kind} 'today'.",
            exception.Message,
            StringComparison.Ordinal);
        Assert.Empty(language.Calls);
    }

    private sealed class LanguageWithoutSupportChecks : IExpressionLanguage
    {
        public string Name => "Plain";

        public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
        {
            return null;
        }
    }

    private sealed class LanguageWithThrowingSupportChecks : IExpressionLanguage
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

        public bool SupportsLibrary(ExpressionLibrary contextLibrary)
        {
            throw new NotSupportedException();
        }
    }
}

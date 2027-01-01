using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class ThreadSafetyTests
{
    private const string DocumentJson =
        """
        {
            "id": "${{ order.id }}",
            "greeting": "Hi ${{ customer.name }}",
            "items": "${{ order.items }}",
            "customer": "${{ customer }}",
            "subtotal": "${{ order.items.Sum(item => item.price * item.quantity) }}",
            "skus": "Items: ${{ order.items.Select(item => item.sku) }}"
        }
        """;

    [Fact]
    public void EvaluateNode_OneEvaluatorOnManyThreads_CompilesEachExpressionOnce()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        CSharpExpressionLanguage language = new();
        JsonExpressionEvaluator evaluator = new(language);

        Workers.ForEach(
            DocumentJson,
            (document, expressionContext) => Assert.NotNull(evaluator.EvaluateNode(
                document,
                expressionContext,
                cancellationToken)));

        Assert.Equal(6, language.CompileCount);
    }

    [Fact]
    public void EvaluateNode_LanguageWithFunctionsOnManyThreads_CompilesOnceAndGivesEveryResult()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("count", "(JsonExpressionValue items) => add(items.Count(), one())")
            .WithFunctions("add", "(int left, int right) => left + right")
            .WithFunctions("one", () => 1);
        CSharpExpressionLanguage language = testCode.BuildLanguage();
        JsonExpressionEvaluator evaluator = new(language);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        ExpressionContext sharedContext = TestShop.CreateContext();
        string documentJson =
            """
            {
                "count": "${{ count(order.items) + one() - one() }}"
            }
            """;

        Workers.ForEach(
            documentJson,
            (document, _) => Assert.Equal(
                """{"count":3}""",
                evaluator.EvaluateNode(document, sharedContext, cancellationToken)!.ToJsonString()));

        Assert.Equal(1, language.CompileCount);
    }
}

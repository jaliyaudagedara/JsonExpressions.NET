using System.Text.Json.Nodes;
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

    [Fact]
    public async Task EvaluateJson_SameExpressionWithOtherVariablesAtTheSameTime_ReadsItsOwn()
    {
        using Barrier bothRequests = new(2);
        CSharpExpressionLanguage language = new TestCode()
            .WithFunctions("waitForOther", () => bothRequests.SignalAndWait(TimeSpan.FromSeconds(30)))
            .BuildLanguage();
        JsonExpressionEvaluator evaluator = new(language);

        string?[] results = await Task.WhenAll(
            Workers.StartThread(() => EvaluateName("John Doe")),
            Workers.StartThread(() => EvaluateName("Jane Doe")));

        Assert.Equal(["""{"name":"John Doe"}""", """{"name":"Jane Doe"}"""], results);

        string? EvaluateName(string name)
        {
            JsonNode? result = evaluator.EvaluateJson(
                """
                {
                    "name": "${{ waitForOther() ? name : null }}"
                }
                """,
                new ExpressionContext()
                    .WithString("name", name),
                TestContext.Current.CancellationToken);

            return result?.ToJsonString();
        }
    }
}

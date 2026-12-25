using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Acornima.Ast;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class ThreadSafetyTests
{
    private const int Workers = 16;

    private const int Rounds = 25;

    private const string DocumentJson =
        """
        {
            "id": "${{ order.id }}",
            "greeting": "Hi ${{ customer.name }}",
            "items": "${{ order.items }}",
            "customer": "${{ customer }}",
            "subtotal": "${{ order.items.reduce((sum, item) => sum + item.price * item.quantity, 0) }}",
            "skus": "Items: ${{ order.items.map(item => item.sku) }}"
        }
        """;

    private const string FailingDocumentJson =
        """
        {
            "orders": [
                "text",
                {
                    "id": "${{ order.missing.id }}"
                }
            ]
        }
        """;

    [Fact]
    public void EvaluateNode_SharedEvaluatorAndDocumentInParallel_MatchesSingleThreadedResult()
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string expected = evaluator
            .EvaluateNode(JsonNode.Parse(DocumentJson), TestShop.CreateContext(), cancellationToken)!
            .ToJsonString();

        ForEachWorker(
            DocumentJson,
            (document, context) => Assert.Equal(
                expected,
                evaluator.EvaluateNode(document, context, cancellationToken)!.ToJsonString()));
    }

    [Fact]
    public void EvaluateNode_SharedDocumentFailsInParallel_EveryFailureHasTheRightPath()
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());

        ForEachWorker(
            FailingDocumentJson,
            (document, context) =>
            {
                JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
                    () => evaluator.EvaluateNode(document, context, TestContext.Current.CancellationToken));

                Assert.Equal("$.orders[1].id", exception.Path);
            });
    }

    [Fact]
    public void EvaluateNode_SharedContextWithFunctionsInParallel_GivesEveryResult()
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());
        ExpressionContext sharedContext = TestShop.CreateContext()
            .WithFunction("count", "items => add(items.length, 1)")
            .WithFunction("add", "(left, right) => left + right");
        string documentJson =
            """
            {
                "count": "${{ count(order.items) }}"
            }
            """;

        ForEachWorker(
            documentJson,
            (document, _) => Assert.Equal(
                """{"count":3}""",
                evaluator.EvaluateNode(document, sharedContext, TestContext.Current.CancellationToken)!.ToJsonString()));
    }

    [Fact]
    public void EvaluateNode_NewLibraryInParallel_IsParsedOnceAndGivesEveryResult()
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage());
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        ExpressionLibrary library = ExpressionLibrary.FromText("exports.count = items => items.length;");
        ConcurrentBag<Script?> scripts = [];
        string documentJson =
            """
            {
                "count": "${{ shop.count(order.items) }}"
            }
            """;

        ForEachWorker(
            documentJson,
            (document, context) =>
            {
                scripts.Add(LibraryParser.Parse("shop", library).Program);
                JsonNode? result = evaluator.EvaluateNode(
                    document,
                    context.WithLibrary("shop", library),
                    cancellationToken);

                Assert.Equal("""{"count":2}""", result?.ToJsonString());
            });

        Assert.Single(scripts.Distinct());
    }

    // A parsed document creates its nodes on first read, so only a freshly parsed one can race.
    private static void ForEachWorker(string documentJson, Action<JsonNode, ExpressionContext> evaluate)
    {
        ParallelOptions parallelOptions = new()
        {
            CancellationToken = TestContext.Current.CancellationToken,
            MaxDegreeOfParallelism = Workers,
        };

        for (int round = 0; round < Rounds; round++)
        {
            JsonNode document = JsonNode.Parse(documentJson)!;
            ExpressionContext context = TestShop.CreateContext();

            Parallel.For(0, Workers, parallelOptions, _ => evaluate(document, context));
        }
    }
}

using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

public abstract partial class LanguageFacts<TLibrary>
{
    private const string ThreadsDocumentJson =
        """
        {
            "id": "${{ order.id }}",
            "greeting": "Hi ${{ customer.name }}",
            "items": "${{ order.items }}",
            "customer": "${{ customer }}",
            "count": "${{ countOf(order.items) }}",
            "twice": "Twice: ${{ shop.twice(order.items[0].quantity) }}"
        }
        """;

    private const string ThreadsExpectedJson =
        """
        {
            "id": 12345678901234567890,
            "greeting": "Hi John Doe",
            "items": [
                {
                    "sku": "PEN-01",
                    "name": "pen",
                    "price": 10.10,
                    "quantity": 2
                },
                {
                    "sku": "NB-02",
                    "name": "notebook",
                    "price": 4.50,
                    "quantity": 1
                }
            ],
            "customer": {
                "name": "John Doe",
                "email": "john.doe@example.com",
                "storeCredit": "42.5"
            },
            "count": 2,
            "twice": "Twice: 4"
        }
        """;

    private LanguageCode<TLibrary> ThreadsCode => WithShop()
        .WithFunctions("countOf", Texts.CountOf);

    [Fact]
    public void EvaluateNode_OneEvaluatorAndDocumentOnManyThreads_GivesEveryResult()
    {
        JsonExpressionEvaluator evaluator = CreateEvaluator(ThreadsCode);
        CancellationToken cancellationToken = TestToken;
        string expected = JsonNode.Parse(ThreadsExpectedJson)!.ToJsonString();

        Workers.ForEach(
            ThreadsDocumentJson,
            (document, expressionContext) => Assert.Equal(
                expected,
                evaluator.EvaluateNode(document, expressionContext, cancellationToken)!.ToJsonString()));
    }

    [Fact]
    public void EvaluateNode_OneDocumentFailsOnManyThreads_EveryFailureHasTheRightPath()
    {
        string json =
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
        JsonExpressionEvaluator evaluator = CreateEvaluator(ThreadsCode);
        CancellationToken cancellationToken = TestToken;

        Workers.ForEach(
            json,
            (document, expressionContext) =>
            {
                JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
                    () => evaluator.EvaluateNode(document, expressionContext, cancellationToken));

                Assert.Equal("$.orders[1].id", exception.Path);
            });
    }

    // Each evaluator has a language of its own, and all read the same variables.
    [Fact]
    public void EvaluateJson_OneContextUsedBySeveralEvaluatorsOnManyThreads_GivesEveryResult()
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        CancellationToken cancellationToken = TestToken;
        string expected = JsonNode.Parse(ThreadsExpectedJson)!.ToJsonString();
        LanguageCode<TLibrary> languageCode = ThreadsCode;

        Parallel.For(
            0,
            Workers.Count,
            new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = Workers.Count,
            },
            _ =>
            {
                JsonExpressionEvaluator evaluator = new(Build(languageCode));

                JsonNode? result = evaluator.EvaluateJson(ThreadsDocumentJson, expressionContext, cancellationToken);

                Assert.Equal(expected, result?.ToJsonString());
            });

        Assert.True(JsonNode.DeepEquals(
            TestShop.CreateContext().Variables["order"],
            expressionContext.Variables["order"]));
    }
}

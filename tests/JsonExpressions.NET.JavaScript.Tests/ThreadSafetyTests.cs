using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Acornima.Ast;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class ThreadSafetyTests
{
    // Each worker creates a language of its own with the same new library.
    [Fact]
    public void Build_LanguagesWithOneNewLibraryOnManyThreads_ParseItOnceAndGiveEveryResult()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        JavaScriptLibrary library = JavaScriptLibrary.FromText("exports.count = items => items.length;");
        ConcurrentBag<Script?> scripts = [];
        string documentJson =
            """
            {
                "count": "${{ shop.count(order.items) }}"
            }
            """;

        Workers.ForEach(
            documentJson,
            (document, expressionContext) =>
            {
                TestCode testCode = new TestCode()
                    .WithLibraries("shop", library);
                JsonExpressionEvaluator evaluator = new(testCode.BuildLanguage());
                scripts.Add(library.Parse().Program);

                JsonNode? result = evaluator.EvaluateNode(document, expressionContext, cancellationToken);

                Assert.Equal("""{"count":2}""", result?.ToJsonString());
            });

        Assert.Single(scripts.Distinct());
    }
}

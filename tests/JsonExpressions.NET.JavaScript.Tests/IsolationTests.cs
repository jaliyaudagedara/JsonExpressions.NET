using System.Text.Json.Nodes;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class IsolationTests
{
    private const string DataJson =
        """
        {
            "a": 1
        }
        """;

    [Fact]
    public void Evaluate_VariableDeclaredInOneExpression_IsNotVisibleInTheNext()
    {
        string json =
            """
            [
                "${{ var leak = 1; leak }}",
                "${{ typeof leak }}"
            ]
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(json, new ExpressionContext());

        Assert.Equal("""[1,"undefined"]""", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_ExpressionAssignsData_HostNodeAndNextExpressionAreUnchanged()
    {
        JsonNode data = JsonNode.Parse(DataJson)!;
        string json =
            """
            [
                "${{ data.a = 5; data.a }}",
                "${{ data.a }}"
            ]
            """;

        JsonNode? result = TestEvaluator.EvaluateJson(json, new ExpressionContext().WithData("data", data));

        Assert.Equal("""[5,1]""", result?.ToJsonString());
        Assert.Equal(JsonNode.Parse(DataJson)!.ToJsonString(), data.ToJsonString());
    }

    [Fact]
    public void Evaluate_ExpressionAssignsObjectProperty_Succeeds()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ data.o = {x:1}; data.o.x }}",
            context: TestEvaluator.WithData(DataJson));

        Assert.Equal("1", result?.ToJsonString());
    }
}

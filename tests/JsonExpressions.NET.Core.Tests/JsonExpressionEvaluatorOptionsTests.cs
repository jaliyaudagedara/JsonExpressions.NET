using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class JsonExpressionEvaluatorOptionsTests
{
    [Fact]
    public void Options_Defaults_AreDocumentedValues()
    {
        JsonExpressionEvaluatorOptions options = new();

        Assert.Equal(TimeSpan.FromSeconds(30), options.EvaluationTimeout);
        Assert.Equal(16_777_216, options.MaxOutputLength);
    }

    // Each new value would fail the document.
    [Fact]
    public void Constructor_EveryOptionChangedLater_KeepsWhatItWasGiven()
    {
        ManualTimeProvider timeProvider = new();
        FakeLanguage language = new(expression =>
        {
            timeProvider.Advance(TimeSpan.FromSeconds(1));

            return JsonValue.Create(expression);
        });
        JsonExpressionEvaluatorOptions options = new();
        JsonExpressionEvaluator evaluator = new(language, options, timeProvider);

        options.EvaluationTimeout = TimeSpan.FromMilliseconds(1);
        options.MaxOutputLength = 1;
        JsonNode? result = evaluator.EvaluateString(
            "${{ a }} and ${{ b }}",
            new ExpressionContext(),
            TestContext.Current.CancellationToken);

        Assert.Equal("a and b", result?.GetValue<string>());
    }
}

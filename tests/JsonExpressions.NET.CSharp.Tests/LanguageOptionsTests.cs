namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// How the language reads its options.
/// </summary>
public sealed class LanguageOptionsTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Options_Defaults_AreDocumentedValues()
    {
        CSharpExpressionLanguageOptions options = new();

        Assert.Equal(4 * 1024 * 1024, options.MaxResultLength);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_MaxResultLengthNotPositive_Throws(int maxResultLength)
    {
        CSharpExpressionLanguageOptions options = new()
        {
            MaxResultLength = maxResultLength,
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => new CSharpExpressionLanguage(options));
    }

    [Fact]
    public void Evaluate_ResultLongerThanTheLimit_Throws()
    {
        CSharpExpressionLanguageOptions options = new()
        {
            MaxResultLength = 1000,
        };

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString("${{ Enumerable.Repeat(\"x\", int.MaxValue) }}", options: options));

        Assert.Equal(
            "The result is longer than the limit of 1000 characters of JSON.",
            Assert.IsType<InvalidOperationException>(exception.InnerException).Message);
    }

    [Fact]
    public void Build_OptionsChangedLater_KeepsWhatItWasGiven()
    {
        CSharpExpressionLanguageOptions options = new()
        {
            MaxResultLength = 100,
        };
        IExpressionLanguage language = new CSharpExpressionLanguageBuilder(options)
            .AddFunctions("one", () => 1)
            .AddLibraries("answer", typeof(Answer))
            .Build();

        options.MaxResultLength = 1;

        Assert.Equal("43", Evaluate(language, "one() + answer.Get()"));
    }

    private static string Evaluate(IExpressionLanguage language, string expression)
    {
        return language.Evaluate(expression, new ExpressionContext(), TestToken)?.ToJsonString() ?? "null";
    }
}

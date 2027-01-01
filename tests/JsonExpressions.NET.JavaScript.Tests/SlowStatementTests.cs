using System.Diagnostics;
using Jint;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

/// <summary>
/// One statement can take long without a loop, such as one that compares two long texts. Every time limit must be seen
/// after such a statement, wherever the language runs JavaScript, and not only after many statements.
/// </summary>
/// <remarks>
/// Each test measures how long the statements take on this machine. Its limit ends during the second statement, and
/// the test fails when the work goes on for the time of half of the statements. So a slow or busy machine
/// changes the limit and the bound in the same way.
/// </remarks>
[Collection(MeasuredTime.Name)]
public sealed class SlowStatementTests
{
    private const int StatementCount = 60;

    private const string Setup = "var first = 'ab'.repeat(8000000); var second = first + 'c';";

    private const string Statement = "first.localeCompare(second);";

    private static readonly string _statements = Setup + string.Concat(Enumerable.Repeat(Statement, StatementCount));

    private static readonly Lazy<(TimeSpan Limit, TimeSpan Bound)> _times = new(MeasureTimes);

    private static TimeSpan Limit => _times.Value.Limit;

    private static TimeSpan Bound => _times.Value.Bound;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Evaluate_SlowStatements_ThrowsAtTheExpressionTimeout(bool removesConstraints)
    {
        JavaScriptExpressionLanguageOptions options = WithLimit(Limit);

        if (removesConstraints)
        {
            options.ConfigureEngine = engineOptions => engineOptions.WithoutConstraint(_ => true);
        }

        AssertEndsWith<TimeoutException>(() => TestEvaluator.EvaluateString("${{ " + _statements + " }}", options));
    }

    [Fact]
    public void Evaluate_SlowStatementsWhileTheResultIsConverted_ThrowsAtTheExpressionTimeout()
    {
        string expression = "({ get value() { " + _statements + " return 1; } })";
        JavaScriptExpressionLanguageOptions options = WithLimit(Limit);

        AssertEndsWith<TimeoutException>(() => TestEvaluator.EvaluateString("${{ " + expression + " }}", options));
    }

    // The language accepts the code while the statements are not slow yet. An expression runs it again.
    [Theory]
    [InlineData(SharedFacts.FunctionKind, "(() => { WORK return value => value; })()", "work(1)")]
    [InlineData(SharedFacts.LibraryKind, "WORK exports.value = 1;", "work.value")]
    public void Evaluate_SlowStatementsWhileAFunctionIsCreatedOrALibraryLoads_ThrowsAtTheExpressionTimeout(
        string kind,
        string text,
        string expression)
    {
        bool isSlow = false;
        JavaScriptExpressionLanguageOptions options = WithLimit(Limit);
        options.ConfigureEngine = engineOptions => engineOptions.Configure(
            engine => engine.SetValue("isSlow", () => isSlow));
        string slowText = text.Replace("WORK", "if (isSlow()) { " + _statements + " }", StringComparison.Ordinal);
        JavaScriptExpressionLanguage language = TestCode.Create(kind, "work", slowText).BuildLanguage(options);
        isSlow = true;

        AssertEndsWith<TimeoutException>(() => Evaluate(language, expression));
    }

    [Theory]
    [InlineData(SharedFacts.FunctionKind, "(() => { WORK return value => value; })()")]
    [InlineData(SharedFacts.LibraryKind, "WORK exports.value = 1;")]
    public void Build_SlowStatementsInAFunctionOrALibrary_ThrowsAtTheTimeLimitOfTheCheck(string kind, string text)
    {
        JavaScriptExpressionLanguage baseLanguage = new(WithLimit(Limit), Limit);
        TestCode testCode = TestCode.Create(kind, "work", text.Replace("WORK", _statements, StringComparison.Ordinal));
        Stopwatch stopwatch = Stopwatch.StartNew();

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => testCode.BuildLanguage(baseLanguage));

        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, Bound);
        Assert.IsType<TimeoutException>(failure.InnerException);
    }

    [Fact]
    public void Evaluate_SlowStatements_ThrowsAtTheEvaluationTimeout()
    {
        JsonExpressionEvaluator evaluator = new(
            new JavaScriptExpressionLanguage(WithLimit(TestEvaluator.GenerousBound * 10)),
            new JsonExpressionEvaluatorOptions
            {
                EvaluationTimeout = Limit,
            });

        JsonExpressionException exception = AssertEndsWith<TimeoutException>(
            () => evaluator.EvaluateString(
                "${{ " + _statements + " }}",
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        Assert.StartsWith("The evaluation did not finish", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_SlowStatements_EndsWhenTheCallerCancels()
    {
        JsonExpressionEvaluator evaluator = new(
            new JavaScriptExpressionLanguage(WithLimit(TestEvaluator.GenerousBound * 10)));
        using CancellationTokenSource caller = new();
        caller.CancelAfter(Limit);
        Stopwatch stopwatch = Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(
            () => evaluator.EvaluateString("${{ " + _statements + " }}", new ExpressionContext(), caller.Token));

        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, Bound);
    }

    private static JavaScriptExpressionLanguageOptions WithLimit(TimeSpan expressionTimeout)
    {
        return new JavaScriptExpressionLanguageOptions
        {
            ExpressionTimeout = expressionTimeout,
            MaxStatements = TestEvaluator.ManyStatements,
            MaxMemoryBytes = TestEvaluator.MuchMemory,
        };
    }

    // The first run in a process takes longer than a later one, so it is not counted.
    private static (TimeSpan Limit, TimeSpan Bound) MeasureTimes()
    {
        const int more = 10;
        Measure(statementCount: 1);
        TimeSpan withOne = MeasureShortest(statementCount: 1);
        TimeSpan withMore = MeasureShortest(statementCount: 1 + more);
        TimeSpan oneStatement = (withMore - withOne) / more;
        TimeSpan limit = withOne + (oneStatement / 2);

        Assert.True(
            oneStatement > TimeSpan.FromMilliseconds(1),
            $"The statement could not be timed on this machine: one took {withOne} and {1 + more} took {withMore}.");

        return (limit, limit + (oneStatement * (StatementCount / 2)));
    }

    // A pause of the machine makes a run longer and never shorter, so the shortest of three is the closest.
    private static TimeSpan MeasureShortest(int statementCount)
    {
        return Enumerable.Range(0, 3).Min(_ => Measure(statementCount));
    }

    private static TimeSpan Measure(int statementCount)
    {
        JavaScriptExpressionLanguage language = new(WithLimit(TestEvaluator.GenerousBound * 10));
        Stopwatch stopwatch = Stopwatch.StartNew();

        Evaluate(language, Setup + string.Concat(Enumerable.Repeat(Statement, statementCount)));

        return stopwatch.Elapsed;
    }

    private static string Evaluate(JavaScriptExpressionLanguage language, string expression)
    {
        return new JsonExpressionEvaluator(language)
            .EvaluateString("${{ " + expression + " }}", new ExpressionContext(), TestContext.Current.CancellationToken)
            ?.ToJsonString() ?? "null";
    }

    // The expression fails with the time limit as its cause, long before all its statements ran.
    private static JsonExpressionException AssertEndsWith<TInnerException>(Func<object?> evaluate)
        where TInnerException : Exception
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(evaluate);

        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, Bound);
        Assert.IsType<TInnerException>(exception.InnerException);

        return exception;
    }
}

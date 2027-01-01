using System.Diagnostics;
using System.Globalization;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class ErrorTests
{
    [Fact]
    public void Name_Language_IsTheOneInItsMessages()
    {
        Assert.Equal("C#", new CSharpExpressionLanguage().Name);
    }

    [Theory]
    [InlineData("nope", "CS0103 at 1:1: ")]
    [InlineData("order.items.Select(i => )", "CS1525 at 1:25: ")]
    [InlineData("1; 2", "CS1002 at 1:5: ")]
    [InlineData("1); Other(", "CS1073 at 1:2: ")]
    [InlineData("order.items\n    .Count(i => nope)", "CS0103 at 2:17: ")]
    [InlineData("order.status is string", "CS0184 at 1:1: ")]
    public void Evaluate_NotValidCSharp_GivesTheFirstErrorWithItsPosition(string expression, string expectedStart)
    {
        Assert.StartsWith(expectedStart, GetCompileError(expression), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("#line 5\n1", "Error at 1:1: The preprocessor directive '#line 5' cannot be used here.")]
    [InlineData("1\n#if DEBUG\n+ 1\n#endif", "Error at 2:1: The preprocessor directive '#if DEBUG' cannot be used here.")]
    [InlineData("1 + ξx", "Error at 1:5: The name 'ξx' cannot start with 'ξ'.")]
    [InlineData("order.\\u03BEx", "Error at 1:7: The name 'ξx' cannot start with 'ξ'.")]
    [InlineData("this.order", "Error at 1:1: The keyword 'this' cannot be used here.")]
    [InlineData("order.items.Select(i => base.ToString())", "Error at 1:25: The keyword 'base' cannot be used here.")]
    [InlineData("await order", "Error at 1:1: The keyword 'await' cannot be used here.")]
    public void Evaluate_CodeThatWouldReachTheGeneratedCode_SaysWhatCannotBeUsed(string expression, string expected)
    {
        Assert.Equal(expected, GetCompileError(expression));
    }

    [Fact]
    public void Evaluate_ErrorNamesAPropertyInGreek_ShowsItsWholeName()
    {
        Assert.Contains(
            "JsonExpressionValue.άναξ",
            GetCompileError("order.άναξ = 1"),
            StringComparison.Ordinal);
    }

    // A line break in a string gives the error where the string starts.
    [Theory]
    [InlineData("\"a\nb\"", "CS1010 at 1:1: ")]
    [InlineData("order.id + \"a\nb\" + nope(", "CS1010 at 1:12: ")]
    [InlineData("$\"a{1}\nb\"", "CS1039 at 1:6: ")]
    public void Evaluate_LineBreakInsideAString_GivesTheErrorWhereTheStringStarts(
        string expression,
        string expectedStart)
    {
        Assert.StartsWith(expectedStart, GetCompileError(expression), StringComparison.Ordinal);
    }

    // A mistake inside a token comes first only when it starts before the first error that C# reports, not at it.
    [Theory]
    [InlineData("nope(, \"\\q\")", "CS0839 at 1:6: ")]
    [InlineData("order.items.Select(i => ) + \"\\q\"", "CS1525 at 1:25: ")]
    [InlineData("\"a\" \u00A7", "CS1073 at 1:5: ")]
    public void Evaluate_MistakeInATokenAfterTheFirstError_GivesTheFirstError(string expression, string expectedStart)
    {
        Assert.StartsWith(expectedStart, GetCompileError(expression), StringComparison.Ordinal);
    }

    // There the await is in a lambda of the author, which C#'s own message is about.
    [Fact]
    public void Evaluate_AwaitInsideTheAuthorsOwnLambda_KeepsWhatCSharpSays()
    {
        const string task = "System.Threading.Tasks.Task.FromResult(1)";
        TestCode function = new TestCode()
            .WithFunctions("f", $"(int x) => await {task}");

        Assert.StartsWith(
            "CS4034 at 1:25: ",
            GetCompileError($"order.items.Select(i => await {task})"),
            StringComparison.Ordinal);
        Assert.StartsWith(
            "CS4034 at 1:12: ",
            TestEvaluator.BuildExpectingRefused(function, SharedFacts.FunctionKind, "f").Message,
            StringComparison.Ordinal);
        Assert.Equal(
            "2",
            TestEvaluator.Evaluate($"order.items.Select(async i => await {task}).Count()", TestShop.CreateContext()));
    }

    [Theory]
    [InlineData("((dynamic)order).items", "CS0656 at 1:2: ")]
    [InlineData("Console.WriteLine()", "CS0103 at 1:1: ")]
    public void Evaluate_NotAvailable_IsACompileError(string expression, string expectedStart)
    {
        Assert.StartsWith(expectedStart, GetCompileError(expression), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("order.items = null")]
    [InlineData("order.items.JsonExpressionValue")]
    [InlineData("order()")]
    public void Evaluate_NotValidCSharp_ShowsNoGeneratedName(string expression)
    {
        string message = GetCompileError(expression);

        Assert.Matches("^(CS[0-9]+|Error) at 1:[0-9]+: ", message);
        Assert.DoesNotContain("ξ", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_ThreadWithAnotherUICulture_GivesEnglishErrors()
    {
        CultureInfo culture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            string english = GetCompileError(")");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

            Assert.Equal(english, GetCompileError(")"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    // C# only warns about these, but nobody would see that.
    [Theory]
    [InlineData("getText() == \"John Doe\"", "CS0252")]
    [InlineData("\"John Doe\" != getText()", "CS0253")]
    [InlineData("new[] { 1 }.Count() == null", "CS0472")]
    [InlineData("DateTime.UnixEpoch != null", "CS8073")]
    [InlineData("new[] { 1 }.Count() < null", "CS0464")]
    [InlineData("new[] { 1 }.Count() + null", "CS0458")]
    [InlineData("(byte)1.GetHashCode() == 300", "CS0652")]
    public void Evaluate_ResultIsAlwaysTheSame_Fails(string code, string expectedId)
    {
        const string getText = "object () => \"John Doe\"";
        TestCode functions = new TestCode()
            .WithFunctions("getText", getText);

        Assert.StartsWith(
            $"{expectedId} at 1:1: ",
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(code, functions).Message,
            StringComparison.Ordinal);
        Assert.StartsWith(
            $"{expectedId} at 1:7: ",
            TestEvaluator.BuildExpectingRefused(
                functions
                    .WithFunctions("f", $"() => {code}"),
                SharedFacts.FunctionKind,
                "f").Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_CodeTooDeepForTheCompiler_IsACompileError()
    {
        string expression = string.Concat(Enumerable.Repeat("- ", 100_000)) + "1";

        Assert.StartsWith("CS8078 at 1:", GetCompileError(expression), StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_ExpressionThrows_PassesTheExceptionOnUnchanged()
    {
        FormatException exception = TestEvaluator.EvaluateExpectingFailure<FormatException>(
            "order.note ?? throw new FormatException(\"No note.\")",
            TestShop.CreateContext());

        Assert.Equal("No note.", exception.Message);
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public void Evaluate_IntegerOverflow_Throws()
    {
        TestEvaluator.EvaluateExpectingFailure<OverflowException>(
            "order.items.Count() + int.MaxValue",
            TestShop.CreateContext());
    }

    [Theory]
    [InlineData("((Func<int>)(() => { cancel(); return 1; }))()")]
    [InlineData("new[] { 1 }.Select(n => { cancel(); return n; })")]
    public void Evaluate_TokenCancelledWhileItRuns_ThrowsOperationCanceledException(string expression)
    {
        IExpressionLanguage language = new CSharpExpressionLanguage();
        using CancellationTokenSource cancellationTokenSource = new();
        AppContext.SetData("ErrorTests.Source", cancellationTokenSource);
        string cancelling = expression.Replace(
            "cancel()",
            "((System.Threading.CancellationTokenSource)AppContext.GetData(\"ErrorTests.Source\")).Cancel()",
            StringComparison.Ordinal);

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => language.Evaluate(cancelling, new ExpressionContext(), cancellationTokenSource.Token));

        Assert.Equal(cancellationTokenSource.Token, exception.CancellationToken);
    }

    [Fact]
    public void Evaluate_TokenAlreadyCancelled_DoesNotCompileTheExpression()
    {
        CSharpExpressionLanguage language = new();
        string longExpression = string.Join(" + ", Enumerable.Repeat("1", 200_000));
        Stopwatch stopwatch = Stopwatch.StartNew();

        Assert.Throws<OperationCanceledException>(
            () => ((IExpressionLanguage)language)
                .Evaluate(longExpression, new ExpressionContext(), new CancellationToken(true)));
        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Assert.Equal(0, language.CompileCount);
    }

    // The expression is compiled already, so nothing but the token stops it.
    [Fact]
    public void Evaluate_TokenAlreadyCancelled_DoesNotRunACompiledExpression()
    {
        int runCount = 0;
        TestCode testCode = new TestCode()
            .WithFunctions("count", () => ++runCount);
        IExpressionLanguage language = testCode.BuildLanguage();

        language.Evaluate("count()", new ExpressionContext(), TestContext.Current.CancellationToken);
        Assert.Throws<OperationCanceledException>(
            () => language.Evaluate("count()", new ExpressionContext(), new CancellationToken(true)));

        Assert.Equal(1, runCount);
    }

    [Fact]
    public void EvaluateString_LastExpressionPassesEvaluationTimeout_IsReportedAsATimeout()
    {
        JsonExpressionEvaluatorOptions options = new()
        {
            EvaluationTimeout = TimeSpan.FromSeconds(2),
        };

        // It waits for a timer, as the time limit does. When the thread pool is busy, both are late.
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateString(
                "${{ ((Func<int>)(() => { System.Threading.Tasks.Task.Delay(2500).Wait(); return 1; }))() }}",
                evaluatorOptions: options));

        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    private static string GetCompileError(string expression)
    {
        return TestEvaluator
            .EvaluateExpectingFailure<InvalidOperationException>(expression, TestShop.CreateContext())
            .Message;
    }
}

using System.Diagnostics;
using System.Globalization;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class ErrorTests
{
    private const string ConstantOfJsonExpressionValueExpected =
        "A constant value of type 'JsonExpressionValue' is expected";

    private const string CannotInitializeObject =
        "Cannot initialize type 'object' with a collection expression because the type is not constructible.";

    private const string NoSuchMethod =
        "CS1061 at 1:13: 'JsonExpressionValue' does not contain a definition for 'Nope' and no accessible extension "
        + "method 'Nope' accepting a first argument of type 'JsonExpressionValue' could be found (are you missing a "
        + "using directive or an assembly reference?)";

    [Fact]
    public void Name_Language_IsTheOneInItsMessages()
    {
        Assert.Equal("C#", new CSharpExpressionLanguage().Name);
    }

    [Theory]
    [InlineData("order.items.Nope()", NoSuchMethod)]
    [InlineData("nope", "CS0103 at 1:1: The name 'nope' does not exist in the current context")]
    [InlineData("order.items.Select(i => )", "CS1525 at 1:25: Invalid expression term ')'")]
    [InlineData("1; 2", "CS1002 at 1:5: ; expected")]
    [InlineData("1); Other(", "CS1073 at 1:2: Unexpected token ')'")]
    [InlineData("order.items.Where(i => i.price > 5).Count())", "CS1073 at 1:44: Unexpected token ')'")]
    [InlineData("customer.name + \" x\" \"y\"", "CS1073 at 1:22: Unexpected token '\"y\"'")]
    [InlineData(
        "order.items\n    .Count(i => nope)",
        "CS0103 at 2:17: The name 'nope' does not exist in the current context")]
    [InlineData(
        "order.status is string",
        "CS0184 at 1:1: The given expression is never of the provided ('string') type")]
    [InlineData(
        "order.άναξ = 1",
        "CS0200 at 1:1: Property or indexer 'JsonExpressionValue.άναξ' cannot be assigned to -- it is read only")]
    [InlineData("#line 5\n1", "Error at 1:1: The preprocessor directive '#line 5' cannot be used here.")]
    [InlineData("1\n#if DEBUG\n+ 1\n#endif", "Error at 2:1: The preprocessor directive '#if DEBUG' cannot be used here.")]
    [InlineData("1 + ξx", "Error at 1:5: The name 'ξx' cannot start with 'ξ'.")]
    [InlineData("order.\\u03BEx", "Error at 1:7: The name 'ξx' cannot start with 'ξ'.")]
    [InlineData("this.order", "Error at 1:1: The keyword 'this' cannot be used here.")]
    [InlineData("order.items.Select(i => base.ToString())", "Error at 1:25: The keyword 'base' cannot be used here.")]
    public void Evaluate_NotValidCSharp_GivesTheFirstErrorWithItsPosition(string expression, string expected)
    {
        Assert.Equal(expected, GetCompileError(expression));
    }

    // A line break in a string gives the error where the string starts.
    [Theory]
    [InlineData("\"a\nb\"", "CS1010 at 1:1: Newline in constant")]
    [InlineData("order.id + \"a\nb\" + nope(", "CS1010 at 1:12: Newline in constant")]
    [InlineData("$\"a{1}\nb\"", "CS1039 at 1:6: Unterminated string literal")]
    public void Evaluate_LineBreakInsideAString_GivesTheErrorWhereTheStringStarts(string expression, string expected)
    {
        Assert.Equal(expected, GetCompileError(expression));
    }

    // A mistake inside a token comes first only when it starts before the first error that C# reports, not at it.
    [Theory]
    [InlineData("nope(, \"\\q\")", "CS0839 at 1:6: Argument missing")]
    [InlineData("order.items.Select(i => ) + \"\\q\"", "CS1525 at 1:25: Invalid expression term ')'")]
    [InlineData("\"a\" \u00A7", "CS1073 at 1:5: Unexpected token '\u00A7'")]
    public void Evaluate_MistakeInATokenAfterTheFirstError_GivesTheFirstError(string expression, string expected)
    {
        Assert.Equal(expected, GetCompileError(expression));
    }

    // C#'s own message for it names the generated method around the text.
    [Theory]
    [InlineData("await order", "Error at 1:1: The keyword 'await' cannot be used here.")]
    [InlineData(
        "1 + await System.Threading.Tasks.Task.FromResult(1)",
        "Error at 1:5: The keyword 'await' cannot be used here.")]
    public void Evaluate_Await_SaysThatItCannotBeUsed(string expression, string expected)
    {
        Assert.Equal(expected, GetCompileError(expression));
    }

    // There the await is in a lambda of the author, which C#'s own message is about.
    [Fact]
    public void Evaluate_AwaitInsideTheAuthorsOwnLambda_KeepsWhatCSharpSays()
    {
        const string task = "System.Threading.Tasks.Task.FromResult(1)";
        TestCode function = new TestCode()
            .WithFunctions("f", $"(int x) => await {task}");

        Assert.StartsWith(
            "CS4034 at 1:25: The 'await' operator can only be used within an async lambda expression.",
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
    [InlineData("order.items.map(i => i.price)", "CS1061 at 1:13: ")]
    [InlineData("`Hi ${customer.name}`", "CS1525 at 1:1: ")]
    [InlineData("((dynamic)order).items", "CS0656 at 1:2: ")]
    [InlineData("Console.WriteLine()", "CS0103 at 1:1: ")]
    public void Evaluate_NotAvailable_IsACompileError(string expression, string expectedStart)
    {
        Assert.StartsWith(expectedStart, GetCompileError(expression), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("order.items = null")]
    [InlineData("(order.items, order.id) = (1, 2)")]
    [InlineData("customer is { name: 1 }")]
    [InlineData("order.Equals")]
    [InlineData("order.items.JsonExpressionValue")]
    [InlineData("MemberwiseClone(1)")]
    [InlineData("static () => order")]
    [InlineData("new JsonExpressionValue()")]
    [InlineData("new List<Nope>()")]
    [InlineData("throw new Exception()")]
    [InlineData("order()")]
    [InlineData("new order()")]
    [InlineData("(order)1")]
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
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            Assert.Equal(NoSuchMethod, GetCompileError("order.items.Nope()"));
            Assert.Equal("CS1525 at 1:1: Invalid expression term ')'", GetCompileError(")"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    // C# only warns about these, but nobody would see that.
    [Theory]
    [InlineData(
        "getText() == \"John Doe\"",
        "CS0252 at 1:{0}: Possible unintended reference comparison; to get a value comparison, cast the left hand side to "
        + "type 'string'")]
    [InlineData(
        "\"John Doe\" != getText()",
        "CS0253 at 1:{0}: Possible unintended reference comparison; to get a value comparison, cast the right hand side "
        + "to type 'string'")]
    [InlineData(
        "JsonExpressionValue.FromNode(\"John Doe\") == getText()",
        "CS0253 at 1:{0}: Possible unintended reference comparison; to get a value comparison, cast the right hand side "
        + "to type 'JsonExpressionValue'")]
    [InlineData(
        "new[] { 1 }.Count() == null",
        "CS0472 at 1:{0}: The result of the expression is always 'false' since a value of type 'int' is never equal to "
        + "'null' of type 'int?'")]
    [InlineData(
        "DateTime.UnixEpoch != null",
        "CS8073 at 1:{0}: The result of the expression is always 'true' since a value of type 'DateTime' is never equal "
        + "to 'null' of type 'DateTime?'")]
    [InlineData(
        "new[] { 1 }.Count() < null",
        "CS0464 at 1:{0}: Comparing with null of type 'int?' always produces 'false'")]
    [InlineData(
        "new[] { 1 }.Count() + null",
        "CS0458 at 1:{0}: The result of the expression is always 'null' of type 'int?'")]
    [InlineData(
        "(byte)1.GetHashCode() == 300",
        "CS0652 at 1:{0}: Comparison to integral constant is useless; the constant is outside the range of type 'byte'")]
    public void Evaluate_ResultIsAlwaysTheSame_Fails(string code, string expected)
    {
        const string getText = "object () => \"John Doe\"";
        TestCode functions = new TestCode()
            .WithFunctions("getText", getText);

        Assert.Equal(
            GetExpected(string.Empty),
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(code, functions).Message);
        Assert.Equal(
            GetExpected("() => "),
            TestEvaluator.BuildExpectingRefused(
                functions
                    .WithFunctions("f", $"() => {code}"),
                SharedFacts.FunctionKind,
                "f").Message);

        string GetExpected(string textBefore)
        {
            return string.Format(CultureInfo.InvariantCulture, expected, textBefore.Length + 1);
        }
    }

    [Theory]
    [InlineData("(string)getText() == \"John Doe\"", "true")]
    [InlineData("getText().Equals(\"John Doe\")", "true")]
    [InlineData("getText() == null", "false")]
    [InlineData("order.missing == null", "true")]
    [InlineData("order.items[0].quantity == null", "false")]
    [InlineData("order.items.Select(item => item.name) == null", "false")]
    [InlineData("order.missing?.To<int>() == null", "true")]
    public void Evaluate_ComparisonThatCanDiffer_Works(string expression, string expected)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        TestCode testCode = new TestCode()
            .WithFunctions("getText", "object () => \"John Doe\"");

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode, expressionContext));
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

    [Fact]
    public void Evaluate_FunctionNotCalled_SaysToCallIt()
    {
        InvalidOperationException exception = TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(
            "order.GetType",
            TestShop.CreateContext());

        Assert.Equal(
            "The result is a function, which cannot be written as JSON. Add () to call it.",
            exception.Message);
    }

    [Theory]
    [InlineData("order.Equals", "CS8917 at 1:7: The delegate type could not be inferred.")]
    [InlineData(
        "order.ToString + 1",
        "CS0019 at 1:1: Operator '+' cannot be applied to operands of type 'method group' and 'int'")]
    [InlineData(
        "order.ToString.id",
        "CS0119 at 1:7: 'JsonExpressionValue.ToString()' is a method, which is not valid in the given context")]
    public void Evaluate_MemberOfJsonReadAsAProperty_GivesTheErrorOfCSharp(string expression, string expected)
    {
        Assert.Equal(
            expected,
            TestEvaluator
                .EvaluateExpectingFailure<InvalidOperationException>(expression, TestShop.CreateContext())
                .Message);
    }

    [Theory]
    [InlineData("order.items[0].quantity is 2", "1:28")]
    [InlineData("order.items[0].quantity switch { 2 => \"two\", _ => \"other\" }", "1:34")]
    [InlineData("order.items[0].price switch { > 5 => \"high\", _ => \"low\" }", "1:33")]
    [InlineData("order.items[0].name is \"pen\"", "1:24")]
    public void Evaluate_ConstantPatternOnData_GivesTheErrorOfCSharp(string expression, string position)
    {
        Assert.Equal($"CS9135 at {position}: {ConstantOfJsonExpressionValueExpected}", GetCompileError(expression));
    }

    [Theory]
    [InlineData("(int)order.items[0].quantity is 2", "true")]
    [InlineData("(int)order.items[0].quantity switch { 2 => \"two\", _ => \"other\" }", "\"two\"")]
    [InlineData("(decimal)order.items[0].price switch { > 5 => \"high\", _ => \"low\" }", "\"high\"")]
    [InlineData("(string)order.items[0].name is \"pen\"", "true")]
    public void Evaluate_ConstantPatternOnDataThatIsCast_Works(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, TestShop.CreateContext()));
    }

    [Theory]
    [InlineData("[1, 2, 3]", "1:1")]
    [InlineData("order.items.Any() ? [1] : [2]", "1:21")]
    public void Evaluate_CollectionExpressionAsTheResult_GivesTheErrorOfCSharp(string expression, string position)
    {
        Assert.Equal($"CS9174 at {position}: {CannotInitializeObject}", GetCompileError(expression));
    }

    [Fact]
    public void Build_FunctionTextWithTheSameMistakes_HasTheSameErrors()
    {
        TestCode pattern = new TestCode()
            .WithFunctions("IsTwo", "(JsonExpressionValue value) => value is 2");
        TestCode collection = new TestCode()
            .WithFunctions("Numbers", "object () => [1, 2, 3]");

        Assert.Equal(
            $"CS9135 at 1:41: {ConstantOfJsonExpressionValueExpected}",
            TestEvaluator.BuildExpectingRefused(pattern, SharedFacts.FunctionKind, "IsTwo").Message);
        Assert.Equal(
            $"CS9174 at 1:14: {CannotInitializeObject}",
            TestEvaluator.BuildExpectingRefused(collection, SharedFacts.FunctionKind, "Numbers").Message);
    }

    [Theory]
    [InlineData("((Func<int>)(() => { cancel(); return 1; }))()")]
    [InlineData("((Func<int>)(() => { cancel(); throw new FormatException(); }))()")]
    [InlineData("new[] { 1 }.Select(n => { cancel(); return n; })")]
    public void Evaluate_TokenCancelledWhileItRuns_ThrowsOperationCanceledException(string expression)
    {
        JsonExpressionEvaluator evaluator = new(new CSharpExpressionLanguage());
        using CancellationTokenSource cancellationTokenSource = new();
        AppContext.SetData("ErrorTests.Source", cancellationTokenSource);
        string cancelling = expression.Replace(
            "cancel()",
            "((System.Threading.CancellationTokenSource)AppContext.GetData(\"ErrorTests.Source\")).Cancel()",
            StringComparison.Ordinal);

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => evaluator.EvaluateString(
                "${{ " + cancelling + " }}",
                new ExpressionContext(),
                cancellationTokenSource.Token));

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

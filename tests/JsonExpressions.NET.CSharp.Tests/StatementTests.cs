using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// An expression that is the body of a C# method with statements, which gives what it returns.
/// </summary>
public sealed class StatementTests
{
    [Theory]
    [InlineData("int i = 10; int j = 11; return i + j;", "21")]
    [InlineData("{ return 1; }", "1")]
    [InlineData("var total = order.items.Sum(item => item.price * item.quantity); return total;", "24.70")]
    public void Evaluate_Statements_GiveWhatTheyReturn(string statements, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(statements, TestShop.CreateContext()));
    }

    [Fact]
    public void Evaluate_LocalNamedLikeAVariable_IsTheLocal()
    {
        ExpressionContext expressionContext = TestShop.CreateContext();

        Assert.Equal("3", TestEvaluator.Evaluate("int order = 3; return order;", expressionContext));
        Assert.Equal(
            "\"John Doe\"",
            TestEvaluator.Evaluate("string order = customer.name; return order;", expressionContext));
    }

    [Theory]
    [InlineData("${{\n// sum\nint i = 1; /* }} */\nreturn i + 1; // done\n}}", "2")]
    [InlineData("${{\nreturn 1;\n// last\n}}", "1")]
    [InlineData("Total: ${{ int i = 1; return i + 1; }} items", "\"Total: 2 items\"")]
    public void EvaluateString_StatementsWithCommentsOrTextAround_GivesTheResult(string value, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value);

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Theory]
    [InlineData("int i = 10 \n return i;", "CS1002 at 1:11: ")]
    [InlineData("int i = 10;\nint j = ;\nreturn i;", "CS1525 at 2:9: ")]
    [InlineData("int i = 10;\n  int j = \"x\";\nreturn i;", "CS0029 at 2:11: ")]
    [InlineData("return order.id", "CS1002 at 1:16: ")]
    [InlineData("if (order.id > 1) { return 1;", "CS1513 at 1:30: ")]
    [InlineData("string text = \"a\nb\"; return text;", "CS1010 at 1:15: ")]
    public void Evaluate_StatementsThatAreNotValidCSharp_GiveTheErrorWithItsPosition(
        string statements,
        string expectedStart)
    {
        Assert.StartsWith(expectedStart, GetCompileError(statements), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("order.id +", "CS1733 at 1:11: ")]
    [InlineData("order.id + 1 2", "CS1073 at 1:14: ")]
    [InlineData("", "CS1733 at 1:1: ")]
    [InlineData("// only a comment\n", "CS1733 at 1:1: ")]
    [InlineData(")\n// a comment", "CS1525 at 1:1: ")]
    [InlineData("order.id )\n// a comment", "CS1073 at 1:10: ")]
    [InlineData("order.id + 1 }", "CS1073 at 1:14: ")]
    [InlineData("order.items\n  .Count() }\n// total\n// more", "CS1073 at 2:12: ")]
    public void Evaluate_ExpressionThatIsNotValidCSharp_KeepsTheErrorOfAnExpression(
        string expression,
        string expectedStart)
    {
        IExpressionLanguage language = new CSharpExpressionLanguage();

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => language.Evaluate(expression, TestShop.CreateContext(), TestContext.Current.CancellationToken));

        Assert.StartsWith(expectedStart, exception.Message, StringComparison.Ordinal);
    }

    // Roslyn throws while it gives the errors of this text. Which error it gives depends on its version.
    [Fact]
    public void Evaluate_TextThatRoslynFailsOn_GivesACompileErrorWithItsLine()
    {
        IExpressionLanguage language = new CSharpExpressionLanguage();

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => language.Evaluate(
                "[ [\n// c\n@",
                TestShop.CreateContext(),
                TestContext.Current.CancellationToken));

        Assert.Matches(@"^CS\d{4} at 3:\d: ", exception.Message);
    }

    // The text is read on its own, so it ends the block of the generated method only as an error.
    [Theory]
    [InlineData("return 1; } object Other() { return 2;", "CS1073 at 1:11: Unexpected token '}'")]
    [InlineData("return 1; }", "CS1073 at 1:11: Unexpected token '}'")]
    [InlineData("return 1;\n}\n// a comment\n// more", "CS1073 at 2:1: Unexpected token '}'")]
    [InlineData("return 1 }", "CS1002 at 1:10: ")]
    [InlineData("} return 1; {", "CS1525 at 1:1: ")]
    public void Evaluate_StatementsThatEndTheGeneratedMethod_AreRefused(string statements, string expectedStart)
    {
        Assert.StartsWith(expectedStart, GetCompileError(statements), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("int i = 10; i++;")]
    [InlineData(";")]
    public void Evaluate_StatementsThatGiveNoValue_ShowNoGeneratedName(string statements)
    {
        string message = GetCompileError(statements);

        Assert.StartsWith("CS0161: ", message, StringComparison.Ordinal);
        Assert.DoesNotContain("ξ", message, StringComparison.Ordinal);
    }

    // The guards of an expression cover statements too.
    [Theory]
    [InlineData("yield return 1;", "1:1: The keyword 'yield' cannot be used here.")]
    [InlineData("return this;", "1:8: The keyword 'this' cannot be used here.")]
    [InlineData("int i = 1;\n#line 5\nreturn i;", "2:1: The preprocessor directive '#line 5' cannot be used here.")]
    [InlineData("int i = 1;\nreturn i;\n  #if A", "3:3: The preprocessor directive '#if A' cannot be used here.")]
    public void Evaluate_StatementsThatWouldReachTheGeneratedCode_AreRefused(string statements, string expected)
    {
        Assert.Equal($"Error at {expected}", GetCompileError(statements));
    }

    // In its own function, the author's yield is about that function, as C# says.
    [Fact]
    public void Evaluate_YieldInALocalFunction_Works()
    {
        const string statements =
            "IEnumerable<int> Numbers() { yield return 1; yield return 2; } return Numbers().Sum();";

        Assert.Equal("3", TestEvaluator.Evaluate(statements));
    }

    // A function is a lambda. Its body can have statements, but its text is not the body of a method.
    [Fact]
    public void Build_FunctionTextWithStatementsAlone_IsRefused()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("f", "int i = 1; return i;");

        Assert.StartsWith(
            "CS1525 at 1:1: ",
            TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "f").Message,
            StringComparison.Ordinal);
    }

    // Long code needs more stack than a thread of the app can have.
    [Fact]
    public void Evaluate_ThousandsOfStatements_WorkOnASmallStack()
    {
        string statements = $"int sum = 0; {string.Concat(Enumerable.Repeat("sum += 1; ", 5000))}return sum;";
        string? result = null;

        Exception? exception = Workers.RunWithStack(
            256 * 1024,
            () => result = TestEvaluator.Evaluate(statements));

        Assert.Null(exception);
        Assert.Equal("5000", result);
    }

    // C# and the machine code both need a large stack for it. Without one for C#, the test fails. Without one for the
    // machine code, the test process ends with a stack overflow.
    [Fact]
    public void Evaluate_LongSum_WorksOnASmallStack()
    {
        string sum = string.Join(" + ", Enumerable.Repeat("one", 2000));
        string? result = null;

        Exception? exception = Workers.RunWithStack(
            256 * 1024,
            () => result = TestEvaluator.Evaluate(sum, TestEvaluator.WithJson("one", "1")));

        Assert.Null(exception);
        Assert.Equal("2000", result);
    }

    // Without the evaluator, whose marker a text with a } too many or too few would not end.
    private static string GetCompileError(string statements)
    {
        IExpressionLanguage language = new CSharpExpressionLanguage();

        return Assert
            .Throws<InvalidOperationException>(
                () => language.Evaluate(statements, TestShop.CreateContext(), TestContext.Current.CancellationToken))
            .Message;
    }
}

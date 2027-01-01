using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// An expression that is the body of a C# method with statements, which gives what it returns.
/// </summary>
public sealed class StatementTests
{
    private const string NoReturn = "CS0161: not all code paths return a value";

    private const string Task = "System.Threading.Tasks.Task";

    private static readonly TestCode _testCode = new TestCode()
        .WithFunctions("twice", "(JsonExpressionValue value) => value * 2")
        .WithFunctions("half", (decimal value) => value / 2)
        .WithLibraries("shop", typeof(ShopLibrary));

    [Theory]
    [InlineData("int i = 10; int j = 11; return i + j;", "21")]
    [InlineData("return 5;", "5")]
    [InlineData("return null;", "null")]
    [InlineData("{ return 1; }", "1")]
    [InlineData("var total = order.items.Sum(item => item.price * item.quantity); return total;", "24.70")]
    [InlineData("JsonExpressionValue first = order.items[0]; return twice(first.quantity);", "4")]
    [InlineData("decimal price = order.items[0].price; return half(price);", "5.05")]
    [InlineData("var quantity = order.items[1].quantity; return shop.twice(quantity);", "2")]
    [InlineData("if (order.items.Count() > 1) { return \"many\"; } return \"one\";", "\"many\"")]
    [InlineData(
        "if (order.items.Count() == 0) { return \"none\"; } "
        + "else if (customer.name == \"John Doe\") { return \"John Doe\"; } else { return \"other\"; }",
        "\"John Doe\"")]
    [InlineData(
        "decimal total = 0; foreach (JsonExpressionValue item in order.items) { total += item.price; } return total;",
        "14.60")]
    [InlineData("for (int index = 0; ; index++) { if (index * index > 50) { return index; } }", "8")]
    [InlineData("try { return int.Parse(\"x\"); } catch (FormatException) { return -1; }", "-1")]
    [InlineData(
        "using var text = new System.IO.StringWriter(); text.Write((string)customer.name); return text.ToString();",
        "\"John Doe\"")]
    [InlineData("int Factorial(int n) => n < 2 ? 1 : n * Factorial(n - 1); return Factorial(5);", "120")]
    [InlineData("switch ((string)customer.name) { case \"John Doe\": return 1; default: return 2; }", "1")]
    [InlineData(
        "var name = customer.name; return new { name, count = order.items.Count() };",
        """{"name":"John Doe","count":2}""")]
    public void Evaluate_Statements_GiveWhatTheyReturn(string statements, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(statements, _testCode, TestShop.CreateContext()));
    }

    [Fact]
    public void Evaluate_StatementsThatThrow_PassTheExceptionOnUnchanged()
    {
        FormatException exception = TestEvaluator.EvaluateExpectingFailure<FormatException>(
            "if (order.items.Count() > 1) { throw new FormatException(order.items[0].name); } return 1;",
            TestShop.CreateContext());

        Assert.Equal("pen", exception.Message);
        Assert.Null(exception.InnerException);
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
    [InlineData("${{ string end = \"}}\"; return end; }}", "\"}}\"")]
    [InlineData("${{ /* first */ int i = 1; return i;\n// last\n}}", "1")]
    [InlineData("${{\nreturn 1;\n// last\n}}", "1")]
    [InlineData("${{\nif (true)\n{\n    return 1;\n}\n\n/* last */\n}}", "1")]
    [InlineData("Total: ${{ int i = 1; return i + 1; }} items", "\"Total: 2 items\"")]
    [InlineData("${{ int i = 1; return i; }}${{ return 2; }}${{ 3 }}", "\"123\"")]
    public void EvaluateString_StatementsWithCommentsOrTextAround_GivesTheResult(string value, string expectedJson)
    {
        JsonNode? result = TestEvaluator.EvaluateString(value);

        Assert.Equal(expectedJson, result?.ToJsonString());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void EvaluateJson_StatementsOnSeveralLines_GivesTheResult(string lineBreak)
    {
        string json =
            """
            {
                "shipping": "${{
                    // Free over the limit.
                    decimal subtotal = order.items.Sum(item => item.price * item.quantity);

                    if (subtotal >= store.freeShippingOver)
                    {
                        return 0;
                    }

                    return store.shippingFee;
                }}"
            }
            """.ReplaceLineEndings(lineBreak);
        JsonExpressionEvaluator evaluator = new(new CSharpExpressionLanguage());

        JsonNode? result = evaluator.EvaluateJson(
            json,
            TestShop.CreateContext(),
            TestContext.Current.CancellationToken);

        Assert.Equal("""{"shipping":6.00}""", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_TheSameStatementsAgain_CompilesOnce()
    {
        const string statements = "int i = 10; int j = 11; return i + j + order.items.Count();";
        CSharpExpressionLanguage language = new();

        Assert.Equal("23", TestEvaluator.Evaluate(statements, language, TestShop.CreateContext()));
        Assert.Equal("23", TestEvaluator.Evaluate(statements, language, TestShop.CreateContext()));
        Assert.Equal(1, language.CompileCount);
    }

    [Theory]
    [InlineData("int i = 10 \n return i;", "CS1002 at 1:11: ; expected")]
    [InlineData("int i = 10;\nint j = ;\nreturn i;", "CS1525 at 2:9: Invalid expression term ';'")]
    [InlineData(
        "int i = 10;\n  int j = \"x\";\nreturn i;",
        "CS0029 at 2:11: Cannot implicitly convert type 'string' to 'int'")]
    [InlineData("int i = 10;\n\nreturn nope;", "CS0103 at 3:8: The name 'nope' does not exist in the current context")]
    [InlineData("int i = 1\n// done", "CS1002 at 1:10: ; expected")]
    [InlineData("return order.id", "CS1002 at 1:16: ; expected")]
    [InlineData("if (order.id > 1) { return 1;", "CS1513 at 1:30: } expected")]
    [InlineData("string text = \"a\nb\"; return text;", "CS1010 at 1:15: Newline in constant")]
    public void Evaluate_StatementsThatAreNotValidCSharp_GiveTheErrorWithItsPosition(string statements, string expected)
    {
        Assert.Equal(expected, GetCompileError(statements));
    }

    [Theory]
    [InlineData("order.id +", "CS1733 at 1:11: Expected expression")]
    [InlineData("order.id + 1 2", "CS1073 at 1:14: Unexpected token '2'")]
    [InlineData("", "CS1733 at 1:1: Expected expression")]
    [InlineData("// only a comment\n", "CS1733 at 1:1: Expected expression")]
    [InlineData(")\n// a comment", "CS1525 at 1:1: Invalid expression term ')'")]
    [InlineData("order.id )\n// a comment", "CS1073 at 1:10: Unexpected token ')'")]
    [InlineData("order.id + 1 }", "CS1073 at 1:14: Unexpected token '}'")]
    [InlineData("order.items\n  .Count() }\n// total\n// more", "CS1073 at 2:12: Unexpected token '}'")]
    public void Evaluate_ExpressionThatIsNotValidCSharp_KeepsTheErrorOfAnExpression(string expression, string expected)
    {
        IExpressionLanguage language = new CSharpExpressionLanguage();

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => language.Evaluate(expression, TestShop.CreateContext(), TestContext.Current.CancellationToken));

        Assert.Equal(expected, exception.Message);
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
    [InlineData("return 1 }", "CS1002 at 1:10: ; expected")]
    [InlineData("} return 1; {", "CS1525 at 1:1: Invalid expression term '}'")]
    public void Evaluate_StatementsThatEndTheGeneratedMethod_AreRefused(string statements, string expected)
    {
        Assert.Equal(expected, GetCompileError(statements));
    }

    [Theory]
    [InlineData("int i = 10; i++;", NoReturn)]
    [InlineData("if (order.items.Count() > 5) { return 1; }", NoReturn)]
    [InlineData("twice(2);", NoReturn)]
    [InlineData(";", NoReturn)]
    [InlineData("return;", "CS0126 at 1:1: An object of a type convertible to 'object' is required")]
    [InlineData(
        "int i = 1; return new List<int>().Clear();",
        "CS0029 at 1:19: Cannot implicitly convert type 'void' to 'object'")]
    [InlineData(
        "int i = \"x\"; return new List<int>().Clear();",
        "CS0029 at 1:9: Cannot implicitly convert type 'string' to 'int'")]
    [InlineData(
        "order.id + 1;",
        "CS0201 at 1:1: Only assignment, call, increment, decrement, await, and new object expressions can be used as "
        + "a statement")]
    public void Evaluate_StatementsThatGiveNoValue_SayWhatCSharpSays(string statements, string expected)
    {
        Assert.Equal(expected, GetCompileError(statements));
    }

    // The guards of an expression cover statements too.
    [Theory]
    [InlineData("yield return 1;", "1:1: The keyword 'yield' cannot be used here.")]
    [InlineData("int i = 1; if (i > 0) { yield break; } return i;", "1:25: The keyword 'yield' cannot be used here.")]
    [InlineData($"await {Task}.Delay(1); return 1;", "1:1: The keyword 'await' cannot be used here.")]
    [InlineData("return this;", "1:8: The keyword 'this' cannot be used here.")]
    [InlineData("string text = base.ToString(); return text;", "1:15: The keyword 'base' cannot be used here.")]
    [InlineData("int i = 1;\n#line 5\nreturn i;", "2:1: The preprocessor directive '#line 5' cannot be used here.")]
    [InlineData("int i = 1;\nreturn i;\n  #if A", "3:3: The preprocessor directive '#if A' cannot be used here.")]
    [InlineData("int ξx = 1; return ξx;", "1:5: The name 'ξx' cannot start with 'ξ'.")]
    public void Evaluate_StatementsThatWouldReachTheGeneratedCode_AreRefused(string statements, string expected)
    {
        Assert.Equal($"Error at {expected}", GetCompileError(statements));
    }

    // In its own function, the author's yield or await is about that function, as C# says.
    [Theory]
    [InlineData("IEnumerable<int> Numbers() { yield return 1; yield return 2; } return Numbers().Sum();", "3")]
    [InlineData($"async {Task}<int> Number() {{ await {Task}.Yield(); return 4; }} return Number().Result;", "4")]
    public void Evaluate_YieldOrAwaitInALocalFunction_Works(string statements, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(statements));
    }

    [Theory]
    [InlineData("int i = 10; i++;")]
    [InlineData("return;")]
    [InlineData("yield return 1;")]
    [InlineData("return 1; }")]
    [InlineData("return Missing();")]
    [InlineData("return ToString();")]
    [InlineData("order.items = null; return 1;")]
    [InlineData("int i = 1; return i")]
    [InlineData("goto missing; return 1;")]
    [InlineData("ref int i = ref order; return i;")]
    [InlineData("static int Number() => order; return Number();")]
    [InlineData("void Nothing() { } return Nothing();")]
    [InlineData("return 1; int i = \"x\";")]
    public void Evaluate_StatementsThatDoNotCompile_ShowNoGeneratedNameAndNoPositionOutsideTheText(string statements)
    {
        string message = GetCompileError(statements);

        Assert.Matches("^((CS[0-9]+|Error) at 1:([1-9]|[1-4][0-9]): |CS[0-9]+: )", message);
        Assert.DoesNotContain("ξ", message, StringComparison.Ordinal);
    }

    // A function is a lambda. Its body can have statements, but its text is not the body of a method.
    [Theory]
    [InlineData("int i = 1; return i;", "CS1525 at 1:1: Invalid expression term 'int'")]
    [InlineData("return 1;\n// a comment", "CS1525 at 1:1: Invalid expression term 'return'")]
    public void Build_FunctionTextWithStatementsAlone_IsRefused(string text, string expected)
    {
        TestCode testCode = new TestCode()
            .WithFunctions("f", text);

        Assert.Equal(expected, TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "f").Message);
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

    // Without the evaluator, whose marker a text with a } too many or too few would not end.
    private static string GetCompileError(string statements)
    {
        IExpressionLanguage language = _testCode.BuildLanguage();

        return Assert
            .Throws<InvalidOperationException>(
                () => language.Evaluate(statements, TestShop.CreateContext(), TestContext.Current.CancellationToken))
            .Message;
    }
}

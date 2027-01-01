using System.Globalization;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class FunctionTests
{
    private const string LineTotal =
        "(JsonExpressionValue item, decimal rate) => item.price * item.quantity * (1 + rate)";

    private const string UntypedValue =
        "The parameter 'value' needs a type, such as (JsonExpressionValue value) => value.";

    private const string NotALambda =
        "Error at 1:1: The text is not a C# lambda with its parameters in parentheses, such as (decimal value) => "
        + "value * 2.";

    private const string NoTypeName =
        "Error at 1:1: The function returns a type without a name, such as an anonymous type, which only the function "
        + "itself can use. Write object before the parameters, as in object (JsonExpressionValue order) => new { "
        + "order.id }. If the expression reads the properties, return a tuple or a class instead.";

    private static readonly CSharpExpressionLanguage _withNamesUsedTwice = new TestCode()
        .WithLibraries("money", typeof(Money))
        .WithFunctions("twice", "(int x) => x * 2")
        .WithFunctions("Money", "() => 7")
        .WithFunctions("Math", "() => 7")
        .BuildLanguage();

    // A function that gives nothing can be called by another function, so it is not refused. An expression must give a
    // value, whatever it calls.
    [Theory]
    [InlineData("noReturn(2)")]
    [InlineData("act(2)")]
    [InlineData("System.GC.KeepAlive(1)")]
    public void Evaluate_ExpressionThatGivesNoValue_GivesTheErrorOfCSharp(string expression)
    {
        TestCode testCode = new TestCode()
            .WithFunctions("noReturn", "(decimal value) =>\n{\n    decimal twice = value * 2;\n}")
            .WithFunctions("act", (int value) => GC.KeepAlive(value))
            .WithFunctions("viaOther", "(int value) => { noReturn(value); act(value); return value; }");

        Assert.Equal("2", TestEvaluator.Evaluate("viaOther(2)", testCode));
        Assert.Equal(
            "CS0029 at 1:1: Cannot implicitly convert type 'void' to 'object'",
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, testCode).Message);
    }

    // What the message about an anonymous type advises.
    [Theory]
    [InlineData("object (JsonExpressionValue order) => new { order.id }", "f(order)", """{"id":"A-1001"}""")]
    [InlineData("(JsonExpressionValue order) => (order.id, order.items)", "f(order).id", "\"A-1001\"")]
    [InlineData("(JsonExpressionValue order) => new holder { Value = order.id }", "f(order).Value", "\"A-1001\"")]
    public void Evaluate_FunctionReturnsPropertiesAsAdvised_Works(string text, string expression, string expected)
    {
        ExpressionContext expressionContext = TestEvaluator.WithJson(
            "order",
            """
            {
                "id": "A-1001",
                "items": []
            }
            """);
        TestCode testCode = new TestCode()
            .WithLibraries("holder", typeof(ResultSerializerTests.Holder))
            .WithFunctions("f", text);

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode, expressionContext));
    }

    [Theory]
    [InlineData("lineTotal(order.items[0], 0.15m)", "23.2300")]
    [InlineData("order.items.Sum(i => lineTotal(i, 0.15m))", "28.4050")]
    [InlineData("lineTotal(rate: 0, item: order.items[1])", "4.50")]
    public void Evaluate_FunctionOfDataAndNumber_GivesItsResult(string expression, string expected)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        TestCode testCode = new TestCode()
            .WithFunctions("lineTotal", LineTotal);

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode, expressionContext));
    }

    [Theory]
    [InlineData("() => 42", "f()", "42")]
    [InlineData("(int x) => { int twice = x * 2; return twice; }", "f(21)", "42")]
    [InlineData("(int x, int by = 2) => x * by", "f(21) + f(2, 3)", "48")]
    [InlineData("long (int x) => x", "f(int.MaxValue) + 1", "2147483648")]
    [InlineData("static (int x) => x", "f(1)", "1")]
    [InlineData("(params int[] numbers) => numbers.Sum()", "f(1, 2, 3)", "6")]
    [InlineData("(int _) => _ + 1", "f(2)", "3")]
    [InlineData("(string @class) => @class + \"!\"", "f(\"a\")", "\"a!\"")]
    [InlineData("(JsonExpressionValue value) => value.name.ToString().ToUpper()", "f(customer)", "\"JOHN DOE\"")]
    [InlineData("(JsonExpressionValue value) => value", "f(customer).name", "\"John Doe\"")]
    [InlineData("(int x) => x > 0 ? x : (int?)null", "f(0) ?? 5", "5")]
    [InlineData("(string x) => x == \"\" ? default(DateTime?) : DateTime.Parse(x)", "f(\"2026-01-02\")?.Year", "2026")]
    [InlineData("(JsonExpressionValue i) => (i.name, half: i.price / 2)", "f(order.items[0]).half", "5.05")]
    [InlineData("(int x) => new Dictionary<string, List<(int number, string? text)>> { [\"a\"] = [(x, null)] }",
        "f(3)[\"a\"][0].number",
        "3")]
    [InlineData("(int x) => new[] { new[] { x } }", "f(3)", "[[3]]")]
    [InlineData("(int x) => (Func<int, int>)(y => x + y)", "f(1)(2)", "3")]
    [InlineData("async (int x) => { await System.Threading.Tasks.Task.Yield(); return x; }", "f(3).Result", "3")]
    [InlineData("(string x) => x.ToString() + x.Equals(\"a\") + object.Equals(x, \"a\")", "f(\"a\")", "\"aTrueTrue\"")]
    [InlineData("// Doubles\n(int x) => x * 2 // a number", "f(21)", "42")]
    public void Evaluate_FunctionText_IsCallableByItsName(string text, string expression, string expected)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        TestCode testCode = new TestCode()
            .WithFunctions("f", text);

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode, expressionContext));
    }

    [Theory]
    [InlineData("itemName")]
    [InlineData("Convert")]
    [InlineData("System")]
    public void Evaluate_FunctionPassedToAMethod_IsUsed(string name)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        TestCode testCode = WithFunctions(name, "(JsonExpressionValue item) => item.name");

        Assert.Equal(
            """["pen","notebook"]""",
            TestEvaluator.Evaluate($"order.items.Select({name})", testCode, expressionContext));
    }

    [Theory]
    [InlineData("event", "@event()")]
    [InlineData("var", "@var()")]
    [InlineData("nameof", "nameof()")]
    [InlineData("_", "_()")]
    [InlineData("JsonExpressionValue", "JsonExpressionValue()")]
    [InlineData("System", "System()")]
    [InlineData("JsonExpressions", "JsonExpressions()")]
    [InlineData("Math", "Math()")]
    [InlineData("get_f", "get_f()")]
    public void Evaluate_FunctionNamedLikeSomethingInCSharp_IsCalled(string name, string expression)
    {
        Assert.Equal("1", TestEvaluator.Evaluate(expression, WithFunctions(name, "() => 1")));
    }

    [Fact]
    public void Evaluate_FunctionsCallOthersInDepth_InferEveryReturnType()
    {
        TestCode testCode = WithFunctions("a", "(int x) => new[] { x }.Select(c).ToList()")
            .WithFunctions("b", "(int x) => x + 0.5m")
            .WithFunctions("c", "(int x) => (b(x), d(x).ToString())")
            .WithFunctions("d", "string (int x) => x > 0 ? d(x - 1) : $\"{b(x)}\"");

        Assert.Equal("\"2.5 0.5\"", TestEvaluator.Evaluate("$\"{a(2)[0].Item1} {a(2)[0].Item2}\"", testCode));
    }

    // A name that is not the function does not make it one that calls itself.
    [Theory]
    [InlineData("(int f) => f + 1")]
    [InlineData("(int x) => { int f = x; return f + 1; }")]
    [InlineData("(int x) => new { f = x }.f + 1")]
    [InlineData("(int x) => new[] { x }.Select(f => f + 1).First()")]
    [InlineData("(int x) => (from f in new[] { x } select f + 1).First()")]
    [InlineData("(int x) => { int f(int y) => y + 1; return f(x); }")]
    [InlineData("(int x) => x is var f ? f + 1 : 0")]
    [InlineData("(int x) => (f: x, 1).f + 1")]
    public void Evaluate_FunctionUsesItsNameForSomethingElse_NeedsNoReturnType(string text)
    {
        Assert.Equal("3", TestEvaluator.Evaluate("f(2)", WithFunctions("f", text)));
    }

    [Theory]
    [InlineData("(int x) => g(x) + new[] { x }.Select(g => g).First()")]
    [InlineData("(int x) => { int y = new[] { x }.Select(g => g).First(); return y + g(x); }")]
    public void Evaluate_NameIsAParameterAndAFunction_TheCallIsFound(string text)
    {
        TestCode testCode = WithFunctions("f", text)
            .WithFunctions("g", "(int x) => x * 10");

        Assert.Equal("22", TestEvaluator.Evaluate("f(2)", testCode));
    }

    // When functions call each other, the return type of one of them is enough.
    [Theory]
    [InlineData("int (int n) => n < 2 ? 1 : n * f(n - 1)", "24")]
    [InlineData("int (int n) => n == 0 ? 0 : g(n - 1) + 1", "4")]
    public void Evaluate_RecursionWithReturnType_Works(string text, string expected)
    {
        TestCode testCode = WithFunctions("f", text)
            .WithFunctions("g", "(int n) => n == 0 ? 0 : f(n - 1) + 1");

        Assert.Equal(expected, TestEvaluator.Evaluate("f(4)", testCode));
    }

    [Theory]
    [InlineData("(int n) => n < 2 ? 1 : n * f(n - 1)", "f")]
    [InlineData("(int n) => n == 0 ? 0 : new[] { n - 1 }.Select(g).First()", "f, g")]
    public void Build_RecursionWithoutReturnType_SaysToWriteItAndNamesOnlyThoseFunctions(
        string text,
        string expectedNames)
    {
        TestCode testCode = WithFunctions("a", "(int n) => f(n)")
            .WithFunctions("f", text)
            .WithFunctions("g", "(int n) => n == 0 ? 0 : f(n - 1) + 1");

        Exception cause = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "f");

        Assert.Equal(
            "Error at 1:1: C# cannot find the return type of functions that call themselves or each other: "
            + $"{expectedNames}. Write the type before the parameters, such as int (int n) => n.",
            Assert.IsType<InvalidOperationException>(cause).Message);
    }

    [Theory]
    [InlineData("() => order.items", "CS0103 at 1:7: The name 'order' does not exist in the current context")]
    [InlineData("(int x) =>\n  x + nope", "CS0103 at 2:7: The name 'nope' does not exist in the current context")]
    [InlineData("(int x) => x;", "CS1073 at 1:13: Unexpected token ';'")]
    [InlineData("(int x) => {", "CS1513 at 1:13: } expected")]
    [InlineData("(int x) => x) + (1", "CS1073 at 1:13: Unexpected token ')'")]
    [InlineData("#line 5\n() => 1", "Error at 1:1: The preprocessor directive '#line 5' cannot be used here.")]
    [InlineData("(int ξx) => 1", "Error at 1:6: The name 'ξx' cannot start with 'ξ'.")]
    [InlineData("() => this", "Error at 1:7: The keyword 'this' cannot be used here.")]
    [InlineData("() => ToString()", "CS0103 at 1:7: The name 'ToString' does not exist in the current context")]
    [InlineData("(int x) => Equals(x, 1)", "CS0103 at 1:12: The name 'Equals' does not exist in the current context")]
    [InlineData(
        "() => throw new FormatException()",
        "CS8917 at 1:4: The delegate type could not be inferred.")]
    [InlineData(
        "(Nope x) => 1",
        "CS0246 at 1:2: The type or namespace name 'Nope' could not be found (are you missing a using directive or an "
        + "assembly reference?)")]
    [InlineData("value => value * 2", "Error at 1:1: " + UntypedValue)]
    [InlineData("(value) => value * 2", "Error at 1:2: " + UntypedValue)]
    [InlineData("int (value) => value * 2", "Error at 1:6: " + UntypedValue)]
    [InlineData("42", NotALambda)]
    [InlineData("Math.Abs", NotALambda)]
    [InlineData("delegate (int x) { return x; }", NotALambda)]
    [InlineData("function (value) { return value * 2; }", "CS1073 at 1:18: Unexpected token '{'")]
    [InlineData("(int x) => new { x }", NoTypeName)]
    [InlineData("(JsonExpressionValue o) => o.items.Select(i => new { i.name })", NoTypeName)]
    [InlineData("(int x) => new[] { new { x } }", NoTypeName)]
    [InlineData("(int x) => (int y, int z = 2) => x + y + z", NoTypeName)]
    [InlineData("(int x) => (x, new { x })", NoTypeName)]
    [InlineData("(int x) => new[] { new { x } }.ToList().GetEnumerator()", NoTypeName)]
    public void Build_FunctionTextFails_ThrowsNamingTheFunction(string text, string expected)
    {
        Exception cause = TestEvaluator.BuildExpectingRefused(
            WithFunctions("double", text),
            SharedFacts.FunctionKind,
            "double");

        Assert.Equal(expected, Assert.IsType<InvalidOperationException>(cause).Message);
    }

    // C# finds this one only when it writes the assembly, which has no positions of the text.
    [Fact]
    public void Build_FunctionFailsWhenItIsWritten_NamesIt()
    {
        const string text =
            "async (int x) => { Span<int> s = stackalloc int[1]; await System.Threading.Tasks.Task.Yield(); return s[0]; }";
        TestCode testCode = WithFunctions("f", text)
            .WithFunctions("good", "() => 1");

        Assert.StartsWith(
            "CS4007: ",
            TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "f").Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("(int x) => twice(1, 2)")]
    [InlineData("(int x) => twice()")]
    [InlineData("(int x) => twice(\"a\")")]
    [InlineData("(int x) => { twice = null; return 1; }")]
    [InlineData("(int x) => new twice()")]
    [InlineData("(int x) => new[] { \"a\" }.Select<string, int>(twice)")]
    [InlineData("(JsonExpressionValue o) => o.items = null")]
    [InlineData("(JsonExpressionValue o) => o.items.Nope(i => twice(i))")]
    [InlineData("int (int x) => \"a\"")]
    [InlineData("int (int x) => { }")]
    [InlineData("int (int x) => y => x")]
    [InlineData("(int x, int x) => x")]
    [InlineData("(int x = nope) => x")]
    [InlineData("(int x) => { yield return x; }")]
    [InlineData("static (int x) => twice(x)")]
    [InlineData("(int x) => new[] { x }.Select(static y => twice(y)).First()")]
    public void Build_FunctionNotValidCSharp_ShowsNoGeneratedName(string text)
    {
        TestCode testCode = WithFunctions("f", text)
            .WithFunctions("twice", "(int x) => x * 2");

        string message = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "f").Message;

        Assert.Matches("^CS[0-9]+ at 1:[0-9]+: ", message);
        Assert.DoesNotContain("ξ", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("lineTotal()")]
    [InlineData("lineTotal(1, 2, 3)")]
    [InlineData("lineTotal(\"a\", \"b\")")]
    [InlineData("lineTotal.Foo")]
    [InlineData("lineTotal = null")]
    [InlineData("new lineTotal()")]
    [InlineData("new[] { 1 }.Select(lineTotal)")]
    public void Evaluate_FunctionUsedWrongly_ShowsNoGeneratedName(string expression)
    {
        TestCode testCode = WithFunctions("lineTotal", LineTotal);

        string message = TestEvaluator
            .EvaluateExpectingFailure<InvalidOperationException>(expression, testCode)
            .Message;

        Assert.Matches("^CS[0-9]+ at 1:[0-9]+: ", message);
        Assert.DoesNotContain("ξ", message, StringComparison.Ordinal);
    }

    // The one that is called has the fault, whichever C# reads first.
    [Theory]
    [InlineData("a", "b", "(Nope x) => 1")]
    [InlineData("b", "a", "(Nope x) => 1")]
    [InlineData("a", "b", "Nope (int x) => null")]
    [InlineData("a", "b", "int (int x) => nope")]
    public void Build_CalledFunctionFails_NamesThatOne(string caller, string called, string text)
    {
        TestCode testCode = WithFunctions(caller, $"(int x) => {called}(x)")
            .WithFunctions(called, text);

        TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, called);
    }

    [Theory]
    [MemberData(nameof(ReservedNames.All), MemberType = typeof(ReservedNames))]
    public void Build_ReservedFunctionName_ThrowsNamingTheFunction(string name)
    {
        TestCode testCode = WithFunctions(name, "() => 1");

        Assert.Equal(
            $"The name '{name}' is reserved in C#.",
            TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, name).Message);
    }

    [Theory]
    [MemberData(nameof(ReservedNames.All), MemberType = typeof(ReservedNames))]
    public void Evaluate_ReservedNameWithNothingBeforeIt_DoesNotExist(string name)
    {
        string[] expressions = [name, $"{name}()", $"{name}(order, 1)", $"new[] {{ 1 }}.Select(i => {name}(i, 1))"];

        Assert.All(expressions, expression =>
        {
            string message = TestEvaluator
                .EvaluateExpectingFailure<InvalidOperationException>(expression, TestShop.CreateContext())
                .Message;

            Assert.Equal(
                $"CS0103 at 1:{expression.IndexOf(name, StringComparison.Ordinal) + 1}: "
                + $"The name '{name}' does not exist in the current context",
                message);
        });
    }

    [Theory]
    [InlineData("customer.name.ToString()", "\"John Doe\"")]
    [InlineData("customer.name.Equals(\"John Doe\")", "true")]
    [InlineData("object.Equals(1, 1)", "true")]
    [InlineData("customer?.name?.ToString()", "\"John Doe\"")]
    [InlineData("new { Equals = 1 }", """{"Equals":1}""")]
    [InlineData("new[] { 1 }.Select(ToString => ToString + 1)", "[2]")]
    [InlineData("((Func<int>)(() => { int Equals(int x) => x; return Equals(3); }))()", "3")]
    public void Evaluate_ReservedNameOfSomethingElse_Works(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, TestShop.CreateContext()));
    }

    [Fact]
    public void Evaluate_LambdaParameterNamedLikeAFunction_IsTheParameter()
    {
        TestCode testCode = WithFunctions("item", "(int x) => x * 10");

        Assert.Equal("[2]", TestEvaluator.Evaluate("new[] { 1 }.Select(item => item + 1)", testCode));
        Assert.Equal("[11]", TestEvaluator.Evaluate("new[] { 1 }.Select(x => item(x) + 1)", testCode));
    }

    // A function is a member of the generated class, and each of these comes before it or apart from it.
    [Theory]
    [InlineData("order.twice + twice(1)", "11")]
    [InlineData("((Func<int>)(() => { int twice = 5; return twice + 1; }))()", "6")]
    [InlineData("from twice in new[] { 1, 2 } select twice + 1", "[2,3]")]
    [InlineData("from number in new[] { 1, 2 } let twice = number select twice", "[1,2]")]
    [InlineData("from number in new[] { 1, 2 } select twice(number)", "[2,4]")]
    [InlineData("new { twice = 1 }.twice + twice(1)", "3")]
    [InlineData("1 is int twice ? twice : 0", "1")]
    [InlineData("nameof(twice)", "\"twice\"")]
    [InlineData("((Func<int, int>)twice)(2)", "4")]
    [InlineData("Money() + money.Round(1m) + new money(4).Amount", "12")]
    [InlineData("System.Math.Abs(-1) + Math()", "8")]
    public void Evaluate_NameOfAFunctionUsedForSomethingElseToo_EachUseIsRight(string expression, string expected)
    {
        ExpressionContext expressionContext = TestEvaluator.WithJson(
            "order",
            """
            {
                "twice": 9
            }
            """);

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, _withNamesUsedTwice, expressionContext));
    }

    // A name that is also a method of LINQ or of JsonExpressionValue reads the property, as in an expression.
    [Theory]
    [InlineData("order.Count", "null")]
    [InlineData("order.items.Count()", "2")]
    [InlineData("order.Count ?? order.items.Count()", "2")]
    [InlineData("order.First", "null")]
    [InlineData("order.items.First().name", "\"pen\"")]
    [InlineData("order.items[0].Select", "null")]
    [InlineData("order.items[0].To", "null")]
    [InlineData("order.items[0].quantity.To<int>()", "2")]
    public void Evaluate_NameOfAMethodReadAsAProperty_GivesTheSameInAnExpressionAndAFunction(
        string expression,
        string expected)
    {
        TestCode testCode = WithFunctions("viaFunction", $"object (JsonExpressionValue order) => {expression}");
        ExpressionContext expressionContext = TestShop.CreateContext();

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode, expressionContext));
        Assert.Equal(expected, TestEvaluator.Evaluate("viaFunction(order)", testCode, expressionContext));
    }

    [Fact]
    public void Evaluate_CalledFunctionThrows_PassesTheExceptionOnUnchanged()
    {
        FormatException exception = TestEvaluator.EvaluateExpectingFailure<FormatException>(
            "fail()",
            WithFunctions("fail", "int () => throw new FormatException(\"Out of range.\")"));

        Assert.Equal("Out of range.", exception.Message);
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public void Evaluate_FunctionOnThreadWithAnotherCulture_IsInvariant()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            TestCode testCode = WithFunctions("text", "(double x) => $\"{x}\"");

            Assert.Equal("\"1.5\"", TestEvaluator.Evaluate("text(1.5)", testCode));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Evaluate_TokenCancelledInsideAFunction_ThrowsOperationCanceledException()
    {
        using CancellationTokenSource cancellationTokenSource = new();
        AppContext.SetData("FunctionTests.Source", cancellationTokenSource);
        TestCode testCode = WithFunctions(
            "cancel",
            """
            () =>
            {
                ((System.Threading.CancellationTokenSource)AppContext.GetData("FunctionTests.Source")).Cancel();
                return 1;
            }
            """);

        IExpressionLanguage language = testCode.BuildLanguage();

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(
            () => language.Evaluate("cancel()", new ExpressionContext(), cancellationTokenSource.Token));

        Assert.Equal(cancellationTokenSource.Token, exception.CancellationToken);
    }

    [Fact]
    public void Evaluate_LanguagesWithAnotherTextForOneName_EachGivesItsOwnResult()
    {
        Assert.Equal("1", TestEvaluator.Evaluate("f()", WithFunctions("f", "() => 1")));
        Assert.Equal("2", TestEvaluator.Evaluate("f()", WithFunctions("f", "() => 2")));
    }

    private static TestCode WithFunctions(string name, string text)
    {
        return new TestCode()
            .WithFunctions(name, text);
    }
}

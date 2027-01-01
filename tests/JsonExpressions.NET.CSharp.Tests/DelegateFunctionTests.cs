using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// Functions that are .NET delegates.
/// </summary>
public sealed class DelegateFunctionTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Evaluate_Lambda_IsCalled()
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        TestCode testCode = WithRoundMoney(new TestCode());

        Assert.Equal("10.13", TestEvaluator.Evaluate("roundMoney(10.126m)", testCode, expressionContext));
        Assert.Equal(
            "14.60",
            TestEvaluator.Evaluate("order.items.Sum(item => roundMoney(item.price))", testCode, expressionContext));
    }

    [Fact]
    public void Evaluate_MethodGroup_IsCalled()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("half", Half)
            .WithFunctions("abs", (Func<decimal, decimal>)Math.Abs);

        Assert.Equal("1.25", TestEvaluator.Evaluate("half(abs(-2.5m))", testCode));

        static decimal Half(decimal value)
        {
            return value / 2;
        }
    }

    [Fact]
    public void Evaluate_Closure_ReadsWhatItCaptured()
    {
        decimal rate = 0.15m;
        TestCode testCode = new TestCode()
            .WithFunctions(
                "addTax",
                (decimal value) => value * (1 + rate));

        Assert.Equal("115.00", TestEvaluator.Evaluate("addTax(100)", testCode));

        rate = 0.5m;

        Assert.Equal("150.0", TestEvaluator.Evaluate("addTax(100)", testCode));
    }

    [Fact]
    public void Evaluate_FuncVariable_IsCalled()
    {
        Func<string, int, string> repeat = (text, count) => string.Concat(Enumerable.Repeat(text, count));
        TestCode testCode = new TestCode()
            .WithFunctions("repeat", repeat);

        Assert.Equal("\"ababab\"", TestEvaluator.Evaluate("repeat(\"ab\", 3)", testCode));
    }

    [Theory]
    [InlineData("rate(1.266m)", "1.27")]
    [InlineData("rate(1.26m, 1, 7, 8)", "3.3")]
    [InlineData("rate(digits: 0, amount: 1.266m)", "1")]
    [InlineData("order.items.Select(item => rate(item.price, 0))", "[10,4]")]
    public void Evaluate_PublicDelegateWithDefaultValueAndParams_HasThem(string expression, string expected)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        TestCode testCode = new TestCode()
            .WithFunctions(
                "rate",
                new Rate((amount, digits, extra) => Math.Round(amount, digits) + extra.Length));

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode, expressionContext));
    }

    [Theory]
    [InlineData("parse(\"42\", out int number) ? number : -1", "42")]
    [InlineData("parse(\"x\", out int number) ? number : -1", "-1")]
    public void Evaluate_PublicDelegateWithOut_GivesTheValue(string expression, string expected)
    {
        TestCode testCode = new TestCode()
            .WithFunctions("parse", new TryParse(int.TryParse));

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode));
    }

    [Theory]
    [InlineData("System.Threading.Tasks.Task.Run(() => roundMoney(1.005m)).Result", "1.01")]
    [InlineData(
        "((Func<decimal>)(() => { decimal result = 0; System.Threading.Thread thread = new(() => result = "
        + "roundMoney(1.005m)); thread.Start(); thread.Join(); return result; }))()",
        "1.01")]
    [InlineData("twice(1.005m)", "2.02")]
    [InlineData("new[] { 1.005m }.Select(roundMoney)", "[1.01]")]
    public void Evaluate_DelegateCalledLaterOrOnAnotherThread_IsTheOneOfTheLanguage(string expression, string expected)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        TestCode testCode = WithRoundMoney(new TestCode())
            .WithFunctions("twice", "(decimal value) => roundMoney(value) * 2");

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode, expressionContext));
    }

    [Fact]
    public void Evaluate_DelegateThatCapturedAnObject_KeepsBothForAsLongAsTheLanguageLives()
    {
        List<WeakReference> references = EvaluateAndCountWhileTheLanguageLives();

        Assert.Equal(0, GarbageCollection.CountAlive(references));

        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<WeakReference> EvaluateAndCountWhileTheLanguageLives()
        {
            (CSharpExpressionLanguage language, List<WeakReference> references) = EvaluateWithCapturedObject();

            Assert.Equal(2, GarbageCollection.CountAlive(references));
            GC.KeepAlive(language);

            return references;
        }
    }

    [Fact]
    public void Evaluate_NestedGenericArrayNullableAndTupleTypes_AreWrittenRight()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("make", () =>
                new Box<int>.Inner<string>
                {
                    First = 1,
                    Second = "a",
                })
            .WithFunctions("read", (Box<int>.Inner<string> inner) => $"{inner.First}{inner.Second}")
            .WithFunctions("boxes", (Box<Box<int>[]>? box) => box?.Value?.Length)
            .WithFunctions(
                "sum",
                (Dictionary<string, List<int[]>> map) => map.Values.Sum(list => list.Sum(numbers => numbers.Sum())))
            .WithFunctions("half", (int? value) => value / 2)
            .WithFunctions("grid", ((int Number, string Text) pair) => new[,] { { pair.Number, pair.Text.Length } })
            .WithFunctions("swap", ((int Number, string Text) pair) => (pair.Text, pair.Number));

        Assert.Equal("\"1a\"", TestEvaluator.Evaluate("read(make())", testCode));
        Assert.Equal("null", TestEvaluator.Evaluate("boxes(null)", testCode));
        Assert.Equal(
            "3",
            TestEvaluator.Evaluate(
                "sum(new Dictionary<string, List<int[]>> { [\"a\"] = [new[] { 1, 2 }] })",
                testCode));
        Assert.Equal("4", TestEvaluator.Evaluate("half(null) ?? half(8)", testCode));
        Assert.Equal("8", TestEvaluator.Evaluate("grid((7, \"x\"))[0, 0] + grid((7, \"x\"))[0, 1]", testCode));

        // The names of a tuple's parts are not part of the delegate's type.
        Assert.Equal("1", TestEvaluator.Evaluate("swap((1, \"a\")).Item2", testCode));
    }

    [Theory]
    [InlineData("roundMoney(order.total)", "10.13")]
    [InlineData("up(order.name)", "\"JOHN DOE\"")]
    [InlineData("not(order.paid)", "false")]
    [InlineData("addOne((int)order.count)", "4")]
    [InlineData("halve((double)order.total)", "5.063")]
    public void Evaluate_VariableAsArgument_ConvertsToDecimalTextAndBoolean(string expression, string expected)
    {
        Assert.Equal(
            expected,
            TestEvaluator.Evaluate(expression, CreateConversionCode(), CreateConversionContext()));
    }

    [Theory]
    [InlineData("addOne(order.count)", "'int'")]
    [InlineData("halve(order.total)", "'double'")]
    public void Evaluate_VariableAsIntegerOrDoubleArgument_NeedsACast(string expression, string type)
    {
        InvalidOperationException exception = TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(
            expression,
            CreateConversionCode(),
            CreateConversionContext());

        Assert.StartsWith("CS1503 at 1:", exception.Message, StringComparison.Ordinal);
        Assert.EndsWith(
            $"cannot convert from 'JsonExpressions.NET.CSharp.JsonExpressionValue' to {type}",
            exception.Message);
    }

    // The delegate of one language runs the same expression in the other, inside its own run.
    [Fact]
    public void Evaluate_TwoLanguagesWithOneFunctionName_EachCallsItsOwnDelegate()
    {
        const string value = "${{ label(\"x\") + label(\"x\") }}";
        TestCode inner = new TestCode()
            .WithFunctions("label", (string text) => text.ToUpperInvariant());
        JsonExpressionEvaluator innerEvaluator = new(inner.BuildLanguage());
        TestCode outer = new TestCode()
            .WithFunctions(
                "label",
                (string text) =>
                    innerEvaluator.EvaluateString(value, new ExpressionContext(), TestToken)!.GetValue<string>() + "!");
        JsonExpressionEvaluator outerEvaluator = new(outer.BuildLanguage());

        Assert.Equal(
            "XX!XX!",
            outerEvaluator.EvaluateString(value, new ExpressionContext(), TestToken)!.GetValue<string>());
    }

    [Fact]
    public void Evaluate_DelegateThrows_PassesTheExceptionOnUnchanged()
    {
        FormatException thrown = new("Out of range.");
        TestCode testCode = new TestCode()
            .WithFunctions("fail", int () => throw thrown);
        IExpressionLanguage language = testCode.BuildLanguage();

        Assert.Same(thrown, TestEvaluator.EvaluateExpectingFailure<FormatException>("fail()", testCode));
        Assert.Same(
            thrown,
            Assert.Throws<FormatException>(() => language.Evaluate("fail()", new ExpressionContext(), TestToken)));
    }

    [Fact]
    public void Evaluate_DelegateOnThreadWithAnotherCulture_IsInvariantAndThenRestored()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo german = CultureInfo.GetCultureInfo("de-DE");
        CultureInfo.CurrentCulture = german;
        try
        {
            TestCode testCode = new TestCode()
                .WithFunctions(
                    "text",
                    (decimal value) => $"{CultureInfo.CurrentCulture.Name}|{value}");

            Assert.Equal("\"|1.5\"", TestEvaluator.Evaluate("text(1.5m)", testCode));
            Assert.Same(german, CultureInfo.CurrentCulture);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // As a function made from text does.
    [Fact]
    public void Evaluate_DelegateWithoutResultOrWithATask_BehavesAsTextDoes()
    {
        int calls = 0;
        TestCode testCode = new TestCode()
            .WithFunctions("log", () => { calls++; })
            .WithFunctions("load", () => Task.FromResult(3));
        TestCode text = new TestCode()
            .WithFunctions("log", "() => { }")
            .WithFunctions("load", "() => System.Threading.Tasks.Task.FromResult(3)");

        Assert.Equal("1", TestEvaluator.Evaluate("((Func<int>)(() => { log(); return 1; }))()", testCode));
        Assert.Equal(1, calls);
        Assert.Equal("3", TestEvaluator.Evaluate("load().Result", testCode));
        Assert.All(
            ["log()", "load()"],
            expression => Assert.Equal(
                TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, text).Message,
                TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, testCode).Message));
    }

    [Theory]
    [InlineData("roundMoney(1, 2)", "CS1593 at 1:1: Delegate 'Func<decimal, decimal>' does not take 2 arguments")]
    [InlineData("roundMoney(\"a\")", "CS1503 at 1:12: Argument 1: cannot convert from 'string' to 'decimal'")]
    [InlineData(
        "roundMoney = null",
        "CS0191 at 1:1: A readonly field cannot be assigned to (except in a constructor or init-only setter of the "
        + "type in which the field is defined or a variable initializer)")]
    [InlineData("local(1)", "CS1593 at 1:1: Delegate 'Func<IPAddress>' does not take 1 arguments")]
    [InlineData(
        "text(1)",
        "CS1503 at 1:6: Argument 1: cannot convert from 'int' to 'System.Net.IPAddress'")]
    [InlineData("twice(\"a\")", "CS1503 at 1:7: Argument 1: cannot convert from 'string' to 'decimal'")]
    public void Evaluate_DelegateUsedWrongly_ShowsNoGeneratedName(string expression, string expected)
    {
        TestCode testCode = WithAddresses(WithRoundMoney(new TestCode()))
            .WithFunctions("twice", "(decimal value) => roundMoney(value) * 2");

        Assert.Equal(
            expected,
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, testCode).Message);
    }

    [Fact]
    public void Build_TextFunctionUsesADelegateWrongly_NamesTheTextFunction()
    {
        TestCode testCode = WithRoundMoney(new TestCode())
            .WithFunctions("twice", "(string value) => roundMoney(value) * 2");

        Assert.Equal(
            "CS1503 at 1:30: Argument 1: cannot convert from 'string' to 'decimal'",
            TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "twice").Message);
    }

    // The assembly of the type has only an extern alias, so an expression cannot name the type.
    [Fact]
    public void Evaluate_TypeOfADelegateFromAnAssemblyWithoutALibrary_CanBeUsedButNotNamed()
    {
        TestCode testCode = WithAddresses(new TestCode());

        Assert.Equal("\"127.0.0.1\"", TestEvaluator.Evaluate("text(local())", testCode));
        Assert.Equal("\"InterNetwork\"", TestEvaluator.Evaluate("local().AddressFamily.ToString()", testCode));
        Assert.Contains(
            "'IPAddress'",
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(
                "System.Net.IPAddress.Loopback",
                testCode).Message,
            StringComparison.Ordinal);
    }

    // A library gives its class alone, so its assembly does not help either.
    [Fact]
    public void Evaluate_TypeOfADelegate_CanBeNamedOnlyWhenItsAssemblyIsAReference()
    {
        const string expression = "price(new JsonExpressions.NET.CSharp.Tests.LineItem(\"pen\", 2.5m, 2))";
        TestCode testCode = new TestCode()
            .WithFunctions("price", (LineItem item) => item.Price * item.Quantity)
            .WithLibraries("money", typeof(Money));

        Assert.StartsWith(
            "CS0234 at 1:38: ",
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, testCode).Message,
            StringComparison.Ordinal);
        Assert.Equal(
            "5.0",
            TestEvaluator.Evaluate(
                expression,
                testCode
                    .WithReferences(typeof(LineItem).Assembly)));
    }

    [Theory]
    [InlineData("new[] { 1m }.Select(static value => roundMoney(value))", "CS8821 at 1:37: ")]
    [InlineData("new[] { 1m }.Select(static value => twice(value))", "CS8821 at 1:37: ")]
    public void Evaluate_StaticLambdaCallsAFunction_DoesNotCompile(string expression, string expected)
    {
        TestCode testCode = WithRoundMoney(new TestCode())
            .WithFunctions("twice", "(decimal value) => value * 2");

        Assert.StartsWith(
            expected,
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, testCode).Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("event", "@event()")]
    [InlineData("var", "@var()")]
    [InlineData("nameof", "nameof()")]
    [InlineData("_", "_()")]
    [InlineData("System", "System()")]
    [InlineData("get_f", "get_f()")]
    public void Evaluate_DelegateNamedLikeSomethingInCSharp_IsCalled(string name, string expression)
    {
        Assert.Equal(
            "1",
            TestEvaluator.Evaluate(
                expression,
                new TestCode()
                    .WithFunctions(name, () => 1)));
    }

    private static TestCode WithRoundMoney(TestCode testCode)
    {
        return testCode
            .WithFunctions(
                "roundMoney",
                (decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero));
    }

    private static TestCode WithAddresses(TestCode testCode)
    {
        return testCode
            .WithFunctions("local", () => IPAddress.Loopback)
            .WithFunctions("text", (IPAddress address) => address.ToString());
    }

    private static ExpressionContext CreateConversionContext()
    {
        string orderJson =
            """
            {
                "total": 10.126,
                "name": "john doe",
                "paid": true,
                "count": 3
            }
            """;

        return new ExpressionContext()
            .WithJson("order", orderJson);
    }

    private static TestCode CreateConversionCode()
    {
        return WithRoundMoney(new TestCode())
            .WithFunctions("up", (string text) => text.ToUpperInvariant())
            .WithFunctions("not", (bool value) => !value)
            .WithFunctions("addOne", (int value) => value + 1)
            .WithFunctions("halve", (double value) => value / 2);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (CSharpExpressionLanguage Language, List<WeakReference> References) EvaluateWithCapturedObject()
    {
        byte[] captured = new byte[1000];
        Func<int> function = () => captured.Length;
        CSharpExpressionLanguage language = new TestCode()
            .WithFunctions("size", function)
            .BuildLanguage();
        IExpressionLanguage evaluated = language;

        Assert.Equal(
            "[1000]",
            evaluated.Evaluate("new[] { 1 }.Select(number => size())", new ExpressionContext(), TestToken)!
                .ToJsonString());

        return (language, [new WeakReference(captured), new WeakReference(function)]);
    }
}

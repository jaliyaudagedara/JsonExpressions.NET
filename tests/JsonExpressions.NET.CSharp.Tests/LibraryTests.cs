using System.Net;
using JsonExpressions.NET.Tests;
using Xunit.Internal;
using Xunit.Sdk;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class LibraryTests
{
    private const string NoTests =
        "The type or namespace name 'Tests' does not exist in the namespace 'JsonExpressions.NET.CSharp' (are you "
        + "missing an assembly reference?)";

    private const string NoGetTotal =
        "'LineItem' does not contain a definition for 'GetTotal' and no accessible extension method 'GetTotal' "
        + "accepting a first argument of type 'LineItem' could be found (are you missing a using directive or an "
        + "assembly reference?)";

    private static readonly Type _money = typeof(Money);

    private static readonly Type _answer = typeof(Answer);

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("money.Round(order.items[0].price * 1.005m)", "10.15")]
    [InlineData("money.Round(1.2345m, 3)", "1.235")]
    [InlineData("new money(5).Amount", "5")]
    [InlineData("money.Tax.Rate", "0.15")]
    [InlineData("money.Count(order.items.Where(item => item.price > 5))", "1")]
    [InlineData("money.ParseAddress(\"127.0.0.1\").AddressFamily.ToString()", "\"InterNetwork\"")]
    [InlineData("new List<money> { new(1), new(2) }", """[{"Amount":1},{"Amount":2}]""")]
    public void Evaluate_Library_IsUsableByItsName(string expression, string expected)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        TestCode testCode = new TestCode()
            .WithLibraries("money", _money);

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode, expressionContext));
    }

    // A member of the class can give another type of its assembly, and C# finds that type itself.
    [Theory]
    [InlineData("money.CreateItem(\"pen\", 2m, 3).Price", "2")]
    [InlineData("money.Total(new[] { money.CreateItem(\"pen\", 2m, 3) })", "6")]
    [InlineData("createItem().Quantity", "3")]
    [InlineData("priceOfItem()", "2")]
    [InlineData("makeItem().Name", "\"ink\"")]
    public void Evaluate_OtherTypeOfTheAssemblyOfALibrary_IsUsableWithoutItsName(
        string expression,
        string expected)
    {
        TestCode testCode = new TestCode()
            .WithLibraries("money", _money)
            .WithFunctions("createItem", "() => money.CreateItem(\"pen\", 2m, 3)")
            .WithFunctions("priceOfItem", "() => { var item = createItem(); return item.Price; }")
            .WithFunctions("makeItem", () => new LineItem("ink", 1m, 1));

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode));
    }

    // The library gives its class alone, by the name of the library.
    [Theory]
    [InlineData("new JsonExpressions.NET.CSharp.Tests.LineItem(\"pen\", 2m, 3).Price", "CS0234 at 1:32: " + NoTests)]
    [InlineData("Money.Round(1m)", "CS0103 at 1:1: The name 'Money' does not exist in the current context")]
    [InlineData("money.CreateItem(\"pen\", 2m, 3).GetTotal()", "CS1061 at 1:32: " + NoGetTotal)]
    public void Evaluate_OtherTypeOfTheAssemblyOfALibraryIsNamed_FailsWithoutAReference(
        string expression,
        string expected)
    {
        TestCode testCode = new TestCode()
            .WithLibraries("money", _money);
        TestCode withReference = testCode
            .WithUsings("JsonExpressions.NET.CSharp.Tests")
            .WithReferences(typeof(Money).Assembly);

        Assert.Equal(
            expected,
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, testCode).Message);
        Assert.NotNull(TestEvaluator.Evaluate(expression, withReference));
    }

    // Also .NET's own types, of assemblies that expressions already use or not.
    [Theory]
    [InlineData(typeof(Size), "(int)shop.Large", "1")]
    [InlineData(typeof(LineItem), "(new shop(\"pen\", 1, 2) with { Quantity = 3 }).Quantity", "3")]
    [InlineData(typeof(Point), "new shop { X = 1 }.X", "1")]
    [InlineData(typeof(TryParse), "((shop)int.TryParse)(\"42\", out int number) ? number : 0", "42")]
    [InlineData(typeof(global::Shop.Sales.Sale), "shop.Percent", "10")]
    [InlineData(typeof(Math), "shop.Max(1, 2)", "2")]
    [InlineData(typeof(WebUtility), "shop.HtmlEncode(\"<\")", "\"\\u0026lt;\"")]
    [InlineData(typeof(Environment.SpecialFolder), "(int)shop.Desktop", "0")]
    public void Evaluate_LibraryOfAnyKindOfType_IsUsableByItsName(Type type, string expression, string expected)
    {
        Assert.Equal(
            expected,
            TestEvaluator.Evaluate(
                expression,
                new TestCode()
                    .WithLibraries("shop", type)));
    }

    // The second one inherits from a class of an assembly that expressions cannot use on their own.
    [Theory]
    [InlineData(typeof(UniqueIDGenerator), "shop.ForTestCollection(\"a\", \"b\", null).Length", "64")]
    [InlineData(typeof(TraceAssertOverrideListener), "default(shop)?.IndentLevel ?? 5", "5")]
    public void Evaluate_LibraryBuiltForNetStandard_Works(Type type, string expression, string expected)
    {
        TestCode testCode = new TestCode()
            .WithLibraries("shop", type);

        Assert.Contains(
            "netstandard",
            type.Assembly.GetReferencedAssemblies().Select(reference => reference.Name));
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode));
    }

    [Theory]
    [InlineData("Answer")]
    [InlineData("Math")]
    [InlineData("JsonExpressionValue")]
    [InlineData("System")]
    [InlineData("JsonExpressions")]
    [InlineData("@event")]
    [InlineData("@var")]
    [InlineData("nameof")]
    [InlineData("_")]
    public void Evaluate_LibraryNamedLikeSomethingInCSharp_TheLibraryWins(string name)
    {
        TestCode testCode = new TestCode()
            .WithLibraries(name.TrimStart('@'), _answer)
            .WithFunctions("f", $"() => {name}.Get()");

        Assert.Equal("84", TestEvaluator.Evaluate($"{name}.Get() + f()", testCode));
    }

    // The builder takes any type, so that a dictionary of them is checked in one place.
    [Theory]
    [InlineData(typeof(InternalClass))]
    [InlineData(typeof(InternalClass.PublicClass))]
    [InlineData(typeof(List<>))]
    [InlineData(typeof(List<int>))]
    [InlineData(typeof(int[]))]
    public void Build_LibraryThatIsATypeThatCannotBeOne_ThrowsNamingTheLibrary(Type type)
    {
        Assert.Equal(
            $"The type '{type}' cannot be a library. Use a public class that is not generic. If it is nested, every "
            + "class around it must be public too.",
            TestEvaluator.BuildExpectingRefused(
                new TestCode()
                    .WithLibraries("shop", type),
                SharedFacts.LibraryKind,
                "shop").Message);
    }

    [Theory]
    [InlineData("() => new money(5)", "f().Amount")]
    [InlineData("() => new[] { new money(5) }.ToList()", "f()[0].Amount")]
    [InlineData("money (decimal x) => new(x)", "f(5).Amount")]
    [InlineData("(money x) => x.Amount", "f(new money(5))")]
    public void Evaluate_FunctionWithAClassOfALibrary_TheExpressionCanUseIt(string function, string expression)
    {
        TestCode testCode = new TestCode()
            .WithLibraries("money", _money)
            .WithFunctions("f", function);

        Assert.Equal("5", TestEvaluator.Evaluate(expression, testCode));
    }

    [Theory]
    [MemberData(nameof(ReservedNames.All), MemberType = typeof(ReservedNames))]
    public void Build_ReservedLibraryName_ThrowsNamingTheLibrary(string name)
    {
        Assert.Equal(
            $"The name '{name}' is reserved in C#.",
            TestEvaluator
                .BuildExpectingRefused(
                    new TestCode()
                        .WithLibraries(name, _answer),
                    SharedFacts.LibraryKind,
                    name)
                .Message);
    }

    [Theory]
    [InlineData("shop.Nope()")]
    [InlineData("shop.Get(1)")]
    [InlineData("shop()")]
    [InlineData("shop")]
    [InlineData("shop = 1")]
    [InlineData("new shop()")]
    public void Evaluate_LibraryUsedWrongly_ShowsNoGeneratedName(string expression)
    {
        TestCode testCode = new TestCode()
            .WithLibraries("shop", _answer);

        string message = TestEvaluator
            .EvaluateExpectingFailure<InvalidOperationException>(expression, testCode)
            .Message;

        Assert.Matches("^CS[0-9]+ at 1:[0-9]+: ", message);
        Assert.DoesNotContain("ξ", message, StringComparison.Ordinal);
    }

    // The class is the app's own, so everything that uses it uses the same one.
    [Fact]
    public void Evaluate_StaticFieldOfLibrary_IsSharedByExpressionsAndFunctions()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("counter", typeof(Counter))
            .WithFunctions("next", "() => counter.Next()");
        ExpressionContext expressionContext = new();
        IExpressionLanguage language = testCode.BuildLanguage();

        Assert.Equal(1, language.Evaluate("counter.Next()", expressionContext, TestToken)?.GetValue<int>());
        Assert.Equal(2, language.Evaluate("next()", expressionContext, TestToken)?.GetValue<int>());
        Assert.Equal(3, Counter.Next());
    }

    [Fact]
    public void Evaluate_LanguagesWithAnotherLibraryUnderOneName_EachGivesItsOwnResult()
    {
        TestCode answer = new TestCode()
            .WithLibraries("shop", _answer);
        TestCode zero = new TestCode()
            .WithLibraries("shop", typeof(Zero));

        Assert.Equal("42", TestEvaluator.Evaluate("shop.Get()", answer));
        Assert.Equal("0", TestEvaluator.Evaluate("shop.Get()", zero));
    }

    public enum Size
    {
        Small,
        Large,
    }

    public struct Point
    {
        public int X { get; set; }
    }

    public static class Zero
    {
        public static int Get()
        {
            return 0;
        }
    }

    public static class Counter
    {
        private static int _count;

        public static int Next()
        {
            return Interlocked.Increment(ref _count);
        }
    }

    internal static class InternalClass
    {
        public static class PublicClass;
    }
}

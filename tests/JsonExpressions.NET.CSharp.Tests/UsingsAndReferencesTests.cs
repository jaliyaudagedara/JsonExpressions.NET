using System.Net;
using System.Reflection;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// The usings and references that a builder adds to those of every expression.
/// </summary>
public sealed class UsingsAndReferencesTests
{
    private const string Cryptography = "System.Security.Cryptography";

    private const string TestNamespace = "JsonExpressions.NET.CSharp.Tests";

    private const string Hash = "SHA256.HashData(Encoding.UTF8.GetBytes(\"a\")).Length";

    private const string NoSha256 = "The name 'SHA256' does not exist in the current context";

    // The namespace that the message for a using that is not a name gives as its example.
    private const string ExampleUsing = "System.Numerics";

    private const string AmbiguousRegex =
        "'Regex' is an ambiguous reference between 'System.Text.RegularExpressions.Regex' and 'Shop.Regex'";

    private static readonly Assembly _testAssembly = typeof(LineItem).Assembly;

    private static readonly TestCode _withCryptography = new TestCode()
        .WithUsings(Cryptography);

    private static readonly TestCode _withTestAssembly = new TestCode()
        .WithUsings(TestNamespace)
        .WithReferences(_testAssembly);

    private static readonly CSharpExpressionLanguage _withShop = _withTestAssembly
        .WithUsings("Shop", "Shop.Sales")
        .WithFunctions("total", (LineItem item) => item.Price * item.Quantity)
        .WithFunctions("first", "(List<LineItem> items) => items.First()")
        .BuildLanguage();

    [Fact]
    public void Build_EntriesThatAreThereTwice_AreUsedOnce()
    {
        TestCode testCode = new TestCode()
            .WithUsings(TestNamespace, "System", Cryptography, TestNamespace, Cryptography)
            .WithReferences(_testAssembly, typeof(Enumerable).Assembly, _testAssembly);

        Assert.Equal("35", TestEvaluator.Evaluate($"new LineItem(\"pen\", 2m, 3).Quantity + {Hash}", testCode));
    }

    [Fact]
    public void Build_FromALanguage_HasItsUsingsAndReferencesAndTheNewOnes()
    {
        const string expression = $"new LineItem(\"pen\", 2m, 3).Quantity + {Hash}";
        CSharpExpressionLanguage baseLanguage = _withCryptography.BuildLanguage();

        CSharpExpressionLanguage language = _withTestAssembly
            .WithFunctions("hash", $"() => {expression}")
            .BuildLanguage(baseLanguage);

        Assert.Equal("[35,35]", TestEvaluator.Evaluate($"new[] {{ hash(), {expression} }}", language));
        Assert.Equal("32", TestEvaluator.Evaluate(Hash, baseLanguage));
        Assert.StartsWith(
            "CS0246 at 1:5: ",
            EvaluateExpectingCompileError(expression, baseLanguage),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Build_OnlyUsingsAndReferencesThatTheBaseLanguageHas_GivesTheBaseLanguage()
    {
        CSharpExpressionLanguage baseLanguage = _withTestAssembly
            .WithUsings(Cryptography)
            .BuildLanguage();

        CSharpExpressionLanguage language = new TestCode()
            .WithUsings(Cryptography, TestNamespace, "System.Linq")
            .WithReferences(_testAssembly, typeof(object).Assembly)
            .BuildLanguage(baseLanguage);

        Assert.Same(baseLanguage, language);
    }

    [Fact]
    public void Build_UsingThatMakesANameOfAFunctionOfTheBaseLanguageAmbiguous_FailsOnlyNewCode()
    {
        const string isWord = "(string text) => Regex.IsMatch(text, \"^[a-z]+$\")";
        CSharpExpressionLanguage baseLanguage = new TestCode()
            .WithFunctions("isWord", isWord)
            .BuildLanguage();
        TestCode testCode = new TestCode()
            .WithUsings("Shop")
            .WithReferences(_testAssembly);

        CSharpExpressionLanguage language = testCode.BuildLanguage(baseLanguage);

        Assert.Equal("true", TestEvaluator.Evaluate("isWord(\"abc\") && new Parcel(1).Weight == 1", language));
        Assert.Equal(
            $"CS0104 at 1:1: {AmbiguousRegex}",
            EvaluateExpectingCompileError("Regex.IsMatch(\"a\", \"a\")", language));
        Assert.Equal(
            $"CS0104 at 1:18: {AmbiguousRegex}",
            TestEvaluator.BuildExpectingRefused(
                testCode
                    .WithFunctions("isWordToo", isWord),
                SharedFacts.FunctionKind,
                "isWordToo").Message);
    }

    [Fact]
    public void Build_UsingBeforeItsReference_Works()
    {
        CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
            .AddFunctions("quantity", "() => new LineItem(\"pen\", 2m, 3).Quantity")
            .AddUsings(TestNamespace)
            .AddReferences(_testAssembly)
            .Build();

        Assert.Equal("3", TestEvaluator.Evaluate("quantity()", language));
    }

    // So a mistyped using is reported, and not the function that fails because of it.
    [Fact]
    public void Build_UsingAndFunctionThatCSharpCannotUse_ReportsTheUsing()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("hash", $"() => {Hash}")
            .WithUsings("System.Security.Cryptograpy");

        BuildExpectingRefusedUsing(testCode, "System.Security.Cryptograpy");
    }

    [Fact]
    public void AddUsingsAndAddReferences_CollectionChangedLater_KeepWhatTheyWereGiven()
    {
        List<string> usings = [TestNamespace];
        List<Assembly> references = [_testAssembly];
        CSharpExpressionLanguageBuilder builder = new CSharpExpressionLanguageBuilder()
            .AddUsings(usings)
            .AddReferences(references);

        usings.Clear();
        references.Clear();

        Assert.Equal("3", TestEvaluator.Evaluate("new LineItem(\"pen\", 2m, 3).Quantity", builder.Build()));
    }

    // The last one needs an assembly that is not a reference.
    [Theory]
    [InlineData("new JsonExpressions.NET.CSharp.Tests.LineItem(\"pen\", 2m, 3).Price", "2")]
    [InlineData("typeof(JsonExpressions.NET.CSharp.Tests.Money).Name", "\"Money\"")]
    [InlineData(
        "JsonExpressions.NET.CSharp.Tests.Money.ParseAddress(\"127.0.0.1\").AddressFamily.ToString()",
        "\"InterNetwork\"")]
    public void Evaluate_TypeOfAReference_IsUsableByItsFullName(string expression, string expected)
    {
        TestCode testCode = new TestCode()
            .WithReferences(_testAssembly);

        Assert.StartsWith(
            "CS0234 at 1:",
            EvaluateExpectingCompileError(expression, new CSharpExpressionLanguage()),
            StringComparison.Ordinal);
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, testCode));
    }

    [Theory]
    [InlineData("order.items.To<List<LineItem>>().Sum(item => item.Price * item.Quantity)", "24.70")]
    [InlineData("new LineItem(\"pen\", 2m, 3).GetTotal()", "6")]
    [InlineData("new Box<int> { Value = 4 }.Value", "4")]
    [InlineData("new Parcel(1).Weight + Sale.Percent", "11")]
    [InlineData("total(order.items[0].To<LineItem>())", "20.20")]
    [InlineData("first(order.items.To<List<LineItem>>()).Name", "\"pen\"")]
    public void Evaluate_TypeOfAReference_IsUsableThroughUsings(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, _withShop, TestShop.CreateContext()));
    }

    [Fact]
    public void Evaluate_ReferenceThatALibraryOfTheBaseLanguageBrought_IsTheSameAssembly()
    {
        CSharpExpressionLanguage baseLanguage = new TestCode()
            .WithLibraries("money", typeof(Money))
            .BuildLanguage();

        CSharpExpressionLanguage language = _withTestAssembly
            .WithFunctions("double", "(Money amount) => new money(amount.Amount * 2)")
            .BuildLanguage(baseLanguage);

        Assert.Equal("10", TestEvaluator.Evaluate("@double(new Money(5)).Amount", language));
    }

    [Fact]
    public void Build_UsingOrReferenceThatIsNull_SaysSo()
    {
        Assert.Equal(
            "The builder has a using that is null.",
            Assert.Throws<InvalidOperationException>(
                new TestCode()
                    .WithUsings(null!, "System.IO")
                    .BuildLanguage)
                .Message);
        Assert.Equal(
            "The builder has a reference that is null.",
            Assert.Throws<InvalidOperationException>(
                new TestCode()
                    .WithReferences(_testAssembly, null!)
                    .BuildLanguage)
                .Message);
    }

    [Fact]
    public void Evaluate_TwoLanguagesWithDifferentUsings_EachHasItsOwn()
    {
        Assert.Equal("32", TestEvaluator.Evaluate(Hash, _withCryptography));
        Assert.Equal(
            $"CS0103 at 1:1: {NoSha256}",
            EvaluateExpectingCompileError(Hash, new CSharpExpressionLanguage()));
    }

    // An example in a message must work as it is written: without a reference, and it is not a default using.
    [Fact]
    public void Build_UsingThatTheMessageGivesAsItsExample_NeedsNoReference()
    {
        const string expression = "BigInteger.Pow(2, 3)";

        Assert.Equal(
            "CS0103 at 1:1: The name 'BigInteger' does not exist in the current context",
            EvaluateExpectingCompileError(expression, new CSharpExpressionLanguage()));
        Assert.Equal(
            "8",
            TestEvaluator.Evaluate(
                expression,
                new TestCode()
                    .WithUsings(ExampleUsing)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("static System.Math")]
    [InlineData("System.IO;")]
    [InlineData("System.IO;\nusing System.Net")]
    [InlineData("System.Collections.Generic.List<int>")]
    public void Build_UsingThatIsNotAName_ThrowsNamingTheUsing(string entry)
    {
        Assert.Equal(
            $"A using is the name of a namespace alone, such as {ExampleUsing}.",
            BuildExpectingRefusedUsing(
                new TestCode()
                    .WithUsings("System.IO", entry),
                entry));
    }

    [Theory]
    [InlineData(
        "Nowhere",
        "CS0400: The type or namespace name 'Nowhere' could not be found in the global namespace (are you missing an "
        + "assembly reference?)")]
    [InlineData(
        "System.Nope",
        "CS0234: The type or namespace name 'Nope' does not exist in the namespace 'System' (are you missing an "
        + "assembly reference?)")]
    [InlineData(
        TestNamespace,
        "CS0234: The type or namespace name 'Tests' does not exist in the namespace 'JsonExpressions.NET.CSharp' (are "
        + "you missing an assembly reference?)")]
    [InlineData(
        "System.Math",
        "CS0138: A 'using namespace' directive can only be applied to namespaces; 'Math' is a type not a namespace. "
        + "Consider a 'using static' directive instead")]
    public void Build_UsingThatIsNotANamespace_GivesTheErrorOfCSharp(string entry, string expected)
    {
        Assert.Equal(
            expected,
            BuildExpectingRefusedUsing(
                new TestCode()
                    .WithUsings(entry),
                entry));
    }

    // The assembly of a library is not a reference: expressions know its class only by the name of the library.
    [Fact]
    public void Build_NamespaceOnlyInTheAssemblyOfALibrary_NeedsTheReferenceToo()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("money", typeof(Money))
            .WithUsings(TestNamespace);

        BuildExpectingRefusedUsing(testCode, TestNamespace);
        Assert.Equal(
            "5",
            TestEvaluator.Evaluate(
                "new Money(5).Amount",
                testCode
                    .WithReferences(_testAssembly)));
    }

    // Expressions can use System.Net.IPAddress only after its assembly is a reference.
    [Fact]
    public void Evaluate_ReferenceToAnAssemblyOfNet_LetsExpressionsNameItsTypes()
    {
        const string expression = "System.Net.IPAddress.Loopback.ToString()";

        Assert.Contains(
            "'IPAddress'",
            EvaluateExpectingCompileError(expression, new CSharpExpressionLanguage()),
            StringComparison.Ordinal);
        Assert.Equal(
            "\"127.0.0.1\"",
            TestEvaluator.Evaluate(
                expression,
                new TestCode()
                    .WithReferences(typeof(IPAddress).Assembly)));
    }

    // Gives the message of the cause.
    private static string BuildExpectingRefusedUsing(TestCode testCode, string name)
    {
        return TestEvaluator.BuildExpectingRefused(testCode, "using", name).Message;
    }

    private static string EvaluateExpectingCompileError(string expression, CSharpExpressionLanguage language)
    {
        return TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(expression, language).Message;
    }
}

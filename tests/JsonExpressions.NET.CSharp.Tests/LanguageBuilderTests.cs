using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using JsonExpressions.NET.Tests;
using static JsonExpressions.NET.CSharp.Tests.Unloading;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// What the builder of C# does in its own way.
/// </summary>
public sealed class LanguageBuilderTests
{
    private delegate int PrivateDelegate();

    private const string FunctionClassName = "ξ.ξCode.ξFunctions1";

    [Fact]
    public void Build_FunctionsOfTheBaseLanguage_AreNotCompiledAgain()
    {
        CSharpExpressionLanguage baseLanguage = new TestCode()
            .WithFunctions("one", "() => 1")
            .BuildLanguage();

        CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder(baseLanguage)
            .AddFunctions("two", "() => one() + 1")
            .Build();

        Type functions = language.FunctionsAssembly!.GetType(FunctionClassName)!;
        MethodInfo[] methods = functions.GetMethods(
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.NotSame(baseLanguage.FunctionsAssembly, language.FunctionsAssembly);
        Assert.Same(baseLanguage.FunctionsAssembly, functions.BaseType!.Assembly);
        Assert.Equal(["two"], methods.Select(method => method.Name));
        Assert.Equal("3", Evaluate(language, "one() + two()"));
    }

    // A language keeps the expressions that it compiled, and the new one has other functions.
    [Fact]
    public void Build_ExpressionThatTheBaseLanguageCompiled_IsCompiledForTheNewLanguage()
    {
        CSharpExpressionLanguage baseLanguage = new TestCode()
            .WithFunctions("one", "() => 1")
            .BuildLanguage();
        Assert.Equal("1", Evaluate(baseLanguage, "one()"));

        CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder(baseLanguage)
            .AddFunctions("two", "() => 2")
            .Build();

        Assert.Equal(0, language.CompileCount);
        Assert.Equal("1", Evaluate(language, "one()"));
        Assert.Equal(1, language.CompileCount);
        Assert.Equal(1, baseLanguage.CompileCount);
    }

    [Fact]
    public void Build_Delegates_AreCalledBesideThoseOfTheBaseLanguage()
    {
        int calls = 0;
        TestCode testCode = new TestCode()
            .WithFunctions("count", () => ++calls)
            .WithFunctions("twice", "(int x) => x * 2");
        CSharpExpressionLanguage baseLanguage = testCode.BuildLanguage();

        CSharpExpressionLanguage second = new CSharpExpressionLanguageBuilder(baseLanguage)
            .AddFunctions("addTen", (int value) => value + 10)
            .AddFunctions("countTwice", "() => twice(count())")
            .Build();
        CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder(second)
            .AddFunctions("negate", (int value) => -value)
            .AddFunctions("all", "() => negate(addTen(countTwice()))")
            .Build();

        // The delegate of the base language is the same object in both, so they count together.
        Assert.Equal("1", Evaluate(baseLanguage, "count()"));
        Assert.Equal("-14", Evaluate(language, "all()"));
        Assert.Equal("3", Evaluate(language, "count()"));
        Assert.Equal("[-5,15,8]", Evaluate(language, "new[] { negate(5), addTen(5), twice(count()) }"));
        Assert.Equal(4, calls);
    }

    [Fact]
    public void Build_FunctionThatGivesATupleOfAFunctionOfTheBaseLanguage_ReadsItsItems()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("make", "(int x) => (value: x, text: \"a\")");
        CSharpExpressionLanguage baseLanguage = testCode.BuildLanguage();

        CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder(baseLanguage)
            .AddFunctions("next", "(int x) => make(x).value + 1")
            .Build();

        Assert.Equal("\"a3\"", Evaluate(language, "make(2).text + next(2)"));
    }

    [Fact]
    public void Build_FunctionThatCallsAFunctionOfTheBaseLanguageWrongly_ThrowsWithoutAGeneratedName()
    {
        CSharpExpressionLanguage baseLanguage = new TestCode()
            .WithFunctions("twice", "(int x) => x * 2")
            .BuildLanguage();

        TestCode testCode = new TestCode()
            .WithFunctions("broken", "() => twice(1, 2)");

        Exception cause = SharedFacts.ExpectRefused(
            "C#",
            SharedFacts.FunctionKind,
            "broken",
            () => testCode.BuildLanguage(baseLanguage));

        Assert.StartsWith("CS1501 at 1:7: ", cause.Message, StringComparison.Ordinal);
        Assert.Contains("twice", cause.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("ξ", cause.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_NewLanguageReleased_UnloadsItsFunctionsAndDelegatesWhileTheBaseLanguageIsInUse()
    {
        CSharpExpressionLanguage baseLanguage = new TestCode()
            .WithFunctions("one", "() => 1")
            .WithLibraries("answer", typeof(Answer))
            .BuildLanguage();
        WeakReference baseFunctions = TrackContext(baseLanguage.FunctionsAssembly);

        List<WeakReference> references = EvaluateInNewLanguage(baseLanguage);

        Assert.Equal(0, GarbageCollection.CountAlive(references));
        Assert.Equal(1, GarbageCollection.CountAlive(baseFunctions));
        Assert.Equal("43", Evaluate(baseLanguage, "answer.Get() + one()"));

        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<WeakReference> EvaluateInNewLanguage(CSharpExpressionLanguage baseLanguage)
        {
            LanguageOwner owner = new();
            CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder(baseLanguage)
                .AddFunctions("lookup", owner.Lookup)
                .AddFunctions("sum", "() => lookup() + one() + answer.Get()")
                .Build();
            owner.Language = language;

            Assert.Equal("44", Evaluate(language, "sum()"));

            return
            [
                new WeakReference(language),
                new WeakReference(owner),
                TrackContext(language.FunctionsAssembly),
                TrackContext(Compile(language, "sum()")),
            ];
        }
    }

    // The new language keeps the compiled functions of the base language, and not the language itself.
    [Fact]
    public void Build_BaseLanguageReleased_NewLanguageStillWorks()
    {
        (CSharpExpressionLanguage language, WeakReference baseLanguage) = CreateNewLanguage();

        Assert.Equal(0, GarbageCollection.CountAlive(baseLanguage));
        Assert.Equal("3", Evaluate(language, "two() + lookup()"));

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (CSharpExpressionLanguage Language, WeakReference BaseLanguage) CreateNewLanguage()
        {
            CSharpExpressionLanguage baseLanguage = new TestCode()
                .WithFunctions("lookup", () => 1)
                .BuildLanguage();
            Assert.Equal("1", Evaluate(baseLanguage, "lookup()"));

            CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder(baseLanguage)
                .AddFunctions("two", "() => lookup() + 1")
                .Build();

            return (language, new WeakReference(baseLanguage));
        }
    }

    // An attribute that is added after a release gives the apps that call the constructor new warnings.
    [Fact]
    public void Constructor_EveryPublicOne_SaysThatItNeedsDynamicAndUnreferencedCode()
    {
        ConstructorInfo[] constructors = typeof(CSharpExpressionLanguageBuilder).GetConstructors();

        Assert.Equal(3, constructors.Length);
        Assert.All(
            constructors,
            constructor =>
            {
                Assert.NotNull(constructor.GetCustomAttribute<RequiresDynamicCodeAttribute>());
                Assert.NotNull(constructor.GetCustomAttribute<RequiresUnreferencedCodeAttribute>());
            });
    }

    // The interface of every builder has no such attributes. The trim analyzer warns about them on a method that
    // implements one without them, and it does not run on this package. So this fact keeps them off.
    [Fact]
    public void Build_AndEveryOtherMethod_DoesNotSayThatItNeedsDynamicOrUnreferencedCode()
    {
        MethodInfo[] methods = typeof(CSharpExpressionLanguageBuilder).GetMethods(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        Assert.Equal(2, methods.Count(method => method.Name.EndsWith("Build", StringComparison.Ordinal)));
        Assert.All(
            methods,
            method =>
            {
                Assert.Null(method.GetCustomAttribute<RequiresDynamicCodeAttribute>());
                Assert.Null(method.GetCustomAttribute<RequiresUnreferencedCodeAttribute>());
            });
    }

    [Fact]
    public void Constructor_NullOptionsOrLanguage_ThrowsArgumentNullException()
    {
        Assert.Equal(
            "options",
            Assert.Throws<ArgumentNullException>(
                () => new CSharpExpressionLanguageBuilder((CSharpExpressionLanguageOptions)null!)).ParamName);
        Assert.Equal(
            "language",
            Assert.Throws<ArgumentNullException>(
                () => new CSharpExpressionLanguageBuilder((CSharpExpressionLanguage)null!)).ParamName);
    }

    // A language has a constructor that fits new() too, so C# must be told which of the two is meant.
    [Fact]
    public void Constructor_OptionsWrittenWithoutTheirType_AreTheOptionsOfTheLanguage()
    {
        CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder(new()
        {
            MaxResultLength = 5,
        })
            .AddFunctions("text", "() => \"0123456789\"")
            .Build();

        Assert.Throws<InvalidOperationException>(() => Evaluate(language, "text()"));
        Assert.Equal("\"012\"", Evaluate(language, "text().Substring(0, 3)"));
    }

    // The options are read by the constructor, with the exceptions of the language's constructor.
    [Fact]
    public void Constructor_OptionsThatCSharpCannotUse_ThrowsAsTheLanguageDoes()
    {
        CSharpExpressionLanguageOptions noLength = new()
        {
            MaxResultLength = 0,
        };

        Assert.Equal(
            Assert.Throws<ArgumentOutOfRangeException>(() => new CSharpExpressionLanguage(noLength)).Message,
            Assert.Throws<ArgumentOutOfRangeException>(() => new CSharpExpressionLanguageBuilder(noLength)).Message);
    }

    [Fact]
    public void Build_DelegatesTextAndALibrary_AreUsableTogether()
    {
        CSharpExpressionLanguage language = new CSharpExpressionLanguageBuilder()
            .AddLibraries("money", typeof(Money))
            .AddFunctions("half", (decimal value) => value / 2)
            .AddFunctions("twice", "(decimal value) => money.Round(value * 2)")
            .AddFunctions("abs", (Func<decimal, decimal>)Math.Abs)
            .Build();

        Assert.Equal("5.01", Evaluate(language, "twice(half(abs(-5.01m)))"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Build_NameOfATextAndOfADelegate_ThrowsNamingIt(bool isDelegateFirst)
    {
        CSharpExpressionLanguageBuilder builder = new();

        if (isDelegateFirst)
        {
            builder
                .AddFunctions("f", () => 2)
                .AddFunctions("f", "() => 1");
        }
        else
        {
            builder
                .AddFunctions("f", "() => 1")
                .AddFunctions("f", () => 2);
        }

        Exception cause = SharedFacts.ExpectRefused("C#", SharedFacts.FunctionKind, "f", () => builder.Build());

        Assert.Equal(
            "The builder has a function with the name 'f' twice. Give one of them another name.",
            Assert.IsType<ArgumentException>(cause).Message);
    }

    // It is found with everything else that a delegate's type can have wrong, so AddFunctions refuses only null.
    [Fact]
    public void Build_DelegateTypeThatIsNotPublic_ThrowsNamingTheFunction()
    {
        const string notPublic =
            ", which is not public or has a type argument that is not public. Cast the lambda or the method to a Func, "
            + "an Action or a public delegate type, with public type arguments.";
        Delegate[] functions =
        [
            (int value = 1) => value,
            (params int[] values) => values.Length,
            (ref int value) => value,
            new PrivateDelegate(() => 1),
            (InternalType value) => 1,
            () => new { Id = 1 },
        ];

        Assert.All(
            functions,
            function =>
            {
                CSharpExpressionLanguageBuilder builder = new();

                Assert.Same(
                    builder,
                    builder
                        .AddFunctions("f", function));

                ArgumentException cause = Assert.IsType<ArgumentException>(
                    SharedFacts.ExpectRefused("C#", SharedFacts.FunctionKind, "f", () => builder.Build()));

                Assert.Equal($"The function has the type '{function.GetType()}'{notPublic}", cause.Message);
                Assert.Null(cause.ParamName);
            });
    }

    [Fact]
    public void Build_DelegateAndLibraryWithOneName_ThrowsNamingTheLibrary()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("answer", typeof(Answer))
            .WithFunctions("answer", () => 42);

        Assert.Equal(
            "The builder has a function with the name 'answer' too. Give one of them another name.",
            Assert.IsType<ArgumentException>(
                TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "answer")).Message);
    }

    // Whatever the order in which they were added.
    [Fact]
    public void Build_SeveralFunctionsThatAreBroken_NamesTheFirstInTheOrderOfTheNames()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("z", "() => (")
            .WithFunctions("y", "() => (")
            .WithFunctions("x", () => 1);

        TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.FunctionKind, "y");
    }

    // C# needs the libraries to know whether the text of such a function is right.
    [Fact]
    public void Build_FunctionThatCSharpChecksWithTheLibraries_IsNamedAfterABrokenLibrary()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("shop", typeof(List<>))
            .WithFunctions("f", "() => nope");

        TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "shop");
    }

    [Fact]
    public void Evaluate_VariableNamedLikeADelegate_ThrowsNamingIt()
    {
        SharedFacts.EvaluateExpectingNameUsedTwice(
            SharedFacts.FunctionKind,
            new TestCode()
                .WithFunctions("order", () => 1)
                .BuildLanguage());
    }

    private sealed class InternalType;
}

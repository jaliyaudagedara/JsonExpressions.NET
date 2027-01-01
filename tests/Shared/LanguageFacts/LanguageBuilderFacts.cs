using System.Reflection;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// What the builder of every expression language must do in the same way. A language's test project derives one class
/// from it, and so runs every fact for that language.
/// </summary>
/// <remarks>
/// <para>
/// "The base language" is the one that a builder starts from, and "the new language" is the one that it builds.
/// </para>
/// <para>
/// A fact calls the builder through <see cref="IExpressionLanguageBuilder"/> for everything that the interface has.
/// What it lacks, each language gives as it is in its own builder: its libraries, and its own methods with the names
/// of the interface, which return the types of the language.
/// </para>
/// </remarks>
public abstract class LanguageBuilderFacts<TLanguage, TBuilder, TLibrary>
    where TLanguage : class, IExpressionLanguage
    where TBuilder : class, IExpressionLanguageBuilder
{
    private const string ThreadsDocumentJson =
        """
        {
            "id": "${{ order.id }}",
            "count": "${{ countOf(order.items) }}",
            "twice": "Twice: ${{ twice(order.items[0].quantity) }}"
        }
        """;

    private const string ThreadsExpectedJson =
        """
        {
            "id": 12345678901234567890,
            "count": 2,
            "twice": "Twice: 4"
        }
        """;

    /// <summary>
    /// Gets the name of the language as its messages write it, such as <c>C#</c>.
    /// </summary>
    protected abstract string DisplayName { get; }

    /// <summary>
    /// Gets the functions of the facts, written in the language.
    /// </summary>
    protected abstract LanguageTexts Texts { get; }

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    private static LanguageCode<TLibrary> NoCode { get; } = new();

    // Every Add method of the builder, and those of the interface, which the builder has again as its own.
    private static IEnumerable<MethodInfo> AddMethods => typeof(TBuilder)
        .GetMethods()
        .Concat(typeof(IExpressionLanguageBuilder).GetMethods())
        .Where(method => method.Name.StartsWith("Add", StringComparison.Ordinal));

    private static string BuilderIsClosed =>
        "The builder has built its language, so nothing more can be added to it. Start a new builder from that "
        + $"language, as in new {typeof(TBuilder).Name}(language).";

    private LanguageCode<TLibrary> Twice => NoCode
        .WithFunctions("twice", Texts.Twice);

    private LanguageCode<TLibrary> Answer => NoCode
        .WithFunctions("answer", Texts.Answer);

    private LanguageCode<TLibrary> Shop => WithShop("shop");

    [Fact]
    public void Build_NewFunction_IsCalledByItsName()
    {
        TLanguage language = Build(Create(Twice), Answer);

        Assert.Equal("84", Evaluate(language, "twice(answer())"));
    }

    [Fact]
    public void Build_NewLibraryBesideAFunctionOfTheBaseLanguage_IsUsedByItsName()
    {
        TLanguage language = Build(Create(Twice), Shop);

        Assert.Equal("8", Evaluate(language, "shop.twice(twice(2))"));
    }

    [Fact]
    public void Build_OneFunctionAndOneLibraryByTheirNames_BothWork()
    {
        TBuilder builder = Start();
        builder.AddFunctions("twice", Texts.Twice);

        IExpressionLanguage language = AddLibraries(builder, "shop", ShopLibrary).Build();

        Assert.Equal("8", Evaluate(language, "shop.twice(twice(2))"));
    }

    [Fact]
    public void Build_NewFunctionsAndLibraries_BaseLanguageIsUnchanged()
    {
        TLanguage baseLanguage = Create(Twice);

        Build(
            baseLanguage,
            Answer
                .WithLibraries("shop", ShopLibrary));

        Assert.Equal("42", Evaluate(baseLanguage, "twice(21)"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(baseLanguage, "answer()"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(baseLanguage, "shop.twice(21)"));
    }

    [Fact]
    public void Build_NewFunctionCallsAFunctionOfTheBaseLanguage_Works()
    {
        TLanguage language = Build(
            Create(Twice),
            NoCode
                .WithFunctions("fourTimes", Texts.FourTimes));

        Assert.Equal("12", Evaluate(language, "fourTimes(3)"));
    }

    // Functions are made in the order of their names. The caller comes once before and once after the one it calls.
    [Theory]
    [InlineData("a")]
    [InlineData("z")]
    public void Build_NewFunctionCallsAnotherNewFunction_WorksInEitherNameOrder(string callerName)
    {
        TLanguage language = Build(
            Create(NoCode),
            Twice
                .WithFunctions(callerName, Texts.FourTimes));

        Assert.Equal("12", Evaluate(language, callerName + "(3)"));
    }

    [Fact]
    public void Build_NewFunctionUsesALibraryOfTheBaseLanguage_Works()
    {
        TLanguage language = Build(
            Create(Shop),
            NoCode
                .WithFunctions("twiceFromShop", Texts.TwiceFromShop));

        Assert.Equal("42", Evaluate(language, "twiceFromShop(21)"));
    }

    // Everything that was added is one set, whatever the order of the calls.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Build_NewFunctionUsesALibraryThatWasAddedWithIt_WorksInEitherOrderOfTheCalls(bool functionFirst)
    {
        TBuilder builder = StartFrom(Create(Twice));

        if (functionFirst)
        {
            builder.AddFunctions("twiceFromShop", Texts.TwiceFromShop);
        }

        AddLibraries(builder, "shop", ShopLibrary);

        if (!functionFirst)
        {
            builder.AddFunctions("twiceFromShop", Texts.TwiceFromShop);
        }

        Assert.Equal("42", Evaluate(builder.Build(), "twiceFromShop(21)"));
    }

    [Fact]
    public void Build_NothingAdded_GivesTheBaseLanguage()
    {
        TLanguage baseLanguage = Create(Twice);

        Assert.Same(baseLanguage, StartFrom(baseLanguage).Build());
        Assert.Same(baseLanguage, BuildWithOwnMethod(StartFrom(baseLanguage)));
        Assert.Same(baseLanguage, Build(baseLanguage, NoCode));
        Assert.Equal("42", Evaluate(baseLanguage, "twice(21)"));
    }

    [Fact]
    public void Build_CalledAgain_GivesTheSameLanguage()
    {
        TBuilder builder = StartFrom(Create(Twice));
        builder.AddFunctions("answer", Texts.Answer);
        AddLibraries(builder, "shop", ShopLibrary);

        IExpressionLanguage language = builder.Build();

        Assert.Same(language, builder.Build());
        Assert.Same(language, BuildWithOwnMethod(builder));
        Assert.Equal("168", Evaluate(language, "shop.twice(twice(answer()))"));
    }

    // The way to add more to a language that was built: the builder that built it takes nothing more.
    [Fact]
    public void Build_NewBuilderFromTheBuiltLanguage_AddsMoreAndLeavesThatLanguageAsItWas()
    {
        TBuilder builder = StartFrom(Create(Twice));
        builder.AddFunctions("answer", Texts.Answer);
        TLanguage built = BuildLanguage(builder);

        Assert.Throws<InvalidOperationException>(() => builder.AddFunctions("fourTimes", Texts.FourTimes));
        TLanguage later = Build(
            built,
            NoCode
                .WithFunctions("fourTimes", Texts.FourTimes)
                .WithLibraries("shop", ShopLibrary));

        Assert.Equal("84", Evaluate(built, "twice(answer())"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(built, "fourTimes(1)"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(built, "shop.twice(1)"));
        Assert.Equal("50", Evaluate(later, "fourTimes(1) + shop.twice(2) + answer()"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Add_EveryMethodAfterBuild_ThrowsSayingToStartANewBuilder(bool isSomethingAdded)
    {
        TLanguage baseLanguage = Create(Twice);
        TBuilder builder = StartFrom(baseLanguage);

        if (isSomethingAdded)
        {
            builder.AddFunctions("answer", Texts.Answer);
        }

        IExpressionLanguage language = builder.Build();

        Assert.All(
            AddMethods,
            method =>
            {
                InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                    () => Invoke(method, builder, CreateArguments(method)));

                Assert.Equal(BuilderIsClosed, exception.Message);
                Assert.Null(exception.InnerException);
            });
        Assert.Equal(!isSomethingAdded, ReferenceEquals(baseLanguage, language));
        Assert.Same(language, builder.Build());
    }

    // A null argument is the caller's mistake whatever the builder has done, so it is reported first.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Add_EveryMethodWithANullArgument_ThrowsArgumentNullExceptionBeforeAndAfterBuild(bool isBuilt)
    {
        TBuilder builder = Start();

        if (isBuilt)
        {
            builder.Build();
        }

        Assert.All(
            AddMethods,
            method => Assert.All(
                method.GetParameters(),
                parameter =>
                {
                    object?[] arguments = CreateArguments(method);
                    arguments[parameter.Position] = null;

                    ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                        () => Invoke(method, builder, arguments));

                    Assert.Equal(parameter.Name, exception.ParamName);
                }));
    }

    [Fact]
    public void Add_EveryMethodOnABuilderThatHasNotBuilt_ReturnsTheSameBuilder()
    {
        Assert.All(
            AddMethods,
            method =>
            {
                TBuilder builder = Start();

                Assert.Same(builder, Invoke(method, builder, CreateArguments(method)));
            });
    }

    [Fact]
    public void Add_AfterAFailedBuild_IsNotRefused()
    {
        TBuilder builder = Start();
        builder.AddFunctions("broken", SharedFacts.BrokenText);
        ExpectRefused(SharedFacts.FunctionKind, "broken", () => builder.Build());

        Assert.Same(
            builder,
            builder
                .AddFunctions("answer", Texts.Answer));
        Assert.Same(builder, AddLibraries(builder, "shop", ShopLibrary));

        ExpectRefused(SharedFacts.FunctionKind, "broken", () => builder.Build());
    }

    [Fact]
    public void Build_OwnMethods_GiveWhatThoseOfTheInterfaceGive()
    {
        const string expression = "twice(answer())";

        IExpressionLanguage throughInterface = Start()
            .AddFunctions("answer", Texts.Answer)
            .AddFunctions(Twice.Functions)
            .Build();
        TLanguage withOwnMethods = BuildWithOwnMethod(
            AddFunctionsWithOwnMethod(AddFunctionsWithOwnMethod(Start(), "answer", Texts.Answer), Twice.Functions));

        Assert.IsType<TLanguage>(throughInterface);
        Assert.Equal("84", Evaluate(throughInterface, expression));
        Assert.Equal("84", Evaluate(withOwnMethods, expression));
    }

    // What an app writes once for the builder of every language. The builder's own members still follow it.
    [Fact]
    public void AddFunctions_InAnExtensionMethodForEveryBuilder_KeepsTheTypeOfTheBuilder()
    {
        TBuilder builder = Start();

        TBuilder returned = builder
            .AddAnswer(Texts);
        TLanguage language = BuildWithOwnMethod(AddLibraries(returned, "shop", ShopLibrary));

        Assert.Same(builder, returned);
        Assert.Equal("84", Evaluate(language, "shop.twice(answer())"));
    }

    [Fact]
    public void AddFunctionsAndAddLibraries_DictionaryChangedLater_DoesNotChangeTheBuilder()
    {
        TLibrary library = ShopLibrary;
        Dictionary<string, string> functions = new()
        {
            { "answer", Texts.Answer },
        };
        Dictionary<string, TLibrary> libraries = new()
        {
            { "shop", library },
        };
        TBuilder builder = StartFrom(Create(Twice));
        builder.AddFunctions(functions);
        AddLibraries(builder, libraries);

        functions.Add("laterFunction", SharedFacts.BrokenText);
        libraries.Add("laterLibrary", BrokenLibrary);
        IExpressionLanguage language = builder.Build();

        Assert.Equal("84", Evaluate(language, "shop.twice(answer())"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(language, "laterFunction()"));
    }

    [Fact]
    public void Build_NameAddedTwice_ThrowsNamingIt()
    {
        IExpressionLanguageBuilder twoFunctions = Start()
            .AddFunctions("twice", Texts.Twice)
            .AddFunctions(Twice.Functions);
        TBuilder twoLibraries = AddLibraries(AddLibraries(Start(), "shop", ShopLibrary), Shop.Libraries);
        IExpressionLanguageBuilder oneOfEach = AddLibraries(Start(), "twice", ShopLibrary)
            .AddFunctions("twice", Texts.Twice);

        Exception[] causes =
        [
            ExpectRefused(SharedFacts.FunctionKind, "twice", () => twoFunctions.Build()),
            ExpectRefused(SharedFacts.LibraryKind, "shop", () => twoLibraries.Build()),
            ExpectRefused(SharedFacts.LibraryKind, "twice", () => oneOfEach.Build()),
        ];

        Assert.All(causes, cause => Assert.IsType<ArgumentException>(cause));
        Assert.Equal(
            [
                "The builder has a function with the name 'twice' twice. Give one of them another name.",
                "The builder has a library with the name 'shop' twice. Give one of them another name.",
                "The builder has a function with the name 'twice' too. Give one of them another name.",
            ],
            causes.Select(cause => cause.Message));
    }

    [Fact]
    public void Build_NamesThatDifferOnlyInCase_AreTwoFunctions()
    {
        IExpressionLanguage language = Start()
            .AddFunctions("number", Texts.Answer)
            .AddFunctions("Number", Texts.Twice)
            .Build();

        Assert.Equal("84", Evaluate(language, "Number(number())"));
    }

    [Theory]
    [InlineData(SharedFacts.BrokenText)]
    [InlineData("42")]
    public void Build_TextThatIsNotAFunction_ThrowsNamingTheFunction(string text)
    {
        TLanguage baseLanguage = Create(Twice);
        LanguageCode<TLibrary> languageCode = Answer
            .WithFunctions("broken", text);

        ExpectRefused(SharedFacts.FunctionKind, "broken", () => Build(baseLanguage, languageCode));
    }

    [Fact]
    public void Build_LibraryThatIsBroken_ThrowsNamingTheLibrary()
    {
        TLanguage baseLanguage = Create(Twice);
        LanguageCode<TLibrary> languageCode = Shop
            .WithLibraries("broken", BrokenLibrary);

        ExpectRefused(SharedFacts.LibraryKind, "broken", () => Build(baseLanguage, languageCode));
    }

    // The builder is as it was, so nothing was taken out of it and nothing of it was kept as compiled.
    [Theory]
    [InlineData(SharedFacts.FunctionKind)]
    [InlineData(SharedFacts.LibraryKind)]
    public void Build_AfterAFailedBuild_FailsInTheSameWay(string kind)
    {
        TBuilder builder = StartFrom(Create(Twice));
        builder.AddFunctions("answer", Texts.Answer);
        AddLibraries(builder, "shop", ShopLibrary);

        if (kind == SharedFacts.FunctionKind)
        {
            builder.AddFunctions("broken", SharedFacts.BrokenText);
        }
        else
        {
            AddLibraries(builder, "broken", BrokenLibrary);
        }

        Exception firstCause = ExpectRefused(kind, "broken", () => builder.Build());
        Exception secondCause = ExpectRefused(kind, "broken", () => builder.Build());

        Assert.IsType(firstCause.GetType(), secondCause);
        Assert.Equal(firstCause.Message, secondCause.Message);
    }

    [Theory]
    [MemberData(nameof(SharedFacts.NamesThatAreNotValid), MemberType = typeof(SharedFacts))]
    public void Build_NameThatIsNotValid_ThrowsNamingIt(string name)
    {
        TLanguage baseLanguage = Create(Twice);
        string expectedCause = NameMessages.NotValid(name);

        Exception functionCause = ExpectRefused(
            SharedFacts.FunctionKind,
            name,
            () => Build(
                baseLanguage,
                NoCode
                    .WithFunctions(name, Texts.Answer)));
        Exception libraryCause = ExpectRefused(SharedFacts.LibraryKind, name, () => Build(baseLanguage, WithShop(name)));

        Assert.Equal(expectedCause, Assert.IsType<ArgumentException>(functionCause).Message);
        Assert.Equal(expectedCause, Assert.IsType<ArgumentException>(libraryCause).Message);
    }

    // A refused argument adds nothing, so the builder still builds.
    [Fact]
    public void AddFunctionsAndAddLibraries_NullArgument_AddsNothing()
    {
        TBuilder builder = Start();

        Assert.Throws<ArgumentNullException>(() => builder.AddFunctions("answer", null!));
        Assert.Throws<ArgumentNullException>(() => AddLibraries(builder, "shop", default!));

        Assert.Equal(
            "1",
            Evaluate(
                builder
                    .AddFunctions("answer", Texts.Answer)
                    .Build(),
                "answer() - 41"));
    }

    // What can come from a document is found by Build, so that one catch there is enough.
    [Fact]
    public void Build_NullTextOrNullLibraryInADictionary_ThrowsNamingIt()
    {
        Dictionary<string, string> functions = new()
        {
            { "answer", null! },
        };
        Dictionary<string, TLibrary> libraries = new()
        {
            { "shop", default! },
        };
        IExpressionLanguageBuilder withFunction = Start()
            .AddFunctions(functions);
        TBuilder withLibrary = AddLibraries(Start(), libraries);

        Exception noText = ExpectRefused(SharedFacts.FunctionKind, "answer", () => withFunction.Build());
        Exception noLibrary = ExpectRefused(SharedFacts.LibraryKind, "shop", () => withLibrary.Build());

        Assert.Equal("The function has no text.", noText.Message);
        Assert.Equal("The library is null.", noLibrary.Message);
    }

    [Fact]
    public void Evaluate_VariableNamedLikeANewFunctionOrLibrary_ThrowsNamingIt()
    {
        TLanguage withFunction = Build(
            Create(Twice),
            NoCode
                .WithFunctions("order", Texts.Answer));
        TLanguage withLibrary = Build(Create(Twice), WithShop("order"));

        SharedFacts.EvaluateExpectingNameUsedTwice(SharedFacts.FunctionKind, withFunction);
        SharedFacts.EvaluateExpectingNameUsedTwice(SharedFacts.LibraryKind, withLibrary);
    }

    [Fact]
    public void Build_LanguagesChainedInEitherOrder_KeepEverything()
    {
        const string expression = "fourTimes(1) + twiceFromShop(1) + shop.twice(1) + answer()";
        LanguageCode<TLibrary> fourTimes = NoCode
            .WithFunctions("fourTimes", Texts.FourTimes);
        LanguageCode<TLibrary> twiceFromShop = NoCode
            .WithFunctions("twiceFromShop", Texts.TwiceFromShop);
        TLanguage baseLanguage = Create(Twice);

        TLanguage libraryFirst = Build(Build(Build(Build(baseLanguage, Shop), twiceFromShop), fourTimes), Answer);
        TLanguage functionFirst = Build(Build(Build(Build(baseLanguage, Answer), fourTimes), Shop), twiceFromShop);

        Assert.Equal("50", Evaluate(libraryFirst, expression));
        Assert.Equal("50", Evaluate(functionFirst, expression));
    }

    // Every language of a chain has the names of all the languages before it.
    [Fact]
    public void Build_NameOfAnEarlierLanguageOfTheChain_ThrowsNamingIt()
    {
        TLanguage language = Build(Build(Create(Twice), Shop), Answer);

        ExpectNameTakenInLanguage(
            SharedFacts.FunctionKind,
            "twice",
            takenBy: SharedFacts.FunctionKind,
            () => Build(language, Twice));
        ExpectNameTakenInLanguage(
            SharedFacts.FunctionKind,
            "shop",
            takenBy: SharedFacts.LibraryKind,
            () => Build(
                language,
                NoCode
                    .WithFunctions("shop", Texts.Answer)));
        ExpectNameTakenInLanguage(
            SharedFacts.LibraryKind,
            "answer",
            takenBy: SharedFacts.FunctionKind,
            () => Build(language, WithShop("answer")));
        ExpectNameTakenInLanguage(
            SharedFacts.LibraryKind,
            "shop",
            takenBy: SharedFacts.LibraryKind,
            () => Build(language, Shop));
    }

    [Fact]
    public void EvaluateNode_BaseAndNewLanguageOnManyThreads_GiveEveryResult()
    {
        TLanguage baseLanguage = Create(Twice);
        JsonExpressionEvaluator baseEvaluator = new(baseLanguage);
        JsonExpressionEvaluator newEvaluator = new(
            Build(
                baseLanguage,
                NoCode
                    .WithFunctions("countOf", Texts.CountOf)));
        CancellationToken cancellationToken = TestToken;
        string expected = JsonNode.Parse(ThreadsExpectedJson)!.ToJsonString();

        Workers.ForEach(
            ThreadsDocumentJson,
            (document, expressionContext) =>
            {
                Assert.Equal(
                    expected,
                    newEvaluator.EvaluateNode(document, expressionContext, cancellationToken)!.ToJsonString());
                Assert.Equal(
                    "4",
                    baseEvaluator
                        .EvaluateString("${{ twice(order.items[0].quantity) }}", expressionContext, cancellationToken)!
                        .ToJsonString());
                Assert.Throws<JsonExpressionException>(
                    () => baseEvaluator.EvaluateNode(document, expressionContext, cancellationToken));
            });
    }

    // Every thread builds a new language of its own from the one base language, while the others use it. All give
    // it the same new library.
    [Fact]
    public void Build_OneBaseLanguageOnManyThreads_GivesEveryThreadItsOwnLanguage()
    {
        TLanguage baseLanguage = Create(Twice);
        TLibrary shop = ShopLibrary;
        CancellationToken cancellationToken = TestToken;

        Parallel.For(
            0,
            Workers.Count,
            new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = Workers.Count,
            },
            index =>
            {
                string name = $"fourTimes{index}";
                TLanguage language = Build(
                    baseLanguage,
                    NoCode
                        .WithFunctions(name, Texts.FourTimes)
                        .WithLibraries("shop", shop));

                Assert.Equal("12", Evaluate(language, name + "(3)"));
                Assert.Equal("6", Evaluate(language, "shop.twice(3)"));
                Assert.Equal("6", Evaluate(baseLanguage, "twice(3)"));
            });
    }

    [Fact]
    public void Build_LimitOfTheBaseLanguage_AppliesToTheNewLanguage()
    {
        TLanguage baseLanguage = Create(Twice, SharedFacts.MaxResultLength);

        TLanguage withFunction = Build(baseLanguage, Answer);
        TLanguage withLibrary = Build(baseLanguage, Shop);

        Assert.Equal("84", Evaluate(withFunction, "twice(answer())"));
        Assert.Equal("42", Evaluate(withLibrary, "shop.twice(21)"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(baseLanguage, SharedFacts.LongResult));
        Assert.Throws<JsonExpressionException>(() => Evaluate(withFunction, SharedFacts.LongResult));
        Assert.Throws<JsonExpressionException>(() => Evaluate(withLibrary, SharedFacts.LongResult));
        Assert.Equal(SharedFacts.LongResult, Evaluate(Build(Create(Twice), Answer), SharedFacts.LongResult));
    }

    // Every language gives the same list, with the names of the parameters, so a member that one builder gets and
    // another lacks fails here. What only one language has is in the list of that language.
    [Fact]
    public void Builder_PublicConstructorsAndMethods_AreTheSameInEveryLanguage()
    {
        string[] expected =
        [
            "Language:ExpressionLanguage Build()",
            "Language:ExpressionLanguageBuilder AddFunctions(IReadOnlyDictionary<String, String> functions)",
            "Language:ExpressionLanguageBuilder AddFunctions(String name, String text)",
            "new()",
            "new(Language:ExpressionLanguage language)",
            "new(Language:ExpressionLanguageOptions options)",
        ];

        string[] members = PublicMembers.Describe(typeof(TBuilder), SharedFacts.GetLanguagePrefix<TLanguage>());

        Assert.Equal(expected, members.Except(BuilderMembersOfThisLanguageOnly));
        Assert.Empty(BuilderMembersOfThisLanguageOnly.Except(members));
    }

    // The builder has each method of the interface a second time, for code that knows the language.
    [Fact]
    public void Builder_EveryMethodOfTheInterface_IsAlsoItsOwnWithTheSameParametersAndTheTypesOfTheLanguage()
    {
        Assert.All(
            typeof(IExpressionLanguageBuilder).GetMethods(),
            method =>
            {
                ParameterInfo[] parameters = method.GetParameters();
                MethodInfo? own = typeof(TBuilder).GetMethod(
                    method.Name,
                    [.. parameters.Select(parameter => parameter.ParameterType)]);

                Assert.NotNull(own);
                Assert.Equal(
                    parameters.Select(parameter => parameter.Name),
                    own.GetParameters().Select(parameter => parameter.Name));
                Assert.Equal(
                    method.ReturnType == typeof(IExpressionLanguage) ? typeof(TLanguage) : typeof(TBuilder),
                    own.ReturnType);
            });
    }

    [Fact]
    public void Language_PublicConstructorsAndMethods_AreTheSameInEveryLanguage()
    {
        string[] expected =
        [
            "String get_Name()",
            "new(Language:ExpressionLanguageOptions options)",
        ];

        Assert.Equal(expected, PublicMembers.Describe(typeof(TLanguage), SharedFacts.GetLanguagePrefix<TLanguage>()));
    }

    /// <summary>
    /// Gets the public members that only the builder of this language has, as <see cref="PublicMembers"/> writes them.
    /// </summary>
    protected virtual IReadOnlyList<string> BuilderMembersOfThisLanguageOnly => [];

    /// <summary>
    /// Gets a library that has one function, <c>twice</c>, of one number that gives two times that number.
    /// </summary>
    protected abstract TLibrary ShopLibrary { get; }

    /// <summary>
    /// Gets a library that the language cannot use.
    /// </summary>
    protected abstract TLibrary BrokenLibrary { get; }

    /// <summary>
    /// Starts a builder from options.
    /// </summary>
    protected abstract TBuilder Start(int? maxResultLength = null);

    /// <summary>
    /// Starts a builder from a language.
    /// </summary>
    protected abstract TBuilder StartFrom(TLanguage language);

    /// <summary>
    /// Calls the builder's own <c>AddLibraries</c> with a name and a library.
    /// </summary>
    protected abstract TBuilder AddLibraries(TBuilder builder, string name, TLibrary library);

    /// <summary>
    /// Calls the builder's own <c>AddLibraries</c> with a dictionary.
    /// </summary>
    protected abstract TBuilder AddLibraries(TBuilder builder, IReadOnlyDictionary<string, TLibrary> libraries);

    /// <summary>
    /// Calls the builder's own <c>AddFunctions</c> with a name and a text, not that of the interface.
    /// </summary>
    protected abstract TBuilder AddFunctionsWithOwnMethod(TBuilder builder, string name, string text);

    /// <summary>
    /// Calls the builder's own <c>AddFunctions</c> with a dictionary, not that of the interface.
    /// </summary>
    protected abstract TBuilder AddFunctionsWithOwnMethod(
        TBuilder builder,
        IReadOnlyDictionary<string, string> functions);

    /// <summary>
    /// Calls the builder's own <c>Build</c>, not that of the interface.
    /// </summary>
    protected abstract TLanguage BuildWithOwnMethod(TBuilder builder);

    /// <summary>
    /// Creates something that an <c>Add</c> method takes for a parameter of the type, and <c>Build</c> can use or
    /// ignores: a name, a library or an empty collection. A language adds what only its builder takes.
    /// </summary>
    protected virtual object CreateArgument(Type type)
    {
        if (type == typeof(string))
        {
            return "name";
        }

        if (type == typeof(TLibrary))
        {
            return ShopLibrary!;
        }

        if (type.IsArray)
        {
            return Array.CreateInstance(type.GetElementType()!, 0);
        }

        Type definition = type.GetGenericTypeDefinition();
        Type[] typeArguments = type.GetGenericArguments();

        return definition == typeof(IReadOnlyDictionary<,>)
            ? Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeArguments))!
            : Array.CreateInstance(typeArguments[0], 0);
    }

    // A base language with the functions and libraries of the code.
    private TLanguage Create(LanguageCode<TLibrary> languageCode, int? maxResultLength = null)
    {
        return Build(Start(maxResultLength), languageCode);
    }

    // A new language with everything of the base language, and the functions and libraries of the code.
    private TLanguage Build(TLanguage baseLanguage, LanguageCode<TLibrary> languageCode)
    {
        return Build(StartFrom(baseLanguage), languageCode);
    }

    private TLanguage Build(TBuilder builder, LanguageCode<TLibrary> languageCode)
    {
        builder.AddFunctions(languageCode.Functions);

        return BuildLanguage(AddLibraries(builder, languageCode.Libraries));
    }

    // The interface gives the language as that of every language. It is the language's own type.
    private static TLanguage BuildLanguage(TBuilder builder)
    {
        return Assert.IsType<TLanguage>(builder.Build());
    }

    private object?[] CreateArguments(MethodInfo method)
    {
        return [.. method.GetParameters().Select(parameter => CreateArgument(parameter.ParameterType))];
    }

    // Calls a method of the builder, and passes on what it throws as it is.
    private static object? Invoke(MethodInfo method, TBuilder builder, object?[] arguments)
    {
        return method.Invoke(builder, BindingFlags.DoNotWrapExceptions, binder: null, arguments, culture: null);
    }

    private LanguageCode<TLibrary> WithShop(string name)
    {
        return NoCode
            .WithLibraries(name, ShopLibrary);
    }

    // Gives the result of one expression, written without its marker, as JSON text.
    private static string Evaluate(IExpressionLanguage language, string expression)
    {
        JsonNode? result = new JsonExpressionEvaluator(language).EvaluateString(
            "${{ " + expression + " }}",
            TestShop.CreateContext(),
            TestToken);

        return result?.ToJsonString() ?? "null";
    }

    private Exception ExpectRefused(string kind, string name, Action build)
    {
        return SharedFacts.ExpectRefused(DisplayName, kind, name, build);
    }

    private void ExpectNameTakenInLanguage(string kind, string name, string takenBy, Action build)
    {
        Exception cause = ExpectRefused(kind, name, build);

        Assert.IsType<ArgumentException>(cause);
        Assert.Equal(
            $"A {takenBy} of the language that the builder started from has the name '{name}'. Give the new one "
            + "another name.",
            cause.Message);
    }
}

using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// What the package of every expression language must do in the same way when it adds its language to the services of
/// an app. A language's test project derives one class from it, and so runs every fact for that language.
/// </summary>
public abstract class LanguageServicesFacts<TLanguage, TOptions, TBuilder>
    where TLanguage : class, IExpressionLanguage
    where TOptions : class
    where TBuilder : class, IExpressionLanguageBuilder
{
    /// <summary>
    /// Gets the name of the language as its messages write it, such as <c>C#</c>.
    /// </summary>
    protected abstract string DisplayName { get; }

    /// <summary>
    /// Gets the functions of the facts, written in the language.
    /// </summary>
    protected abstract LanguageTexts Texts { get; }

    /// <summary>
    /// Gets the class that has the methods which add the language to the services.
    /// </summary>
    protected abstract Type Extensions { get; }

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    private static ServiceProviderOptions Strict { get; } = new()
    {
        ValidateOnBuild = true,
        ValidateScopes = true,
    };

    [Fact]
    public void Add_NoLambda_GivesOneLanguageAndOneEvaluatorToTheWholeApp()
    {
        using ServiceProvider serviceProvider = Add(new ServiceCollection()).BuildServiceProvider(Strict);
        using IServiceScope serviceScope = serviceProvider.CreateScope();

        JsonExpressionEvaluator<TLanguage> evaluator =
            serviceProvider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>();

        Assert.Equal("2", Evaluate(evaluator, "1 + 1"));
        Assert.Same(evaluator, serviceProvider.GetRequiredService<JsonExpressionEvaluator>());
        Assert.Same(evaluator, serviceScope.ServiceProvider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>());
        Assert.Same(evaluator, serviceScope.ServiceProvider.GetRequiredService<JsonExpressionEvaluator>());
        Assert.Same(
            serviceProvider.GetRequiredService<TLanguage>(),
            serviceScope.ServiceProvider.GetRequiredService<TLanguage>());
    }

    [Fact]
    public void Add_EveryMethod_ReturnsTheSameServices()
    {
        ServiceCollection services = new();

        Assert.Same(services, Add(services));
        Assert.Same(services, Add(services, _ => { }));
        Assert.Same(services, Add(services, (_, _) => { }));
        Assert.Same(services, Add(services, _ => { }, (_, _) => { }));
    }

    [Fact]
    public void Add_ConfigureOptions_SetsTheOptionsOfTheLanguage()
    {
        using ServiceProvider withDefaults = Add(new ServiceCollection()).BuildServiceProvider(Strict);
        using ServiceProvider withLimit = Add(
            new ServiceCollection(),
            options => SetMaxResultLength(options, SharedFacts.MaxResultLength)).BuildServiceProvider(Strict);

        Assert.Equal(SharedFacts.LongResult, Evaluate(withDefaults, SharedFacts.LongResult));
        Assert.Throws<JsonExpressionException>(() => Evaluate(withLimit, SharedFacts.LongResult));
    }

    [Fact]
    public void Add_ConfigureBuilder_AddsWhatExpressionsUseAndGetsTheServicesOfTheApp()
    {
        ServiceCollection services = new();
        services.AddSingleton(Texts);

        Add(services, (serviceProvider, builder) => builder.AddFunctions(
            "twice",
            serviceProvider.GetRequiredService<LanguageTexts>().Twice));
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Equal("42", Evaluate(serviceProvider, "twice(21)"));
    }

    [Fact]
    public void Add_ConfigureOptionsAndConfigureBuilder_DoesBoth()
    {
        using ServiceProvider serviceProvider = Add(
            new ServiceCollection(),
            options => SetMaxResultLength(options, SharedFacts.MaxResultLength),
            (_, builder) => builder.AddFunctions("twice", Texts.Twice)).BuildServiceProvider(Strict);

        Assert.Equal("42", Evaluate(serviceProvider, "twice(21)"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(serviceProvider, SharedFacts.LongResult));
    }

    [Fact]
    public void Add_CalledTwice_BuildsOneLanguageFromBothCallsInTheirOrder()
    {
        ServiceCollection services = new();
        List<string> calls = [];

        Add(
            services,
            options =>
            {
                calls.Add("options 1");
                SetMaxResultLength(options, SharedFacts.MaxResultLength);
            },
            (_, builder) =>
            {
                calls.Add("builder 1");
                builder.AddFunctions("twice", Texts.Twice);
            });
        Add(
            services,
            options =>
            {
                calls.Add("options 2");
                SetMaxResultLength(options, SharedFacts.LongResult.Length);
            },
            (_, builder) =>
            {
                calls.Add("builder 2");
                builder.AddFunctions("answer", Texts.Answer);
            });
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Equal("84", Evaluate(serviceProvider, "twice(answer())"));
        Assert.Equal(SharedFacts.LongResult, Evaluate(serviceProvider, SharedFacts.LongResult));
        Assert.Same(
            serviceProvider.GetRequiredService<JsonExpressionEvaluator>(),
            serviceProvider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>());
        Assert.Equal(["options 1", "options 2", "builder 1", "builder 2"], calls);
        Assert.Single(services, service => service.ServiceType == typeof(TLanguage));
        Assert.Single(services, service => service.ServiceType == typeof(JsonExpressionEvaluator<TLanguage>));
        Assert.Single(services, service => service.ServiceType == typeof(JsonExpressionEvaluator));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Add_OptionsThatTheAppConfiguresItself_AreUsedBeforeAndAfterTheCall(bool isConfiguredFirst)
    {
        ServiceCollection services = new();

        if (isConfiguredFirst)
        {
            services.Configure<TOptions>(options => SetMaxResultLength(options, SharedFacts.MaxResultLength));
        }

        Add(services);

        if (!isConfiguredFirst)
        {
            services.Configure<TOptions>(options => SetMaxResultLength(options, SharedFacts.MaxResultLength));
        }

        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Throws<JsonExpressionException>(() => Evaluate(serviceProvider, SharedFacts.LongResult));
    }

    [Fact]
    public void Add_TheInterfaceOfEveryLanguage_IsNotAService()
    {
        using ServiceProvider serviceProvider = Add(new ServiceCollection()).BuildServiceProvider(Strict);

        Assert.Null(serviceProvider.GetService<IExpressionLanguage>());
    }

    [Fact]
    public void Add_EveryMethodWithANullArgument_ThrowsArgumentNullExceptionAndAddsNothing()
    {
        Assert.All(
            Extensions.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly),
            method => Assert.All(
                method.GetParameters(),
                parameter =>
                {
                    ServiceCollection services = new();
                    object?[] arguments = CreateArguments(method, parameter, services);

                    ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => method.Invoke(
                        obj: null,
                        BindingFlags.DoNotWrapExceptions,
                        binder: null,
                        arguments,
                        culture: null));

                    Assert.Equal(parameter.Name, exception.ParamName);
                    Assert.Empty(services);
                }));
    }

    [Fact]
    public void Add_FunctionThatTheLanguageCannotUse_ThrowsEachTimeTheLanguageIsAskedForNotWhenTheAppStarts()
    {
        int builds = 0;
        ServiceCollection services = new();
        Add(services, (_, builder) =>
        {
            builds++;
            builder.AddFunctions("broken", SharedFacts.BrokenText);
        });

        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Equal(0, builds);
        Assert.All(
            (Type[])[typeof(TLanguage), typeof(JsonExpressionEvaluator<TLanguage>), typeof(JsonExpressionEvaluator)],
            service => SharedFacts.ExpectRefused(
                DisplayName,
                SharedFacts.FunctionKind,
                "broken",
                () => serviceProvider.GetRequiredService(service)));
        Assert.Equal(3, builds);
    }

    [Fact]
    public async Task Add_FirstAskedForOnManyThreads_BuildsOneLanguage()
    {
        int builds = 0;
        ServiceCollection services = new();
        Add(services, (_, builder) =>
        {
            Interlocked.Increment(ref builds);
            builder.AddFunctions("twice", Texts.Twice);
        });
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);
        using Barrier barrier = new(Workers.Count);

        JsonExpressionEvaluator[] evaluators = await Task.WhenAll(
            Enumerable.Range(0, Workers.Count).Select(worker => Workers.StartThread(() =>
            {
                barrier.SignalAndWait(TestToken);

                return worker % 2 == 0
                    ? serviceProvider.GetRequiredService<JsonExpressionEvaluator>()
                    : serviceProvider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>();
            })));

        Assert.Equal(1, builds);
        Assert.Single(evaluators.Distinct());
        Assert.Equal("42", Evaluate(evaluators[0], "twice(21)"));
    }

    [Fact]
    public void Add_ServiceWithBothEvaluatorsInItsConstructor_IsCheckedWhenTheServicesAreBuiltAndGetsThem()
    {
        ServiceCollection services = new();
        services.AddScoped<EvaluatorUser>();
        Add(services);

        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);
        using IServiceScope serviceScope = serviceProvider.CreateScope();
        EvaluatorUser user = serviceScope.ServiceProvider.GetRequiredService<EvaluatorUser>();

        Assert.Same(user.OfLanguage, user.OfOnlyLanguage);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Add_LanguageThatTheAppAddsItself_IsUsedAndTheLambdasOfTheCallNeverRun(bool isAddedFirst)
    {
        using ServiceProvider other = Add(new ServiceCollection()).BuildServiceProvider(Strict);
        TLanguage own = other.GetRequiredService<TLanguage>();
        int runs = 0;
        ServiceCollection services = new();

        if (isAddedFirst)
        {
            services.AddSingleton(own);
        }

        Add(services, _ => runs++, (_, _) => runs++);

        if (!isAddedFirst)
        {
            services.AddSingleton(own);
        }

        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Same(own, serviceProvider.GetRequiredService<TLanguage>());
        Assert.Equal("2", Evaluate(serviceProvider, "1 + 1"));
        Assert.Equal(0, runs);
    }

    [Fact]
    public void Add_ConfigureBuilderThatAsksForAScopedService_ThrowsWhenScopesAreValidated()
    {
        ServiceCollection services = new();
        services.AddScoped(_ => Texts);
        Add(services, (serviceProvider, builder) => builder.AddFunctions(
            "twice",
            serviceProvider.GetRequiredService<LanguageTexts>().Twice));
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            serviceProvider.GetRequiredService<JsonExpressionEvaluator>);

        Assert.Contains("scoped service", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_WithALanguageOfAnotherPackage_EachHasItsEvaluatorAndTheOneWithoutALanguageThrowsNamingBoth()
    {
        ServiceCollection services = new();
        Add(services);
        services.AddJsonExpressions(_ => new OtherLanguage());
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            serviceProvider.GetRequiredService<JsonExpressionEvaluator>);

        Assert.Equal(
            "JsonExpressionEvaluator cannot choose between the 2 languages that the services have. Ask for the "
            + $"evaluator of one language: JsonExpressionEvaluator<{typeof(TLanguage).Name}> or "
            + "JsonExpressionEvaluator<OtherLanguage>.",
            exception.Message);
        Assert.Equal("2", Evaluate(serviceProvider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>(), "1 + 1"));
        Assert.Equal(
            "\"1\"",
            Evaluate(serviceProvider.GetRequiredService<JsonExpressionEvaluator<OtherLanguage>>(), "1"));
    }

    // Every language gives the same list, with the names of the parameters, so a method that one package gets and
    // another lacks fails here.
    [Fact]
    public void Extensions_NameNamespaceAndPublicMethods_AreTheSameInEveryLanguage()
    {
        string[] expected =
        [
            "IServiceCollection AddLanguage:Expressions(IServiceCollection services)",
            "IServiceCollection AddLanguage:Expressions(IServiceCollection services, "
                + "Action<IServiceProvider, Language:ExpressionLanguageBuilder> configureBuilder)",
            "IServiceCollection AddLanguage:Expressions(IServiceCollection services, "
                + "Action<Language:ExpressionLanguageOptions> configureOptions)",
            "IServiceCollection AddLanguage:Expressions(IServiceCollection services, "
                + "Action<Language:ExpressionLanguageOptions> configureOptions, "
                + "Action<IServiceProvider, Language:ExpressionLanguageBuilder> configureBuilder)",
        ];

        string languagePrefix = SharedFacts.GetLanguagePrefix<TLanguage>();

        Assert.Equal($"{languagePrefix}ExpressionServiceCollectionExtensions", Extensions.Name);
        Assert.Equal(typeof(JsonExpressionEvaluator).Namespace, Extensions.Namespace);
        Assert.Equal(expected, PublicMembers.Describe(Extensions, languagePrefix));
    }

    /// <summary>
    /// Calls the method of the language's package that has no lambda.
    /// </summary>
    protected abstract IServiceCollection Add(IServiceCollection services);

    /// <summary>
    /// Calls the method of the language's package that sets the options.
    /// </summary>
    protected abstract IServiceCollection Add(IServiceCollection services, Action<TOptions> configureOptions);

    /// <summary>
    /// Calls the method of the language's package that adds what expressions can use.
    /// </summary>
    protected abstract IServiceCollection Add(
        IServiceCollection services,
        Action<IServiceProvider, TBuilder> configureBuilder);

    /// <summary>
    /// Calls the method of the language's package that does both.
    /// </summary>
    protected abstract IServiceCollection Add(
        IServiceCollection services,
        Action<TOptions> configureOptions,
        Action<IServiceProvider, TBuilder> configureBuilder);

    /// <summary>
    /// Sets the language's limit for the length of one result.
    /// </summary>
    protected abstract void SetMaxResultLength(TOptions options, int maxResultLength);

    // What a method takes for each parameter, with null for one of them.
    private static object?[] CreateArguments(MethodInfo method, ParameterInfo nullParameter, ServiceCollection services)
    {
        Dictionary<Type, object> arguments = new()
        {
            [typeof(IServiceCollection)] = services,
            [typeof(Action<TOptions>)] = new Action<TOptions>(_ => { }),
            [typeof(Action<IServiceProvider, TBuilder>)] = new Action<IServiceProvider, TBuilder>((_, _) => { }),
        };

        return [.. method.GetParameters().Select(
            parameter => parameter == nullParameter ? null : arguments[parameter.ParameterType])];
    }

    private static string Evaluate(IServiceProvider serviceProvider, string expression)
    {
        return Evaluate(serviceProvider.GetRequiredService<JsonExpressionEvaluator>(), expression);
    }

    // Gives the result of one expression, written without its marker, as JSON text.
    private static string Evaluate(JsonExpressionEvaluator evaluator, string expression)
    {
        JsonNode? result = evaluator.EvaluateString(
            "${{ " + expression + " }}",
            TestShop.CreateContext(),
            TestToken);

        return result?.ToJsonString() ?? "null";
    }

    private sealed class EvaluatorUser
    {
        public EvaluatorUser(JsonExpressionEvaluator<TLanguage> ofLanguage, JsonExpressionEvaluator ofOnlyLanguage)
        {
            OfLanguage = ofLanguage;
            OfOnlyLanguage = ofOnlyLanguage;
        }

        public JsonExpressionEvaluator<TLanguage> OfLanguage { get; }

        public JsonExpressionEvaluator OfOnlyLanguage { get; }
    }
}

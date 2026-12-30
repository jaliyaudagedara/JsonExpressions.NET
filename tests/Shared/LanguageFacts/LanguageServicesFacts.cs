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
    private const int MaxResultLength = 20;

    // A string that every language writes as longer than MaxResultLength.
    private const string LongResult = "\"0123456789012345678901234567890123456789\"";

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

    // How the names of the language's types start, such as CSharp.
    private static string LanguagePrefix => typeof(TLanguage).Name.Replace(
        "ExpressionLanguage",
        string.Empty,
        StringComparison.Ordinal);

    private static ServiceProviderOptions Strict { get; } = new()
    {
        ValidateOnBuild = true,
        ValidateScopes = true,
    };

    [Fact]
    public void Add_NoLambda_GivesOneLanguageAndOneEvaluatorToTheWholeApp()
    {
        using ServiceProvider provider = Add(new ServiceCollection()).BuildServiceProvider(Strict);
        using IServiceScope scope = provider.CreateScope();

        JsonExpressionEvaluator<TLanguage> evaluator =
            provider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>();

        Assert.Equal("2", Evaluate(evaluator, "1 + 1"));
        Assert.Same(evaluator, provider.GetRequiredService<JsonExpressionEvaluator>());
        Assert.Same(evaluator, scope.ServiceProvider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>());
        Assert.Same(evaluator, scope.ServiceProvider.GetRequiredService<JsonExpressionEvaluator>());
        Assert.Same(
            provider.GetRequiredService<TLanguage>(),
            scope.ServiceProvider.GetRequiredService<TLanguage>());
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
            options => SetMaxResultLength(options, MaxResultLength)).BuildServiceProvider(Strict);

        Assert.Equal(LongResult, Evaluate(withDefaults, LongResult));
        Assert.Throws<JsonExpressionException>(() => Evaluate(withLimit, LongResult));
    }

    [Fact]
    public void Add_ConfigureLanguage_AddsWhatExpressionsUseAndGetsTheServicesOfTheApp()
    {
        ServiceCollection services = new();
        services.AddSingleton(Texts);

        Add(services, (provider, builder) => builder.AddFunctions(
            "twice",
            provider.GetRequiredService<LanguageTexts>().Twice));
        using ServiceProvider provider = services.BuildServiceProvider(Strict);

        Assert.Equal("42", Evaluate(provider, "twice(21)"));
    }

    [Fact]
    public void Add_ConfigureOptionsAndConfigureLanguage_DoesBoth()
    {
        using ServiceProvider provider = Add(
            new ServiceCollection(),
            options => SetMaxResultLength(options, MaxResultLength),
            (_, builder) => builder.AddFunctions("twice", Texts.Twice)).BuildServiceProvider(Strict);

        Assert.Equal("42", Evaluate(provider, "twice(21)"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(provider, LongResult));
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
                SetMaxResultLength(options, MaxResultLength);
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
                SetMaxResultLength(options, LongResult.Length);
            },
            (_, builder) =>
            {
                calls.Add("builder 2");
                builder.AddFunctions("answer", Texts.Answer);
            });
        using ServiceProvider provider = services.BuildServiceProvider(Strict);

        Assert.Equal("84", Evaluate(provider, "twice(answer())"));
        Assert.Equal(LongResult, Evaluate(provider, LongResult));
        Assert.Same(
            provider.GetRequiredService<JsonExpressionEvaluator>(),
            provider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>());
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
            services.Configure<TOptions>(options => SetMaxResultLength(options, MaxResultLength));
        }

        Add(services);

        if (!isConfiguredFirst)
        {
            services.Configure<TOptions>(options => SetMaxResultLength(options, MaxResultLength));
        }

        using ServiceProvider provider = services.BuildServiceProvider(Strict);

        Assert.Throws<JsonExpressionException>(() => Evaluate(provider, LongResult));
    }

    [Fact]
    public void Add_TheInterfaceOfEveryLanguage_IsNotAService()
    {
        using ServiceProvider provider = Add(new ServiceCollection()).BuildServiceProvider(Strict);

        Assert.Null(provider.GetService<IExpressionLanguage>());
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

        using ServiceProvider provider = services.BuildServiceProvider(Strict);

        Assert.Equal(0, builds);
        Assert.All(
            (Type[])[typeof(TLanguage), typeof(JsonExpressionEvaluator<TLanguage>), typeof(JsonExpressionEvaluator)],
            service =>
            {
                InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                    () => provider.GetRequiredService(service));

                Assert.Equal($"{DisplayName} cannot use the function 'broken'.", exception.Message);
            });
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
        using ServiceProvider provider = services.BuildServiceProvider(Strict);
        using Barrier barrier = new(Workers.Count);

        JsonExpressionEvaluator[] evaluators = await Task.WhenAll(
            Enumerable.Range(0, Workers.Count).Select(worker => Workers.StartThread(() =>
            {
                barrier.SignalAndWait(TestToken);

                return worker % 2 == 0
                    ? provider.GetRequiredService<JsonExpressionEvaluator>()
                    : provider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>();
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

        using ServiceProvider provider = services.BuildServiceProvider(Strict);
        using IServiceScope scope = provider.CreateScope();
        EvaluatorUser user = scope.ServiceProvider.GetRequiredService<EvaluatorUser>();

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

        using ServiceProvider provider = services.BuildServiceProvider(Strict);

        Assert.Same(own, provider.GetRequiredService<TLanguage>());
        Assert.Equal("2", Evaluate(provider, "1 + 1"));
        Assert.Equal(0, runs);
    }

    [Fact]
    public void Add_ConfigureLanguageThatAsksForAScopedService_ThrowsWhenScopesAreValidated()
    {
        ServiceCollection services = new();
        services.AddScoped(_ => Texts);
        Add(services, (provider, builder) => builder.AddFunctions(
            "twice",
            provider.GetRequiredService<LanguageTexts>().Twice));
        using ServiceProvider provider = services.BuildServiceProvider(Strict);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            provider.GetRequiredService<JsonExpressionEvaluator>);

        Assert.Contains("scoped service", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_WithALanguageOfAnotherPackage_EachHasItsEvaluatorAndTheOneWithoutALanguageThrowsNamingBoth()
    {
        ServiceCollection services = new();
        Add(services);
        services.AddJsonExpressions(_ => new OtherLanguage());
        using ServiceProvider provider = services.BuildServiceProvider(Strict);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            provider.GetRequiredService<JsonExpressionEvaluator>);

        Assert.Equal(
            "JsonExpressionEvaluator cannot choose between the 2 languages that the services have. Ask for the "
            + $"evaluator of one language: JsonExpressionEvaluator<{typeof(TLanguage).Name}> or "
            + "JsonExpressionEvaluator<OtherLanguage>.",
            exception.Message);
        Assert.Equal("2", Evaluate(provider.GetRequiredService<JsonExpressionEvaluator<TLanguage>>(), "1 + 1"));
        Assert.Equal("\"1\"", Evaluate(provider.GetRequiredService<JsonExpressionEvaluator<OtherLanguage>>(), "1"));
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

        Assert.Equal($"{LanguagePrefix}ExpressionServiceCollectionExtensions", Extensions.Name);
        Assert.Equal(typeof(JsonExpressionEvaluator).Namespace, Extensions.Namespace);
        Assert.Equal(expected, PublicMembers.Describe(Extensions, LanguagePrefix));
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

    private static string Evaluate(IServiceProvider provider, string expression)
    {
        return Evaluate(provider.GetRequiredService<JsonExpressionEvaluator>(), expression);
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

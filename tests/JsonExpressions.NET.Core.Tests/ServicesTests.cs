using JsonExpressions.NET.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ServicesTests
{
    private static ServiceProviderOptions Strict { get; } = new()
    {
        ValidateOnBuild = true,
        ValidateScopes = true,
    };

    [Fact]
    public void AddJsonExpressions_OneLanguage_GivesItsEvaluatorWithAndWithoutTheTypeOfTheLanguage()
    {
        FakeLanguage language = new();
        ServiceCollection services = new();

        IServiceCollection returned = services.AddJsonExpressions(_ => language);
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);
        JsonExpressionEvaluator<FakeLanguage> evaluator =
            serviceProvider.GetRequiredService<JsonExpressionEvaluator<FakeLanguage>>();

        Assert.Same(services, returned);
        Assert.Same(language, serviceProvider.GetRequiredService<FakeLanguage>());
        Assert.Same(evaluator, serviceProvider.GetRequiredService<JsonExpressionEvaluator>());
        Assert.Same(evaluator, serviceProvider.GetRequiredService<JsonExpressionEvaluator<FakeLanguage>>());
        Assert.Equal("<1>", Evaluate(evaluator, "1"));
    }

    [Fact]
    public void AddJsonExpressions_OneLanguage_CreatesItOnceWhenItIsFirstAskedFor()
    {
        int created = 0;
        ServiceCollection services = new();
        services.AddJsonExpressions(_ =>
        {
            created++;

            return new FakeLanguage();
        });

        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Equal(0, created);

        serviceProvider.GetRequiredService<JsonExpressionEvaluator>();
        serviceProvider.GetRequiredService<JsonExpressionEvaluator<FakeLanguage>>();
        serviceProvider.GetRequiredService<FakeLanguage>();

        Assert.Equal(1, created);
    }

    [Fact]
    public void AddJsonExpressions_TwoLanguages_EachHasItsEvaluatorAndTheOneWithoutALanguageThrowsNamingBoth()
    {
        ServiceCollection services = new();
        services.AddJsonExpressions(_ => new FakeLanguage());
        services.AddJsonExpressions(_ => new OtherLanguage());
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            serviceProvider.GetRequiredService<JsonExpressionEvaluator>);

        Assert.Equal(
            "JsonExpressionEvaluator cannot choose between the 2 languages that the services have. Ask for the "
            + "evaluator of one language: JsonExpressionEvaluator<FakeLanguage> or "
            + "JsonExpressionEvaluator<OtherLanguage>.",
            exception.Message);
        Assert.Equal("<1>", Evaluate(serviceProvider.GetRequiredService<JsonExpressionEvaluator<FakeLanguage>>(), "1"));
        Assert.Equal("1", Evaluate(serviceProvider.GetRequiredService<JsonExpressionEvaluator<OtherLanguage>>(), "1"));
    }

    [Fact]
    public void AddJsonExpressions_SameLanguageTwice_KeepsTheFirstAndIsStillOneLanguage()
    {
        FakeLanguage first = new();
        ServiceCollection services = new();
        services.AddJsonExpressions(_ => first);
        int count = services.Count;

        services.AddJsonExpressions(_ => new FakeLanguage());
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Equal(count, services.Count);
        Assert.Same(first, serviceProvider.GetRequiredService<FakeLanguage>());
        Assert.Same(
            serviceProvider.GetRequiredService<JsonExpressionEvaluator<FakeLanguage>>(),
            serviceProvider.GetRequiredService<JsonExpressionEvaluator>());
    }

    [Fact]
    public void AddJsonExpressions_EvaluatorThatTheAppAddedItselfBefore_IsKept()
    {
        JsonExpressionEvaluator own = new(new FakeLanguage());
        ServiceCollection services = new();
        services.AddSingleton(own);

        services.AddJsonExpressions(_ => new FakeLanguage());
        services.AddJsonExpressions(_ => new OtherLanguage());
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Same(own, serviceProvider.GetRequiredService<JsonExpressionEvaluator>());
        Assert.NotSame(own, serviceProvider.GetRequiredService<JsonExpressionEvaluator<FakeLanguage>>());
    }

    [Fact]
    public void AddJsonExpressions_LanguageThatTheAppAddedItselfBefore_IsKept()
    {
        FakeLanguage own = new();
        ServiceCollection services = new();
        services.AddSingleton(own);

        services.AddJsonExpressions(_ => new FakeLanguage());
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Same(own, serviceProvider.GetRequiredService<FakeLanguage>());
        Assert.Equal("<1>", Evaluate(serviceProvider.GetRequiredService<JsonExpressionEvaluator>(), "1"));
        Assert.Equal(["1"], own.Calls);
    }

    [Fact]
    public void AddJsonExpressions_EvaluatorOptionsOfTheApp_AreThoseOfEveryEvaluator()
    {
        ServiceCollection services = new();
        services.AddJsonExpressions(_ => new FakeLanguage());
        services.AddJsonExpressions(_ => new OtherLanguage());
        services.Configure<JsonExpressionEvaluatorOptions>(options => options.MaxOutputLength = 5);
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);
        JsonExpressionEvaluator<FakeLanguage> fake =
            serviceProvider.GetRequiredService<JsonExpressionEvaluator<FakeLanguage>>();
        JsonExpressionEvaluator<OtherLanguage> other =
            serviceProvider.GetRequiredService<JsonExpressionEvaluator<OtherLanguage>>();

        Assert.Equal("<1>", Evaluate(fake, "1"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(fake, "12"));
        Assert.Equal("123", Evaluate(other, "123"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(other, "1234"));
    }

    [Fact]
    public void AddJsonExpressions_EvaluatorOptionThatIsNotAllowed_ThrowsWhenAnEvaluatorIsAskedFor()
    {
        ServiceCollection services = new();
        services.AddJsonExpressions(_ => new FakeLanguage());
        services.Configure<JsonExpressionEvaluatorOptions>(options => options.MaxOutputLength = 0);

        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Throws<ArgumentOutOfRangeException>(serviceProvider.GetRequiredService<JsonExpressionEvaluator>);
        Assert.NotNull(serviceProvider.GetRequiredService<FakeLanguage>());
    }

    [Fact]
    public void AddJsonExpressions_TheInterfaceOfEveryLanguage_IsNotAService()
    {
        ServiceCollection services = new();
        services.AddJsonExpressions(_ => new FakeLanguage());
        using ServiceProvider serviceProvider = services.BuildServiceProvider(Strict);

        Assert.Null(serviceProvider.GetService<IExpressionLanguage>());
    }

    [Fact]
    public void AddJsonExpressions_TheInterfaceOfEveryLanguageAsTheType_ThrowsAndAddsNothing()
    {
        ServiceCollection services = new();

        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => services.AddJsonExpressions<IExpressionLanguage>(_ => new FakeLanguage()));

        Assert.Equal("TLanguage", exception.ParamName);
        Assert.StartsWith(
            "AddJsonExpressions needs the type of the language, as in AddJsonExpressions<MyLanguage>(...), not "
            + "IExpressionLanguage.",
            exception.Message,
            StringComparison.Ordinal);
        Assert.Empty(services);
    }

    [Fact]
    public void AddJsonExpressions_NullArgument_ThrowsArgumentNullExceptionAndAddsNothing()
    {
        ServiceCollection services = new();

        ArgumentNullException noServices = Assert.Throws<ArgumentNullException>(
            () => JsonExpressionServiceCollectionExtensions.AddJsonExpressions(null!, _ => new FakeLanguage()));
        ArgumentNullException noFunction = Assert.Throws<ArgumentNullException>(
            () => services.AddJsonExpressions<FakeLanguage>(null!));

        Assert.Equal("services", noServices.ParamName);
        Assert.Equal("createLanguage", noFunction.ParamName);
        Assert.Empty(services);
    }

    [Fact]
    public void Constructor_OfOneLanguage_IsAnEvaluatorWithTheOptions()
    {
        JsonExpressionEvaluatorOptions options = new()
        {
            MaxOutputLength = 5,
        };

        JsonExpressionEvaluator evaluator = new JsonExpressionEvaluator<FakeLanguage>(new FakeLanguage(), options);

        Assert.Equal("<1>", Evaluate(evaluator, "1"));
        Assert.Throws<JsonExpressionException>(() => Evaluate(evaluator, "12"));
        Assert.Equal("<12>", Evaluate(new JsonExpressionEvaluator<FakeLanguage>(new FakeLanguage()), "12"));
    }

    private static string? Evaluate(JsonExpressionEvaluator evaluator, string expression)
    {
        return TestEvaluator.EvaluateString("${{ " + expression + " }}", evaluator)?.GetValue<string>();
    }
}

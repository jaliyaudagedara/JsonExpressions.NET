namespace JsonExpressions.NET.Tests;

/// <summary>
/// What the fact classes share: the words of the messages that every language uses, and the checks that are the same
/// for a language built from options and for one built from another language.
/// </summary>
internal static class SharedFacts
{
    /// <summary>
    /// Text that is not valid in any language.
    /// </summary>
    public const string BrokenText = "(";

    public const string FunctionKind = "function";

    public const string LibraryKind = "library";

    /// <summary>
    /// A limit for the length of a result.
    /// </summary>
    public const int MaxResultLength = 20;

    /// <summary>
    /// A string that every language writes as longer than <see cref="MaxResultLength"/>.
    /// </summary>
    public const string LongResult = "\"0123456789012345678901234567890123456789\"";

    /// <summary>
    /// Gets names that no function, library or variable can have.
    /// </summary>
    public static TheoryData<string> NamesThatAreNotValid => ["", "1st", "line-total", "line total", "tot\u00e1l"];

    /// <summary>
    /// Gives how the names of the language's types start, such as <c>CSharp</c>.
    /// </summary>
    public static string GetLanguagePrefix<TLanguage>()
        where TLanguage : IExpressionLanguage
    {
        return typeof(TLanguage).Name.Replace("ExpressionLanguage", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// Checks that a build fails and names what the language refuses, and gives the inner exception, which has the
    /// cause.
    /// </summary>
    public static Exception ExpectRefused(string displayName, string kind, string name, Action build)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(build);

        Assert.Equal($"{displayName} cannot use the {kind} '{name}'.", exception.Message);
        Assert.NotNull(exception.InnerException);

        return exception.InnerException;
    }

    /// <summary>
    /// Checks that every expression fails when a variable of the shop's context has the name of a function or a library
    /// of the language. The language cannot know the variables when it is created, so the expression fails, in the
    /// evaluator and without it.
    /// </summary>
    public static void EvaluateExpectingNameUsedTwice(string kind, IExpressionLanguage language)
    {
        ExpressionContext expressionContext = TestShop.CreateContext();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => new JsonExpressionEvaluator(language).EvaluateString(
                "${{ 1 }}",
                expressionContext,
                cancellationToken));
        ArgumentException direct = Assert.Throws<ArgumentException>(
            () => language.Evaluate("1", expressionContext, cancellationToken));

        Assert.Equal("$", exception.Path);
        Assert.Equal(direct.Message, Assert.IsType<ArgumentException>(exception.InnerException).Message);
        Assert.Equal(
            $"The variable 'order' has the name of a {kind} of the language. Give the variable another name.",
            direct.Message);
        Assert.Null(direct.ParamName);
    }
}

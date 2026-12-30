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
    /// Gets names that no function, library or variable can have.
    /// </summary>
    public static TheoryData<string> NamesThatAreNotValid => ["", "1st", "line-total", "line total", "tot\u00e1l"];

    /// <summary>
    /// Checks that every expression fails when a variable of the shop's context has the name of a function or a library
    /// of the language. The language cannot know the variables when it is created, so the expression fails, in the
    /// evaluator and without it.
    /// </summary>
    public static void EvaluateExpectingNameUsedTwice(string kind, IExpressionLanguage language)
    {
        ExpressionContext context = TestShop.CreateContext();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => new JsonExpressionEvaluator(language).EvaluateString("${{ 1 }}", context, cancellationToken));
        ArgumentException direct = Assert.Throws<ArgumentException>(
            () => language.Evaluate("1", context, cancellationToken));

        Assert.Equal("$", exception.Path);
        Assert.Equal(direct.Message, Assert.IsType<ArgumentException>(exception.InnerException).Message);
        Assert.Equal(
            $"The variable 'order' has the name of a {kind} of the language. Give the variable another name.",
            direct.Message);
        Assert.Null(direct.ParamName);
    }
}

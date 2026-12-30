using System.Runtime.CompilerServices;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Builds a <see cref="JavaScriptExpressionLanguage"/> with functions and libraries.
/// </summary>
/// <remarks>
/// A builder is not thread-safe, and it builds one language. To add more after <see cref="Build"/>, start a new builder
/// from the language.
/// </remarks>
public sealed class JavaScriptExpressionLanguageBuilder : IExpressionLanguageBuilder
{
    private readonly JavaScriptExpressionLanguage _language;

    private readonly List<KeyValuePair<string, string>> _functions = [];

    private readonly List<KeyValuePair<string, JavaScriptLibrary>> _libraries = [];

    private JavaScriptExpressionLanguage? _built;

    /// <summary>
    /// Creates a builder with the default options.
    /// </summary>
    public JavaScriptExpressionLanguageBuilder()
        : this(new JavaScriptExpressionLanguage())
    {
    }

    /// <summary>
    /// Creates a builder with options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An option has a value that is not allowed.</exception>
    // The priority makes new(new() { ... }) mean options, which would fit a language too.
    [OverloadResolutionPriority(1)]
    public JavaScriptExpressionLanguageBuilder(JavaScriptExpressionLanguageOptions options)
        : this(new JavaScriptExpressionLanguage(options ?? throw new ArgumentNullException(nameof(options))))
    {
    }

    /// <summary>
    /// Creates a builder that starts with everything a language has.
    /// </summary>
    /// <param name="language">The language. It does not change.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is <see langword="null"/>.</exception>
    public JavaScriptExpressionLanguageBuilder(JavaScriptExpressionLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);

        _language = language;
    }

    /// <summary>
    /// Adds a function. <see cref="Build"/> checks it.
    /// </summary>
    /// <param name="name">The name that expressions call it by.</param>
    /// <param name="text">A JavaScript function, such as <c>value => value * 2</c>.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public JavaScriptExpressionLanguageBuilder AddFunctions(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(text);
        ThrowIfBuilt();

        _functions.Add(new(name, text));

        return this;
    }

    /// <inheritdoc cref="IExpressionLanguageBuilder.AddFunctions(IReadOnlyDictionary{string, string})"/>
    public JavaScriptExpressionLanguageBuilder AddFunctions(IReadOnlyDictionary<string, string> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ThrowIfBuilt();

        _functions.AddRange(functions);

        return this;
    }

    /// <summary>
    /// Adds a library. <see cref="Build"/> checks it.
    /// </summary>
    /// <param name="name">The name that expressions use it by, as in <c>pricing.withTax(order.total)</c>.</param>
    /// <param name="library">The library.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public JavaScriptExpressionLanguageBuilder AddLibraries(string name, JavaScriptLibrary library)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(library);
        ThrowIfBuilt();

        _libraries.Add(new(name, library));

        return this;
    }

    /// <summary>
    /// Adds several libraries. <see cref="Build"/> checks them.
    /// </summary>
    /// <param name="libraries">Each library by its name. The dictionary is copied.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="libraries"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public JavaScriptExpressionLanguageBuilder AddLibraries(IReadOnlyDictionary<string, JavaScriptLibrary> libraries)
    {
        ArgumentNullException.ThrowIfNull(libraries);
        ThrowIfBuilt();

        _libraries.AddRange(libraries);

        return this;
    }

    /// <summary>
    /// Builds the language. Calling it again returns the same language.
    /// </summary>
    /// <returns>The language.</returns>
    /// <exception cref="InvalidOperationException">
    /// A name, a function or a library is not valid. The message names it.
    /// </exception>
    /// <exception cref="InsufficientExecutionStackException">A text is nested too deeply.</exception>
    public JavaScriptExpressionLanguage Build()
    {
        return _built ??= _language.With(
            [.. _functions.OrderBy(function => function.Key, StringComparer.Ordinal)],
            [.. _libraries.OrderBy(library => library.Key, StringComparer.Ordinal)]);
    }

    /// <inheritdoc/>
    IExpressionLanguageBuilder IExpressionLanguageBuilder.AddFunctions(string name, string text)
    {
        return AddFunctions(name, text);
    }

    /// <inheritdoc/>
    IExpressionLanguageBuilder IExpressionLanguageBuilder.AddFunctions(IReadOnlyDictionary<string, string> functions)
    {
        return AddFunctions(functions);
    }

    /// <inheritdoc/>
    IExpressionLanguage IExpressionLanguageBuilder.Build()
    {
        return Build();
    }

    private void ThrowIfBuilt()
    {
        if (_built is not null)
        {
            throw new InvalidOperationException(
                LanguageMessages.BuilderHasBuilt(nameof(JavaScriptExpressionLanguageBuilder)));
        }
    }
}

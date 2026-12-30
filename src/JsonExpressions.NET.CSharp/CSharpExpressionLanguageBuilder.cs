using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using JsonExpressions.NET.CSharp.Functions;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.CSharp;

/// <summary>
/// Builds a <see cref="CSharpExpressionLanguage"/> with functions, libraries, references and usings.
/// </summary>
/// <remarks>
/// A builder is not thread-safe, and it builds one language. To add more after <see cref="Build"/>, start a new builder
/// from the language.
/// </remarks>
public sealed class CSharpExpressionLanguageBuilder : IExpressionLanguageBuilder
{
    private readonly CSharpExpressionLanguage _language;

    private readonly List<CSharpFunction> _functions = [];

    private readonly List<KeyValuePair<string, Type>> _libraries = [];

    private readonly List<Assembly> _references = [];

    private readonly List<string> _usings = [];

    private CSharpExpressionLanguage? _built;

    /// <summary>
    /// Creates a builder with the default options.
    /// </summary>
    [RequiresDynamicCode("Expressions are compiled while the app runs, which Native AOT does not support.")]
    [RequiresUnreferencedCode("An expression can use any type and member, and trimming can remove them.")]
    public CSharpExpressionLanguageBuilder()
        : this(new CSharpExpressionLanguage())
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
    [RequiresDynamicCode("Expressions are compiled while the app runs, which Native AOT does not support.")]
    [RequiresUnreferencedCode("An expression can use any type and member, and trimming can remove them.")]
    public CSharpExpressionLanguageBuilder(CSharpExpressionLanguageOptions options)
        : this(new CSharpExpressionLanguage(options ?? throw new ArgumentNullException(nameof(options))))
    {
    }

    /// <summary>
    /// Creates a builder that starts with everything a language has.
    /// </summary>
    /// <remarks>
    /// A language keeps the ones that it was built from in memory. Start from the language that your app keeps, not
    /// from the one built last.
    /// </remarks>
    /// <param name="language">The language. It does not change.</param>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is <see langword="null"/>.</exception>
    [RequiresDynamicCode("Expressions are compiled while the app runs, which Native AOT does not support.")]
    [RequiresUnreferencedCode("An expression can use any type and member, and trimming can remove them.")]
    public CSharpExpressionLanguageBuilder(CSharpExpressionLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);

        _language = language;
    }

    /// <summary>
    /// Adds a function that is text. <see cref="Build"/> checks it.
    /// </summary>
    /// <remarks>
    /// The text can do anything the app can. Only add text from people you trust.
    /// </remarks>
    /// <param name="name">The name that expressions call it by.</param>
    /// <param name="text">
    /// A C# lambda with the types of its parameters, such as <c>(decimal value) => value * 2</c>.
    /// </param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public CSharpExpressionLanguageBuilder AddFunctions(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(text);
        ThrowIfBuilt();

        _functions.Add(new CSharpFunction(name, text, Delegate: null));

        return this;
    }

    /// <summary>
    /// Adds a function that is a lambda or a method of the app. <see cref="Build"/> checks it.
    /// </summary>
    /// <remarks>
    /// It must be thread-safe: several threads can call it at the same time.
    /// </remarks>
    /// <param name="name">The name that expressions call it by.</param>
    /// <param name="function">
    /// Give the parameters of a lambda a type, as in <c>(decimal value) => value * 2</c>. Cast a method with overloads,
    /// as in <c>(Func&lt;decimal, decimal&gt;)Math.Abs</c>.
    /// </param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public CSharpExpressionLanguageBuilder AddFunctions(string name, Delegate function)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(function);
        ThrowIfBuilt();

        _functions.Add(new CSharpFunction(name, Text: null, function));

        return this;
    }

    /// <summary>
    /// Adds several functions that are text. <see cref="Build"/> checks them.
    /// </summary>
    /// <inheritdoc cref="AddFunctions(string, string)" path="/remarks"/>
    /// <param name="functions">The lambda of each function by its name. The dictionary is copied.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="functions"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public CSharpExpressionLanguageBuilder AddFunctions(IReadOnlyDictionary<string, string> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ThrowIfBuilt();

        _functions.AddRange(functions.Select(
            static function => new CSharpFunction(function.Key, function.Value, Delegate: null)));

        return this;
    }

    /// <summary>
    /// Adds a library: a class that expressions use by a name. <see cref="Build"/> checks it.
    /// </summary>
    /// <remarks>
    /// Its static members must be thread-safe: several threads can use them at the same time.
    /// </remarks>
    /// <param name="name">The name that expressions use it by, as in <c>Pricing.WithTax(order.total)</c>.</param>
    /// <param name="library">The class. It must be public, and not generic.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public CSharpExpressionLanguageBuilder AddLibraries(string name, Type library)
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
    /// <param name="libraries">The class of each library by its name. The dictionary is copied.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="libraries"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public CSharpExpressionLanguageBuilder AddLibraries(IReadOnlyDictionary<string, Type> libraries)
    {
        ArgumentNullException.ThrowIfNull(libraries);
        ThrowIfBuilt();

        _libraries.AddRange(libraries);

        return this;
    }

    /// <summary>
    /// Adds assemblies whose public types expressions can use. <see cref="Build"/> checks them.
    /// </summary>
    /// <param name="references">The assemblies, such as <c>typeof(Order).Assembly</c>.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="references"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public CSharpExpressionLanguageBuilder AddReferences(params Assembly[] references)
    {
        return AddReferences((IEnumerable<Assembly>)references);
    }

    /// <inheritdoc cref="AddReferences(Assembly[])"/>
    public CSharpExpressionLanguageBuilder AddReferences(IEnumerable<Assembly> references)
    {
        ArgumentNullException.ThrowIfNull(references);
        ThrowIfBuilt();

        _references.AddRange(references);

        return this;
    }

    /// <summary>
    /// Adds namespaces whose types need no full name in expressions. <see cref="Build"/> checks them.
    /// </summary>
    /// <param name="usings">The namespaces, such as <c>System.Security.Cryptography</c>.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="usings"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The language is already built.</exception>
    public CSharpExpressionLanguageBuilder AddUsings(params string[] usings)
    {
        return AddUsings((IEnumerable<string>)usings);
    }

    /// <inheritdoc cref="AddUsings(string[])"/>
    public CSharpExpressionLanguageBuilder AddUsings(IEnumerable<string> usings)
    {
        ArgumentNullException.ThrowIfNull(usings);
        ThrowIfBuilt();

        _usings.AddRange(usings);

        return this;
    }

    /// <inheritdoc cref="IExpressionLanguageBuilder.Build"/>
    public CSharpExpressionLanguage Build()
    {
        return _built ??= _language.With(
            _usings,
            _references,
            [.. _functions.OrderBy(function => function.Name, StringComparer.Ordinal)],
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
                LanguageMessages.BuilderHasBuilt(nameof(CSharpExpressionLanguageBuilder)));
        }
    }
}

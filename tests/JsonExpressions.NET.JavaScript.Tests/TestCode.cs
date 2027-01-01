using System.Collections.Immutable;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

/// <summary>
/// The functions and libraries that a test gives to the language, written as one chain. It never changes.
/// </summary>
internal sealed class TestCode
{
    private readonly ImmutableList<KeyValuePair<string, string>> _functions;

    private readonly ImmutableList<KeyValuePair<string, JavaScriptLibrary>> _libraries;

    public TestCode()
        : this([], [])
    {
    }

    private TestCode(
        ImmutableList<KeyValuePair<string, string>> functions,
        ImmutableList<KeyValuePair<string, JavaScriptLibrary>> libraries)
    {
        _functions = functions;
        _libraries = libraries;
    }

    /// <summary>
    /// Gives code with one function or one library that has the text.
    /// </summary>
    public static TestCode Create(string kind, string name, string text)
    {
        return kind == SharedFacts.FunctionKind
            ? new TestCode()
                .WithFunctions(name, text)
            : new TestCode()
                .WithLibraries(name, JavaScriptLibrary.FromText(text));
    }

    public TestCode WithFunctions(string name, string text)
    {
        return new TestCode(_functions.Add(new(name, text)), _libraries);
    }

    public TestCode WithLibraries(string name, JavaScriptLibrary library)
    {
        return new TestCode(_functions, _libraries.Add(new(name, library)));
    }

    /// <summary>
    /// Builds a language with the functions and libraries, from options or from the defaults.
    /// </summary>
    public JavaScriptExpressionLanguage BuildLanguage(JavaScriptExpressionLanguageOptions? options = null)
    {
        return AddTo(new JavaScriptExpressionLanguageBuilder(options ?? new JavaScriptExpressionLanguageOptions()))
            .Build();
    }

    /// <summary>
    /// Builds a language with everything that <paramref name="language"/> has, and the functions and libraries.
    /// </summary>
    public JavaScriptExpressionLanguage BuildLanguage(JavaScriptExpressionLanguage language)
    {
        return AddTo(new JavaScriptExpressionLanguageBuilder(language)).Build();
    }

    private JavaScriptExpressionLanguageBuilder AddTo(JavaScriptExpressionLanguageBuilder builder)
    {
        foreach ((string name, string text) in _functions)
        {
            builder.AddFunctions(name, text);
        }

        foreach ((string name, JavaScriptLibrary library) in _libraries)
        {
            builder.AddLibraries(name, library);
        }

        return builder;
    }
}

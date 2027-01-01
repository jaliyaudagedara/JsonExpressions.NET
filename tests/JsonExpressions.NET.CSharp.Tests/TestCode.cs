using System.Collections.Immutable;
using System.Reflection;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// What a test adds to the builder of a language, written as one chain. It never changes.
/// </summary>
internal sealed class TestCode
{
    private readonly ImmutableList<KeyValuePair<string, object>> _functions;

    private readonly ImmutableList<KeyValuePair<string, Type>> _libraries;

    private readonly ImmutableList<Assembly> _references;

    private readonly ImmutableList<string> _usings;

    public TestCode()
        : this([], [], [], [])
    {
    }

    private TestCode(
        ImmutableList<KeyValuePair<string, object>> functions,
        ImmutableList<KeyValuePair<string, Type>> libraries,
        ImmutableList<Assembly> references,
        ImmutableList<string> usings)
    {
        _functions = functions;
        _libraries = libraries;
        _references = references;
        _usings = usings;
    }

    public TestCode WithFunctions(string name, string text)
    {
        return new TestCode(_functions.Add(new(name, text)), _libraries, _references, _usings);
    }

    public TestCode WithFunctions(string name, Delegate function)
    {
        return new TestCode(_functions.Add(new(name, function)), _libraries, _references, _usings);
    }

    public TestCode WithLibraries(string name, Type library)
    {
        return new TestCode(_functions, _libraries.Add(new(name, library)), _references, _usings);
    }

    public TestCode WithReferences(params Assembly[] references)
    {
        return new TestCode(_functions, _libraries, _references.AddRange(references), _usings);
    }

    public TestCode WithUsings(params string[] usings)
    {
        return new TestCode(_functions, _libraries, _references, _usings.AddRange(usings));
    }

    /// <summary>
    /// Builds a language with all of it.
    /// </summary>
    public CSharpExpressionLanguage BuildLanguage()
    {
        return AddTo(new CSharpExpressionLanguageBuilder()).Build();
    }

    /// <summary>
    /// Builds a language with everything that <paramref name="language"/> has, and all of it.
    /// </summary>
    public CSharpExpressionLanguage BuildLanguage(CSharpExpressionLanguage language)
    {
        return AddTo(new CSharpExpressionLanguageBuilder(language)).Build();
    }

    private CSharpExpressionLanguageBuilder AddTo(CSharpExpressionLanguageBuilder builder)
    {
        foreach ((string name, object function) in _functions)
        {
            if (function is string text)
            {
                builder.AddFunctions(name, text);
            }
            else
            {
                builder.AddFunctions(name, (Delegate)function);
            }
        }

        foreach ((string name, Type library) in _libraries)
        {
            builder.AddLibraries(name, library);
        }

        return builder
            .AddReferences(_references)
            .AddUsings(_usings);
    }
}

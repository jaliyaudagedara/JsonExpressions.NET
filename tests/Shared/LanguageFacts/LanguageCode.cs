using System.Collections.Immutable;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// The functions and libraries that a fact gives to the language under test, by the names its expressions use.
/// </summary>
public sealed class LanguageCode<TLibrary>
{
    private readonly ImmutableSortedDictionary<string, string> _functions;

    private readonly ImmutableSortedDictionary<string, TLibrary> _libraries;

    public LanguageCode()
        : this(
            ImmutableSortedDictionary.Create<string, string>(StringComparer.Ordinal),
            ImmutableSortedDictionary.Create<string, TLibrary>(StringComparer.Ordinal))
    {
    }

    private LanguageCode(
        ImmutableSortedDictionary<string, string> functions,
        ImmutableSortedDictionary<string, TLibrary> libraries)
    {
        _functions = functions;
        _libraries = libraries;
    }

    /// <summary>
    /// Gets the text of each function, by its name.
    /// </summary>
    public IReadOnlyDictionary<string, string> Functions => _functions;

    public IReadOnlyDictionary<string, TLibrary> Libraries => _libraries;

    public LanguageCode<TLibrary> WithFunctions(string name, string text)
    {
        return new LanguageCode<TLibrary>(_functions.Add(name, text), _libraries);
    }

    public LanguageCode<TLibrary> WithLibraries(string name, TLibrary library)
    {
        return new LanguageCode<TLibrary>(_functions, _libraries.Add(name, library));
    }
}

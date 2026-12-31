using System.Collections.Immutable;
using System.Reflection;
using JsonExpressions.NET.CSharp.Compiling;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.CSharp.Libraries;

/// <summary>
/// The libraries of a language, ready for generated code. A library is its class as it is, so nothing is compiled.
/// </summary>
internal sealed class LibraryTypes
{
    public static readonly LibraryTypes None = new([]);

    private readonly ImmutableArray<KeyValuePair<string, Type>> _libraries;

    private LibraryTypes(ImmutableArray<KeyValuePair<string, Type>> libraries)
    {
        _libraries = libraries;
        Names = [.. libraries.Select(library => library.Key)];

        // Each class gets the name of its library. In the generated namespace, that name comes before all others.
        Directives = string.Join(
            '\n',
            libraries.Select(library => $"using @{library.Key} = {TypeNames.Write(library.Value)};"));
    }

    public ImmutableArray<string> Names { get; }

    public string Directives { get; }

    public IEnumerable<Assembly> Assemblies => _libraries.Select(library => library.Value.Assembly);

    /// <summary>
    /// Gives these libraries and more.
    /// </summary>
    /// <exception cref="InvalidOperationException">C# cannot use one of them.</exception>
    public LibraryTypes With(IReadOnlyList<KeyValuePair<string, Type>> libraries)
    {
        if (libraries.Count == 0)
        {
            return this;
        }

        foreach ((string name, Type type) in libraries)
        {
            // A dictionary can give a null library.
            if (type is null)
            {
                throw BuilderErrors.CreateRefusedException(
                    CSharpExpressionLanguage.LanguageName,
                    LanguageMessages.LibraryKind,
                    name,
                    LanguageMessages.LibraryIsNull);
            }

            if (!type.IsVisible || !type.IsTypeDefinition || type.IsGenericTypeDefinition)
            {
                throw BuilderErrors.CreateRefusedException(
                    CSharpExpressionLanguage.LanguageName,
                    LanguageMessages.LibraryKind,
                    name,
                    $"The type '{type}' cannot be a library. Use a public class that is not generic. If it is nested, "
                    + "every class around it must be public too.");
            }
        }

        return new LibraryTypes([.. _libraries, .. libraries]);
    }
}

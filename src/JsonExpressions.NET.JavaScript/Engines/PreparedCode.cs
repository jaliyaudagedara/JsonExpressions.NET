using System.Collections.Frozen;
using Acornima.Ast;
using Jint;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// The parsed functions and libraries of a language. It never changes.
/// </summary>
internal sealed class PreparedCode
{
    private readonly FrozenDictionary<string, string> _kinds;

    private PreparedCode(
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> functions,
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> libraries)
    {
        Functions = functions;
        Libraries = libraries;
        _kinds = functions
            .Select(function => KeyValuePair.Create(function.Key, LanguageMessages.FunctionKind))
            .Concat(libraries.Select(library => KeyValuePair.Create(library.Key, LanguageMessages.LibraryKind)))
            .ToFrozenDictionary(StringComparer.Ordinal);
    }

    public static PreparedCode None { get; } = new([], []);

    public IReadOnlyList<KeyValuePair<string, Prepared<Script>>> Functions { get; }

    public IReadOnlyList<KeyValuePair<string, Prepared<Script>>> Libraries { get; }

    public string? FindKind(string name)
    {
        return _kinds.GetValueOrDefault(name);
    }

    /// <summary>
    /// Checks that variables can have these names. One name means one thing to an expression.
    /// </summary>
    /// <exception cref="ArgumentException">A name is reserved, or a function or a library has it.</exception>
    public void CheckVariableNames(IEnumerable<string> variableNames)
    {
        foreach (string name in variableNames)
        {
            if (ReservedNames.Contains(name))
            {
                throw new ArgumentException(
                    $"The variable name '{name}' is reserved in {JavaScriptExpressionLanguage.LanguageName}. Give the "
                    + "variable another name.");
            }

            if (FindKind(name) is string kind)
            {
                throw new ArgumentException(LanguageMessages.VariableHasNameOf(kind, name));
            }
        }
    }

    public PreparedCode With(
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> functions,
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> libraries)
    {
        return new PreparedCode([.. Functions, .. functions], [.. Libraries, .. libraries]);
    }
}

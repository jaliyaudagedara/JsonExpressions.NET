using System.Collections.Frozen;
using Acornima.Ast;
using Jint;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// The parsed functions and libraries of a language, in the ordinal order of their names. It never changes.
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

    public PreparedCode With(
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> functions,
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> libraries)
    {
        return new PreparedCode(Merge(Functions, functions), Merge(Libraries, libraries));
    }

    private static IReadOnlyList<KeyValuePair<string, Prepared<Script>>> Merge(
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> existing,
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> added)
    {
        if (added.Count == 0)
        {
            return existing;
        }

        KeyValuePair<string, Prepared<Script>>[] merged = [.. existing, .. added];
        Array.Sort(merged, static (left, right) => string.CompareOrdinal(left.Key, right.Key));

        return merged;
    }
}

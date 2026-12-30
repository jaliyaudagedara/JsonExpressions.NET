using System.Diagnostics.CodeAnalysis;

namespace JsonExpressions.NET.Shared;

/// <summary>
/// The names of the functions and libraries of a builder. Each name can be used once.
/// </summary>
/// <param name="language">The language as messages write it, such as <c>C#</c>.</param>
/// <param name="isReserved">Whether the language keeps a name for itself.</param>
/// <param name="findKindInLanguage">What has a name in the language that the builder started from, if anything.</param>
internal sealed class BuilderNames(
    string language,
    Func<string, bool> isReserved,
    Func<string, string?> findKindInLanguage)
{
    private readonly Dictionary<string, string> _kinds = new(StringComparer.Ordinal);

    public bool TryAdd(string kind, string name, [NotNullWhen(false)] out string? problem)
    {
        problem = FindProblem(kind, name);

        if (problem is not null)
        {
            return false;
        }

        _kinds.Add(name, kind);

        return true;
    }

    private string? FindProblem(string kind, string name)
    {
        if (!ExpressionContext.IsValidName(name))
        {
            return LanguageMessages.NameNotValid(name);
        }

        if (isReserved(name))
        {
            return LanguageMessages.NameReserved(language, name);
        }

        if (findKindInLanguage(name) is string kindInLanguage)
        {
            return LanguageMessages.NameTakenInLanguage(kindInLanguage, name);
        }

        return _kinds.TryGetValue(name, out string? kindInBuilder)
            ? LanguageMessages.NameTakenInBuilder(kind, kindInBuilder, name)
            : null;
    }
}

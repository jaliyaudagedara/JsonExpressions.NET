namespace JsonExpressions.NET.Shared;

/// <summary>
/// The names of the functions and libraries of a builder. Each name can be used once.
/// </summary>
internal sealed class BuilderNames
{
    private readonly string _language;

    private readonly Func<string, bool> _isReserved;

    private readonly Func<string, string?> _findKindInLanguage;

    private readonly Dictionary<string, string> _kinds = new(StringComparer.Ordinal);

    /// <param name="language">The language as messages write it, such as <c>C#</c>.</param>
    /// <param name="isReserved">Whether the language keeps a name for itself.</param>
    /// <param name="findKindInLanguage">
    /// What has a name in the language that the builder started from, if anything.
    /// </param>
    public BuilderNames(string language, Func<string, bool> isReserved, Func<string, string?> findKindInLanguage)
    {
        _language = language;
        _isReserved = isReserved;
        _findKindInLanguage = findKindInLanguage;
    }

    /// <exception cref="InvalidOperationException">The name is not valid, reserved or taken.</exception>
    public void Add(string kind, string name)
    {
        if (FindProblem(kind, name) is string problem)
        {
            throw BuilderErrors.CreateRefusedException(_language, kind, name, problem);
        }

        _kinds.Add(name, kind);
    }

    private string? FindProblem(string kind, string name)
    {
        if (!ExpressionContext.IsValidName(name))
        {
            return LanguageMessages.NameNotValid(name);
        }

        if (_isReserved(name))
        {
            return LanguageMessages.NameReserved(_language, name);
        }

        if (_findKindInLanguage(name) is string kindInLanguage)
        {
            return LanguageMessages.NameTakenInLanguage(kindInLanguage, name);
        }

        return _kinds.TryGetValue(name, out string? kindInBuilder)
            ? LanguageMessages.NameTakenInBuilder(kind, kindInBuilder, name)
            : null;
    }
}

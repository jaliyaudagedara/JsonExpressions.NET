namespace JsonExpressions.NET;

/// <summary>
/// Syntax checks on string values, without evaluating anything.
/// </summary>
public static class JsonExpressionSyntax
{
    /// <summary>
    /// Returns whether <paramref name="value"/> contains a <c>${{</c> marker. A malformed marker counts, so a value
    /// that returns <see langword="true"/> can still fail evaluation with a syntax error.
    /// </summary>
    /// <param name="value">A JSON string value, already decoded.</param>
    /// <returns><see langword="true"/> if the value would be evaluated rather than kept as a literal.</returns>
    public static bool ContainsExpression(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value.Contains(TemplateParser.MarkerStart, StringComparison.Ordinal);
    }
}

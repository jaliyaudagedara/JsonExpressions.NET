namespace JsonExpressions.NET;

/// <summary>
/// A run of literal text, or the trimmed expression of one <c>${{ expr }}</c> marker.
/// </summary>
internal readonly record struct StringValueSegment(string Text, bool IsExpression);

using System.Diagnostics.CodeAnalysis;

namespace JsonExpressions.NET;

/// <summary>
/// A marker is not closed, or its expression is empty.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Only the parser of a string value constructs the type, always with a message.")]
internal sealed class InvalidMarkerException : FormatException
{
    public InvalidMarkerException(string message)
        : base(message)
    {
    }
}

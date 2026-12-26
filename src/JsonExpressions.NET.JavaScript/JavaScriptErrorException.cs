using System.Diagnostics.CodeAnalysis;
using Jint;
using Jint.Constraints;
using Jint.Native;
using Jint.Native.Error;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// JavaScript code (an expression, or a function or library in the context) threw an error or another value, gave a
/// <c>Promise</c> that was rejected, or recursed past
/// <see cref="JavaScriptExpressionLanguageOptions.MaxRecursionDepth"/>.
/// </summary>
/// <remarks>
/// The message is the JavaScript error's message, or for a rejected <c>Promise</c>, Jint's message
/// <c>Promise was rejected with value ...</c>. It is cut to 1,024 characters and marked <c>... (truncated)</c> when
/// it was longer, and it can still contain text and data values from the expression's author. Recursion past the
/// limit gives a <c>RangeError</c> with a fixed message. Jint's own exception is not kept, because it holds the whole
/// thrown value or the whole call stack.
/// </remarks>
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Only the JavaScript language constructs the type, always from a thrown JavaScript value.")]
public sealed class JavaScriptErrorException : Exception
{
    private const int MaxTextLength = 1024;

    private const string TruncationMarker = "... (truncated)";

    private static readonly JsString _nameProperty = new("name");

    private JavaScriptErrorException(string? errorName, string message)
        : base(message)
    {
        ErrorName = errorName;
    }

    /// <summary>
    /// Gets the name of the JavaScript error, such as <c>TypeError</c>, <c>ReferenceError</c> or
    /// <c>SyntaxError</c>. A longer name than 1,024 characters is cut and marked like the message, so it can be
    /// 1,024 characters plus the marker. It is <see langword="null"/> when the thrown value is not an <c>Error</c>
    /// object, or its <c>name</c> is not a string or cannot be read.
    /// </summary>
    public string? ErrorName { get; }

    // Reading the error's name can run a getter. A time limit or cancellation that stops the getter only leaves the
    // name unknown, so both are checked again here.
    internal static JavaScriptErrorException Create(
        JsValue thrownValue,
        string message,
        OperationDeadlineConstraint deadline)
    {
        JavaScriptErrorException error = Create(ReadErrorName(thrownValue), message);
        deadline.Check();

        return error;
    }

    internal static JavaScriptErrorException Create(string? errorName, string message)
    {
        return new JavaScriptErrorException(errorName, Truncate(message));
    }

    // Reading name can run a getter. The engine's limits still apply to it, and if it fails the name is unknown.
    private static string? ReadErrorName(JsValue thrownValue)
    {
        if (thrownValue is not ErrorInstance error)
        {
            return null;
        }

        try
        {
            JsValue name = error.Get(_nameProperty);

            return name.IsString() ? Truncate(name.ToString()) : null;
        }
        catch (Exception exception) when (exception is JintException or TimeoutException)
        {
            return null;
        }
    }

    private static string Truncate(string text)
    {
        if (text.Length <= MaxTextLength)
        {
            return text;
        }

        int length = char.IsHighSurrogate(text[MaxTextLength - 1]) ? MaxTextLength - 1 : MaxTextLength;

        return string.Concat(text.AsSpan(0, length), TruncationMarker);
    }
}

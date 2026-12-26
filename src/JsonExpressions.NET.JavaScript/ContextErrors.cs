using Jint.Constraints;
using Jint.Runtime;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Creates the exceptions for context entries that JavaScript cannot use.
/// </summary>
internal static class ContextErrors
{
    public static ArgumentException CreateCannotBindException(string kind, string name, Exception? innerException)
    {
        return new ArgumentException($"The context {kind} '{name}' cannot be given to JavaScript.", innerException);
    }

    // Jint's exception is not kept, because it holds the whole thrown value.
    public static ArgumentException CreateCannotBindException(
        string kind,
        string name,
        JavaScriptException exception,
        OperationDeadlineConstraint deadline)
    {
        return CreateCannotBindException(
            kind,
            name,
            JavaScriptErrorException.Create(exception.Error, exception.Message, deadline));
    }
}

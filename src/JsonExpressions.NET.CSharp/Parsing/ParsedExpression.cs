using System.Collections.Frozen;
using JsonExpressions.NET.CSharp.Compiling;

namespace JsonExpressions.NET.CSharp.Parsing;

/// <summary>
/// The text of an expression or of a function, or the error that prevents using it.
/// </summary>
internal sealed record ParsedExpression(
    string Text,
    bool HasStatements,
    FrozenSet<string> Identifiers,
    FrozenSet<string> PropertyNames,
    CompileError? Error);

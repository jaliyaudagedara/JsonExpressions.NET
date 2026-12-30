using System.Collections.Frozen;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// The names that JavaScript keeps for itself.
/// </summary>
internal static class ReservedNames
{
    private static readonly FrozenSet<string> _names = FrozenSet.Create(
        StringComparer.Ordinal,

        // Always read as JavaScript's own value, so the variable would be silently ignored
        "this", "true", "false", "null", "undefined", "NaN", "Infinity",

        // Sets the global object's prototype instead of a variable
        "__proto__",

        // Followed by a property, such as class.x, a syntax error, so the variable could not be read that way
        "break", "case", "catch", "class", "const", "continue", "debugger", "default", "delete", "do", "else",
        "enum", "export", "extends", "finally", "for", "function", "if", "import", "in", "instanceof", "new",
        "return", "super", "switch", "throw", "try", "typeof", "var", "void", "while", "with");

    public static bool Contains(string name)
    {
        return _names.Contains(name);
    }
}

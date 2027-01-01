using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// How this package reads and writes JSON with System.Text.Json.
/// </summary>
internal static class JsonOptions
{
    /// <summary>
    /// For <see cref="JsonExpressionValueExtensions.To"/>. An app's own class has PascalCase properties, and most JSON
    /// is camelCase.
    /// </summary>
    public static readonly JsonSerializerOptions Read = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new BigIntegerConverter(),
        },
    };

    /// <summary>
    /// For results and text, not for reading. It escapes only what JSON requires, as JsonExpressions.NET.Core does.
    /// </summary>
    public static readonly JsonSerializerOptions Write = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,

        // One more than the writer of a result allows. System.Text.Json compares the depth with this before it writes
        // any value, also a number, so with the same limit it would refuse a value inside the last level.
        MaxDepth = JsonLimits.MaxDepth + 1,
        Converters =
        {
            new ResultConverter(),
            new BigIntegerConverter(),
        },
    };

    /// <summary>
    /// For an enum as a property name. System.Text.Json writes the name there, and the number everywhere else.
    /// </summary>
    public static readonly JsonSerializerOptions EnumNames = new()
    {
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };
}

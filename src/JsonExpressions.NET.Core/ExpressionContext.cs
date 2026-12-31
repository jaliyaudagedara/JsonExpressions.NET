using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET;

/// <summary>
/// The variables that expressions can read. A context never changes.
/// </summary>
/// <remarks>
/// The values are not copied. Do not change a node after you give it to a context.
/// </remarks>
public sealed class ExpressionContext
{
    private static readonly ImmutableDictionary<string, JsonNode?> _noVariables =
        ImmutableDictionary.Create<string, JsonNode?>(StringComparer.Ordinal);

    private readonly ImmutableDictionary<string, JsonNode?> _variables;

    /// <summary>
    /// Creates a context without variables.
    /// </summary>
    public ExpressionContext()
        : this(_noVariables)
    {
    }

    private ExpressionContext(ImmutableDictionary<string, JsonNode?> variables)
    {
        _variables = variables;
    }

    /// <summary>
    /// Gets the value of each variable by its name. Names are case-sensitive.
    /// </summary>
    public IReadOnlyDictionary<string, JsonNode?> Variables => _variables;

    /// <summary>
    /// Returns a new context with this variable added from JSON text, or replaced if the name exists already.
    /// </summary>
    /// <param name="name">
    /// The letters A to Z and a to z, digits and <c>_</c>. It can't start with a digit.
    /// </param>
    /// <param name="json">The value as JSON text. For other text, use <see cref="WithString"/>.</param>
    /// <returns>A new context.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="name"/> or <paramref name="json"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not valid.</exception>
    /// <exception cref="JsonException">
    /// The text is not valid JSON, has the same property name twice in an object, or is nested more than 64 levels deep.
    /// </exception>
    public ExpressionContext WithJson(string name, [StringSyntax(StringSyntaxAttribute.Json)] string json)
    {
        ThrowIfInvalidName(name);
        ArgumentNullException.ThrowIfNull(json);

        return WithNode(name, JsonText.Parse(json));
    }

    /// <summary>
    /// Returns a new context with this node added, or replaced if the name exists already.
    /// </summary>
    /// <param name="name">
    /// The letters A to Z and a to z, digits and <c>_</c>. It can't start with a digit.
    /// </param>
    /// <param name="node">
    /// The node. A number, a boolean or a date works too. For JSON text, use <see cref="WithJson"/>.
    /// </param>
    /// <returns>A new context.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> is not valid, or <paramref name="node"/> is <c>NaN</c> or infinite.
    /// </exception>
    public ExpressionContext WithNode(string name, JsonNode? node)
    {
        ThrowIfInvalidName(name);
        ThrowIfNotAJsonNumber(name, node);

        return new ExpressionContext(_variables.SetItem(name, node));
    }

    /// <summary>
    /// Returns a new context with this text added, or replaced if the name exists already.
    /// </summary>
    /// <param name="name">
    /// The letters A to Z and a to z, digits and <c>_</c>. It can't start with a digit.
    /// </param>
    /// <param name="value">The text. It is not read as JSON: for JSON text, use <see cref="WithJson"/>.</param>
    /// <returns>A new context.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not valid.</exception>
    public ExpressionContext WithString(string name, string? value)
    {
        return WithNode(name, JsonValue.Create(value));
    }

    /// <summary>
    /// Returns whether a variable, a function or a library can have this name. A language can still refuse it, for
    /// example because the name is a keyword.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> if the name is valid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public static bool IsValidName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return name.Length > 0
            && !char.IsAsciiDigit(name[0])
            && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
    }

    private static void ThrowIfInvalidName(string name)
    {
        if (!IsValidName(name))
        {
            throw new ArgumentException(LanguageMessages.NameNotValid(name), nameof(name));
        }
    }

    private static void ThrowIfNotAJsonNumber(string name, JsonNode? node)
    {
        // A number that was read from JSON is valid, also when a double can't hold it, as in 1e999.
        if (node is not JsonValue value || value.TryGetValue(out JsonElement _))
        {
            return;
        }

        if (value.TryGetValue(out float single))
        {
            ThrowIfNotFinite(name, single, nameof(node));
        }
        else if (value.TryGetValue(out double number))
        {
            ThrowIfNotFinite(name, number, nameof(node));
        }
    }

    private static void ThrowIfNotFinite(string name, double number, string parameterName)
    {
        if (!double.IsFinite(number))
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The variable '{name}' is {number}, and JSON has no such number."),
                parameterName);
        }
    }
}

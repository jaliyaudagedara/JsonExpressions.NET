using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// The named data that expressions can read. Instances are immutable: <see cref="WithData"/> returns a new
/// context.
/// </summary>
public sealed class ExpressionContext
{
    private readonly ImmutableDictionary<string, JsonNode?> _data;

    /// <summary>
    /// Initializes an empty context.
    /// </summary>
    public ExpressionContext()
        : this(ImmutableDictionary.Create<string, JsonNode?>(StringComparer.Ordinal))
    {
    }

    private ExpressionContext(ImmutableDictionary<string, JsonNode?> data)
    {
        _data = data;
    }

    /// <summary>
    /// Gets the data by name. Names are case-sensitive.
    /// </summary>
    public IReadOnlyDictionary<string, JsonNode?> Data => _data;

    /// <summary>
    /// Returns a new context with <paramref name="value"/> stored under <paramref name="name"/>, replacing any
    /// earlier value with that name.
    /// </summary>
    /// <param name="name">
    /// The name expressions use to read the value: an ASCII letter or <c>_</c>, followed by ASCII letters,
    /// digits or <c>_</c>. A language can refuse a name it cannot use, when it evaluates an expression.
    /// </param>
    /// <param name="value">The data. It is read, never changed.</param>
    /// <returns>A new context; this one is unchanged.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a valid name.</exception>
    public ExpressionContext WithData(string name, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (!IsValidName(name))
        {
            throw new ArgumentException(
                $"'{name}' is not a valid context name. Use an ASCII letter or '_', followed by ASCII letters, digits "
                + "or '_'.",
                nameof(name));
        }

        return new ExpressionContext(_data.SetItem(name, value));
    }

    private static bool IsValidName(string name)
    {
        if (name.Length == 0 || char.IsAsciiDigit(name[0]))
        {
            return false;
        }

        foreach (char character in name)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character != '_')
            {
                return false;
            }
        }

        return true;
    }
}

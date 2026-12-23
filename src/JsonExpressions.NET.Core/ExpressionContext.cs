using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// The named data that expressions can read. The set of names and values is immutable: <see cref="WithData"/>
/// returns a new context. The nodes are not copied, so do not change them while an evaluation is running.
/// </summary>
public sealed class ExpressionContext
{
    /// <summary>
    /// Initializes an empty context.
    /// </summary>
    public ExpressionContext()
    {
    }

    /// <summary>
    /// Initializes a context from existing data. Each entry becomes a name, so a <see cref="JsonObject"/> gives
    /// one name per property.
    /// </summary>
    /// <param name="data">
    /// The names and their data. Names follow the same rule as in <see cref="WithData"/>. The entries are copied,
    /// so later changes to the collection are not seen. The nodes are kept by reference, not copied, and evaluation
    /// never changes them.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// A name in <paramref name="data"/> is <see langword="null"/>, is not valid or appears more than once.
    /// </exception>
    public ExpressionContext(IEnumerable<KeyValuePair<string, JsonNode?>> data)
    {
        ArgumentNullException.ThrowIfNull(data);

        ImmutableDictionary<string, JsonNode?>.Builder entries = Entries.ToBuilder();

        foreach ((string name, JsonNode? value) in data)
        {
            if (name is null)
            {
                throw new ArgumentException("A context name cannot be null.", nameof(data));
            }

            ThrowIfInvalidName(name, nameof(data));

            if (!entries.TryAdd(name, value))
            {
                throw new ArgumentException($"The context name '{name}' appears more than once.", nameof(data));
            }
        }

        Entries = entries.ToImmutable();
    }

    /// <summary>
    /// Gets the data by name. Names are case-sensitive.
    /// </summary>
    public IReadOnlyDictionary<string, JsonNode?> Data => Entries;

    private ImmutableDictionary<string, JsonNode?> Entries { get; init; } =
        ImmutableDictionary.Create<string, JsonNode?>(StringComparer.Ordinal);

    /// <summary>
    /// Returns a new context with <paramref name="value"/> stored under <paramref name="name"/>, replacing any
    /// earlier value with that name.
    /// </summary>
    /// <param name="name">
    /// The name expressions use to read the value: an ASCII letter or <c>_</c>, followed by ASCII letters,
    /// digits or <c>_</c>. A language can refuse a name it cannot use, when it evaluates an expression.
    /// </param>
    /// <param name="value">The data. It is kept by reference, not copied, and evaluation never changes it.</param>
    /// <returns>A new context; this one is unchanged.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a valid name.</exception>
    public ExpressionContext WithData(string name, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ThrowIfInvalidName(name, nameof(name));

        return new ExpressionContext
        {
            Entries = Entries.SetItem(name, value),
        };
    }

    private static void ThrowIfInvalidName(string name, string parameterName)
    {
        if (!IsValidName(name))
        {
            throw new ArgumentException(
                $"'{name}' is not a valid context name. Use an ASCII letter or '_', followed by ASCII letters, digits "
                + "or '_'.",
                parameterName);
        }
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

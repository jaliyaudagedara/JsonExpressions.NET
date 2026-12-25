using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// The named data that expressions can read and the named functions they can call. The context is immutable:
/// <see cref="WithData"/> and <see cref="WithFunction"/> return a new one. The nodes are not copied, so do not change
/// them while an evaluation is running.
/// </summary>
public sealed class ExpressionContext
{
    private static readonly ImmutableDictionary<string, JsonNode?> _noData =
        ImmutableDictionary.Create<string, JsonNode?>(StringComparer.Ordinal);

    // Sorted, so that a language creates the functions in the same order in every process.
    private static readonly ImmutableSortedDictionary<string, ExpressionFunction> _noFunctions =
        ImmutableSortedDictionary.Create<string, ExpressionFunction>(StringComparer.Ordinal);

    private readonly ImmutableDictionary<string, JsonNode?> _data;

    private readonly ImmutableSortedDictionary<string, ExpressionFunction> _functions;

    /// <summary>
    /// Initializes an empty context.
    /// </summary>
    public ExpressionContext()
        : this(_noData, _noFunctions)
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
        : this(CopyData(data), _noFunctions)
    {
    }

    private ExpressionContext(
        ImmutableDictionary<string, JsonNode?> data,
        ImmutableSortedDictionary<string, ExpressionFunction> functions)
    {
        _data = data;
        _functions = functions;
    }

    /// <summary>
    /// Gets the data by name. Names are case-sensitive.
    /// </summary>
    public IReadOnlyDictionary<string, JsonNode?> Data => _data;

    /// <summary>
    /// Gets the functions by name, for languages. Names are case-sensitive, and the functions are in ordinal name order.
    /// </summary>
    public IReadOnlyDictionary<string, ExpressionFunction> Functions => _functions;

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
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> is not a valid name, or this context has a function with that name.
    /// </exception>
    public ExpressionContext WithData(string name, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ThrowIfInvalidName(name, nameof(name));

        if (_functions.ContainsKey(name))
        {
            throw new ArgumentException(
                $"The context already has a function named '{name}'. Give the data another name.",
                nameof(name));
        }

        return new ExpressionContext(_data.SetItem(name, value), _functions);
    }

    /// <summary>
    /// Returns a new context with a function that expressions can call as <paramref name="name"/>, replacing any
    /// earlier function with that name.
    /// </summary>
    /// <param name="name">
    /// The name expressions use to call the function. It follows the same rule as in <see cref="WithData"/>.
    /// </param>
    /// <param name="source">
    /// The function, written in the evaluator's expression language, such as <c>value => value * 2</c> in JavaScript.
    /// The language checks it when it evaluates an expression. It is trusted code, so never build it from user input.
    /// </param>
    /// <returns>A new context; this one is unchanged.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="name"/> or <paramref name="source"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> is not a valid name, this context has data with that name, or
    /// <paramref name="source"/> is empty or white space.
    /// </exception>
    public ExpressionContext WithFunction(string name, string source)
    {
        ArgumentNullException.ThrowIfNull(name);
        ThrowIfInvalidName(name, nameof(name));
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        if (_data.ContainsKey(name))
        {
            throw new ArgumentException(
                $"The context already has data named '{name}'. Give the function another name.",
                nameof(name));
        }

        return new ExpressionContext(_data, _functions.SetItem(name, new ExpressionFunction(source)));
    }

    private static ImmutableDictionary<string, JsonNode?> CopyData(IEnumerable<KeyValuePair<string, JsonNode?>> data)
    {
        ArgumentNullException.ThrowIfNull(data);

        ImmutableDictionary<string, JsonNode?>.Builder entries = _noData.ToBuilder();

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

        return entries.ToImmutable();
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

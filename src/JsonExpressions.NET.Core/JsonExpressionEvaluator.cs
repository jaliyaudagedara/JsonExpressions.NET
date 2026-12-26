using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET;

/// <summary>
/// Evaluates the <c>${{ expr }}</c> markers in the string values of a JSON document, or in one string value.
/// </summary>
/// <remarks>
/// <para>
/// A string that is exactly one marker is replaced by the expression's result, keeping its type. A string with
/// markers among other text becomes a string with each marker replaced by its result as text. Every other value,
/// and every property name, is copied unchanged. Results are never scanned for markers again.
/// </para>
/// <para>The evaluator is immutable and safe to share between threads.</para>
/// </remarks>
public sealed class JsonExpressionEvaluator
{
    // The longest delay CancellationTokenSource.CancelAfter accepts.
    private const long MaxDocumentTimeoutMilliseconds = uint.MaxValue - 1;

    private readonly IExpressionLanguage _language;
    private readonly string _languageName;
    private readonly TimeSpan _documentTimeout;
    private readonly int _maxOutputLength;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonExpressionEvaluator"/> class.
    /// </summary>
    /// <param name="language">The language that evaluates each expression.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <exception cref="ArgumentException">
    /// The <see cref="IExpressionLanguage.Name"/> of <paramref name="language"/> is null or white space.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="JsonExpressionEvaluatorOptions.DocumentTimeout"/> is not positive and not
    /// <see cref="Timeout.InfiniteTimeSpan"/>, or is longer than about 49 days, or
    /// <see cref="JsonExpressionEvaluatorOptions.MaxOutputLength"/> is not positive.
    /// </exception>
    public JsonExpressionEvaluator(IExpressionLanguage language, JsonExpressionEvaluatorOptions? options = null)
        : this(language, options, TimeProvider.System)
    {
    }

    // The time provider measures elapsed time only; the cancellation timer is always the system's.
    internal JsonExpressionEvaluator(
        IExpressionLanguage language,
        JsonExpressionEvaluatorOptions? options,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(language);

        string languageName = language.Name;

        if (string.IsNullOrWhiteSpace(languageName))
        {
            throw new ArgumentException("The language's Name must not be null or white space.", nameof(language));
        }

        options ??= new JsonExpressionEvaluatorOptions();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxOutputLength);

        TimeSpan documentTimeout = options.DocumentTimeout;
        bool isInRange = documentTimeout > TimeSpan.Zero
            && documentTimeout.TotalMilliseconds <= MaxDocumentTimeoutMilliseconds;

        if (!isInRange && documentTimeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                documentTimeout,
                "DocumentTimeout must be positive and at most about 49 days, or Timeout.InfiniteTimeSpan.");
        }

        _language = language;
        _languageName = languageName;
        _documentTimeout = documentTimeout;
        _maxOutputLength = options.MaxOutputLength;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Evaluates every expression in <paramref name="node"/>.
    /// </summary>
    /// <param name="node">
    /// The document. It is never changed. A C# string converts to <see cref="JsonNode"/> and is then one string
    /// value, not JSON text. A tree with duplicate property names is rejected by System.Text.Json with
    /// <see cref="ArgumentException"/>.
    /// </param>
    /// <param name="context">The named data, functions and libraries the expressions can use.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>
    /// A new document, or <see langword="null"/> when <paramref name="node"/> is <see langword="null"/> or is one
    /// marker whose result is <see langword="null"/>.
    /// </returns>
    /// <exception cref="JsonException">
    /// <paramref name="node"/> is nested more than 64 levels deep, has a string value or property name that
    /// cannot be decoded, such as one holding an unpaired surrogate escape, or has a <see cref="JsonValue"/> that
    /// wraps a .NET object written as a JSON object or array. <see cref="JsonException.Path"/> is the path of that
    /// value, or of the object that holds the name.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="context"/> has a function or a library that the language does not support.
    /// </exception>
    /// <exception cref="JsonExpressionException">
    /// An expression has invalid syntax, the language failed, the timeout elapsed, or the output passed
    /// <see cref="JsonExpressionEvaluatorOptions.MaxOutputLength"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateNode(
        JsonNode? node,
        ExpressionContext context,
        CancellationToken cancellationToken = default)
    {
        ThrowIfInvalidContext(context);

        return EvaluateDocument(node, context, cancellationToken);
    }

    /// <summary>
    /// Parses <paramref name="json"/> and evaluates every expression in it.
    /// </summary>
    /// <param name="json">
    /// The document as JSON text. A root value such as <c>42</c> is valid JSON, and gives a number. For one string
    /// value that is not JSON text, use <see cref="EvaluateString"/>.
    /// </param>
    /// <param name="context">The named data, functions and libraries the expressions can use.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>
    /// A new document, or <see langword="null"/> when <paramref name="json"/> is the JSON literal <c>null</c> or one
    /// marker whose result is <see langword="null"/>.
    /// </returns>
    /// <exception cref="JsonException">
    /// <paramref name="json"/> is not valid JSON, is nested more than 64 levels deep, or has a string value or
    /// property name that cannot be decoded, such as one holding an unpaired surrogate escape.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="context"/> has a function or a library that the language does not support.
    /// </exception>
    /// <exception cref="JsonExpressionException">
    /// An expression has invalid syntax, the language failed, the timeout elapsed, or the output passed
    /// <see cref="JsonExpressionEvaluatorOptions.MaxOutputLength"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateJson(
        [StringSyntax(StringSyntaxAttribute.Json)] string json,
        ExpressionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        ThrowIfInvalidContext(context);
        cancellationToken.ThrowIfCancellationRequested();

        JsonDocumentOptions documentOptions = new()
        {
            AllowDuplicateProperties = false,
        };

        JsonNode? document;
        try
        {
            document = JsonNode.Parse(json, documentOptions: documentOptions);
        }
        catch (InvalidOperationException exception)
        {
            // The duplicate-name check decodes every property name, and gives no location for one that fails.
            throw CreateNotDecodableException("A property name in the JSON", path: null, exception);
        }

        return EvaluateDocument(document, context, cancellationToken);
    }

    /// <summary>
    /// Evaluates every expression in one string value, as if it were a string inside a document.
    /// </summary>
    /// <param name="value">The string value. It is never read as JSON.</param>
    /// <param name="context">The named data, functions and libraries the expressions can use.</param>
    /// <param name="cancellationToken">Cancels the evaluation.</param>
    /// <returns>
    /// The expression's result with its type, which can be <see langword="null"/>, when <paramref name="value"/> is
    /// exactly one marker; otherwise a string.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="context"/> has a function or a library that the language does not support.
    /// </exception>
    /// <exception cref="JsonExpressionException">
    /// An expression has invalid syntax, the language failed, the timeout elapsed, or the output passed
    /// <see cref="JsonExpressionEvaluatorOptions.MaxOutputLength"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public JsonNode? EvaluateString(
        string value,
        ExpressionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        return EvaluateNode(JsonValue.Create(value), context, cancellationToken);
    }

    private void ThrowIfInvalidContext(ExpressionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ThrowIfUnsupported(context.Functions, _language.SupportsFunction, "function", nameof(context));
        ThrowIfUnsupported(context.Libraries, _language.SupportsLibrary, "library", nameof(context));
    }

    private void ThrowIfUnsupported<T>(
        IReadOnlyDictionary<string, T> entries,
        Func<T, bool> isSupported,
        string kind,
        string parameterName)
    {
        foreach ((string name, T entry) in entries)
        {
            if (!isSupported(entry))
            {
                throw new ArgumentException(
                    $"The '{_languageName}' language does not support the context {kind} '{name}'.",
                    parameterName);
            }
        }
    }

    private JsonNode? EvaluateDocument(
        JsonNode? document,
        ExpressionContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(_documentTimeout);

        DocumentEvaluation evaluation = new(this, context, cancellationToken, timeoutSource.Token);

        return evaluation.EvaluateNode(document);
    }

    private static JsonException CreateNotDecodableException(
        string subject,
        string? path,
        InvalidOperationException exception)
    {
        string location = path is null ? string.Empty : $" at '{path}'";

        return new JsonException(
            $"{subject}{location} cannot be decoded, for example because it holds an unpaired surrogate.",
            path,
            lineNumber: null,
            bytePositionInLine: null,
            exception);
    }

    /// <summary>
    /// One walk over one document, holding what every step of the walk needs.
    /// </summary>
    private sealed class DocumentEvaluation
    {
        private readonly JsonExpressionEvaluator _evaluator;
        private readonly ExpressionContext _context;
        private readonly CancellationToken _callerToken;
        private readonly CancellationToken _evaluationToken;
        private readonly WalkPath _path = new();
        private readonly long _startTimestamp;
        private long _outputLength;

        public DocumentEvaluation(
            JsonExpressionEvaluator evaluator,
            ExpressionContext context,
            CancellationToken callerToken,
            CancellationToken evaluationToken)
        {
            _evaluator = evaluator;
            _context = context;
            _callerToken = callerToken;
            _evaluationToken = evaluationToken;
            _startTimestamp = evaluator._timeProvider.GetTimestamp();
        }

        public JsonNode? EvaluateNode(JsonNode? node)
        {
            if (_path.Depth == JsonText.MaxDepth && node is JsonObject or JsonArray)
            {
                throw CreateInvalidValueException($"is nested more than {JsonText.MaxDepth} levels deep.");
            }

            return node switch
            {
                null => null,
                JsonObject jsonObject => EvaluateObject(jsonObject),
                JsonArray jsonArray => EvaluateArray(jsonArray),
                JsonValue jsonValue when TryGetString(jsonValue, out string? value)
                    && JsonExpressionSyntax.ContainsExpression(value) => EvaluateTemplate(value),
                JsonValue jsonValue when jsonValue.GetValueKind() is JsonValueKind.Object or JsonValueKind.Array
                    => throw CreateInvalidValueException(
                        "wraps a .NET object that is written as a JSON object or array, so markers in it cannot be "
                        + "evaluated. Build it with JsonSerializer.SerializeToNode instead."),
                _ => node.DeepClone(),
            };
        }

        private JsonObject EvaluateObject(JsonObject source)
        {
            JsonObject result = new(source.Options);
            using IEnumerator<KeyValuePair<string, JsonNode?>> properties = ReadProperties(source);
            while (properties.MoveNext())
            {
                (string name, JsonNode? value) = properties.Current;
                _path.Enter(name);
                result.Add(name, EvaluateNode(value));
                _path.Leave();
            }

            return result;
        }

        private JsonArray EvaluateArray(JsonArray source)
        {
            JsonArray result = new(source.Options);
            foreach (JsonNode? item in source)
            {
                _path.Enter(result.Count);
                result.Add(EvaluateNode(item));
                _path.Leave();
            }

            return result;
        }

        private JsonNode? EvaluateTemplate(string value)
        {
            IReadOnlyList<TemplateSegment> segments = Parse(value);

            if (segments is [{ IsExpression: true } wholeValue])
            {
                return EvaluateExpression(wholeValue.Text, ToValue);
            }

            StringBuilder text = new();
            foreach (TemplateSegment segment in segments)
            {
                text.Append(segment.IsExpression ? EvaluateExpression(segment.Text, ToText) : segment.Text);
            }

            return JsonValue.Create(text.ToString());
        }

        private T EvaluateExpression<T>(string expression, Func<JsonNode?, (T Value, int Length)> convert)
        {
            _callerToken.ThrowIfCancellationRequested();

            if (_evaluationToken.IsCancellationRequested || IsPastDeadline())
            {
                throw CreateTimeoutException(expression);
            }

            (T Value, int Length) output;
            try
            {
                JsonNode? result = _evaluator._language.Evaluate(expression, _context, _evaluationToken);
                output = convert(result);
            }
            catch (OperationCanceledException exception) when (_callerToken.IsCancellationRequested)
            {
                // The language saw the linked timeout token, whose source is disposed once the evaluation ends.
                throw new OperationCanceledException(exception.Message, exception, _callerToken);
            }
            catch (OperationCanceledException) when (_evaluationToken.IsCancellationRequested)
            {
                throw CreateTimeoutException(expression);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                string path = _path.ToString();

                throw new JsonExpressionException(
                    $"The expression at '{path}' failed in the '{_evaluator._languageName}' language.",
                    path,
                    expression,
                    _evaluator._languageName,
                    exception);
            }

            _outputLength += output.Length;

            if (_outputLength > _evaluator._maxOutputLength)
            {
                throw CreateOutputTooLongException(expression);
            }

            return output.Value;
        }

        // The token's timer runs on the thread pool, so it fires late when the pool is starved.
        private bool IsPastDeadline()
        {
            return _evaluator._documentTimeout != Timeout.InfiniteTimeSpan
                && _evaluator._timeProvider.GetElapsedTime(_startTimestamp) >= _evaluator._documentTimeout;
        }

        private JsonExpressionException CreateTimeoutException(string expression)
        {
            string path = _path.ToString();
            string message = $"The document did not finish evaluating within {_evaluator._documentTimeout}.";

            return new JsonExpressionException(
                $"{message} It stopped at the '{_evaluator._languageName}' expression at '{path}'.",
                path,
                expression,
                _evaluator._languageName,
                new TimeoutException(message));
        }

        private JsonExpressionException CreateOutputTooLongException(string expression)
        {
            string path = _path.ToString();
            int maxLength = _evaluator._maxOutputLength;

            return new JsonExpressionException(
                $"The document's expressions produced more than {maxLength} characters, the "
                + $"MaxOutputLength limit. It stopped at the '{_evaluator._languageName}' expression at '{path}'.",
                path,
                expression,
                _evaluator._languageName,
                new InvalidOperationException($"The output is more than the limit of {maxLength} characters."));
        }

        private JsonException CreateInvalidValueException(string problem)
        {
            string path = _path.ToString();

            return new JsonException(
                $"The value at '{path}' {problem}",
                path,
                lineNumber: null,
                bytePositionInLine: null);
        }

        private IReadOnlyList<TemplateSegment> Parse(string value)
        {
            try
            {
                return TemplateParser.Parse(value);
            }
            catch (FormatException exception)
            {
                string path = _path.ToString();

                throw new JsonExpressionException(
                    $"The value at '{path}' has invalid expression syntax. {exception.Message}",
                    path,
                    value,
                    language: null,
                    innerException: null);
            }
        }

        // A parsed string is decoded on its first read, so an undecodable one surfaces only here.
        private bool TryGetString(JsonValue node, [NotNullWhen(true)] out string? value)
        {
            try
            {
                return node.TryGetValue(out value);
            }
            catch (InvalidOperationException exception)
            {
                throw CreateNotDecodableException("The string", _path.ToString(), exception);
            }
        }

        // A parsed object decodes all its property names on first access.
        private IEnumerator<KeyValuePair<string, JsonNode?>> ReadProperties(JsonObject node)
        {
            try
            {
                return node.GetEnumerator();
            }
            catch (InvalidOperationException exception)
            {
                throw CreateNotDecodableException("A property name in the object", _path.ToString(), exception);
            }
        }

        // A node has one parent, so a result still attached to another tree is copied into the new document. A
        // context value has no parent, and moving it would let changes to the result change the host's data.
        private (JsonNode? Value, int Length) ToValue(JsonNode? result)
        {
            if (result is null)
            {
                return (null, "null".Length);
            }

            // Before DeepClone: writing stops at 64 levels, but DeepClone recurses without a limit, and a stack
            // overflow ends the process.
            int length = Encoding.UTF8.GetCharCount(JsonText.Write(result, _path.Depth));
            bool isShared = result.Parent is not null
                || _context.Data.Values.Contains(result, ReferenceEqualityComparer.Instance);

            return (isShared ? result.DeepClone() : result, length);
        }

        private static (string Value, int Length) ToText(JsonNode? result)
        {
            string text = result switch
            {
                null => string.Empty,
                JsonValue value when value.TryGetValue(out string? stringValue) => stringValue,
                JsonValue value when value.GetValueKind() == JsonValueKind.String => DecodeJsonString(value),
                _ => Encoding.UTF8.GetString(JsonText.Write(result)),
            };

            return (text, text.Length);
        }

        // A string-kind value that wraps another CLR type (DateTime, Guid, char) is read back from its JSON, so it
        // is inserted without quotes like any other string.
        private static string DecodeJsonString(JsonValue value)
        {
            Utf8JsonReader reader = new(JsonText.Write(value));
            reader.Read();

            return reader.GetString() ?? string.Empty;
        }
    }
}

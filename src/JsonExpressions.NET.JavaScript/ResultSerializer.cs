using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Acornima.Ast;
using Jint;
using Jint.Constraints;
using Jint.Native;
using Jint.Native.Object;
using Jint.Runtime;
using Jint.Runtime.Interop;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Converts an expression's result to a <see cref="JsonNode"/> with Jint's own <c>JSON.stringify</c>. It writes a
/// context number that was read unchanged with its source text and a <c>BigInt</c> as its integer, and applies the
/// limits, <see cref="JavaScriptExpressionLanguageOptions.MaxResultLength"/> included, while the text is built.
/// </summary>
/// <remarks>
/// Jint's serializer has no length limit that can be set, and it runs no statements while it copies strings, so the
/// memory limit does not stop it: one long string repeated in an array would be written out in full.
/// <see cref="Replace"/> is passed to the serializer as a <c>JSON.stringify</c> replacer function, which it calls
/// for every value just before writing it. It counts a lower bound of the text, enough to stop the few values that
/// can make the text long: strings, raw JSON and long property names in full, and one character for any other value.
/// <see cref="Serialize"/> then checks the real length. It returns each value unchanged, except that a <c>String</c>
/// or <c>BigInt</c> object is unwrapped there, the step the serializer takes next, so that the text of a
/// <c>String</c> object can be counted and its <c>toString</c> still runs once. A context number with a source text
/// in <see cref="NumberSources"/>, and a <c>BigInt</c>, are replaced there by <c>JSON.rawJSON</c> of their text. It
/// also checks the time limit, cancellation and the memory limit, so they reach a conversion that spreads its work
/// over many small objects. Create it before the context is bound and the expression runs, so that the realm
/// functions it keeps cannot have been replaced by a script.
/// </remarks>
internal sealed class ResultSerializer
{
    private const int QuotesLength = 2;

    private const int ShortEscapeLength = 2;

    private const int UnicodeEscapeLength = 6;

    // The digits of the largest array index, 4294967294.
    private const int MaxArrayIndexLength = 10;

    // About 10,000 digits. BigInteger.ToString takes time that grows with the square of the digits.
    private const int MaxBigIntBits = 33_220;

    // Throws instead of writing U+FFFD for an unpaired surrogate.
    private static readonly UTF8Encoding _strictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private static readonly JsString _isRawJsonProperty = new("isRawJSON");

    private static readonly JsString _stringifyProperty = new("stringify");

    private static readonly JsString _rawJsonProperty = new("rawJSON");

    // Jint resets the memory limit on every call into the engine made outside a running script function. The replacer
    // calls JSON.isRawJSON and JSON.rawJSON, so the serializer runs inside this function to keep the limit going.
    private static readonly Prepared<Script> _scriptFrame = Engine.PrepareScript(
        "(stringify, value, replacer) => stringify(value, replacer)");

    private readonly Engine _engine;

    private readonly JsValue _isRawJsonFunction;

    private readonly JsValue _rawJsonFunction;

    private readonly JsValue _stringifyFunction;

    private readonly JsValue _scriptFrameFunction;

    // While it serializes, Jint checks its limits only every 10,000 items of one array or object, so the replacer
    // checks these two for every value.
    private readonly OperationDeadlineConstraint _deadline;

    private readonly MemoryLimitConstraint? _memoryLimit;

    private readonly NumberSources _numberSources;

    private readonly int _maxLength;

    private long _length;

    public ResultSerializer(
        Engine engine,
        int maxLength,
        NumberSources numberSources,
        OperationDeadlineConstraint deadline)
    {
        _engine = engine;
        ObjectInstance json = engine.GetValue("JSON").AsObject();
        _isRawJsonFunction = json.Get(_isRawJsonProperty);
        _rawJsonFunction = json.Get(_rawJsonProperty);
        _stringifyFunction = json.Get(_stringifyProperty);
        _scriptFrameFunction = engine.Evaluate(_scriptFrame);
        _deadline = deadline;
        _memoryLimit = engine.Constraints.Find<MemoryLimitConstraint>();
        _numberSources = numberSources;
        _maxLength = maxLength;
    }

    // Null when JSON.stringify gives undefined, except for a function: a forgotten () would silently give null.
    public JsonNode? Serialize(JsValue value)
    {
        ClrFunction replacer = new(_engine, "replacer", Replace);
        JsValue json = _engine.Call(_scriptFrameFunction, _stringifyFunction, value, replacer);

        if (json.IsUndefined())
        {
            if (value.IsCallable())
            {
                throw new InvalidOperationException(
                    "The result is a function, which cannot be written as JSON. Add () to call it. If you meant a data "
                    + "field, check that the field exists.");
            }

            return null;
        }

        string text = json.AsString();
        Check(text.Length);

        return JsonNode.Parse(ToValidUtf8(text));
    }

    private JsValue Replace(JsValue holder, JsValue[] arguments)
    {
        _deadline.Check();
        _memoryLimit?.Check();

        string name = arguments[0].ToString();
        JsValue value = ToRawJson(Unwrap(arguments[1]));

        // The others are left out of an object, with their name.
        if (!value.IsUndefined() && !value.IsSymbol() && !value.IsCallable())
        {
            // An array item's name is its index, which is not written. A name no longer than an index is not counted.
            _length += name.Length > MaxArrayIndexLength ? QuotedLength(name) : 0;
            _length += ValueLength(value);
        }

        Check(_length);

        return value;
    }

    // A context number read unchanged is written with its source text, such as 10.10, and a BigInt, which the
    // serializer fails on, as its exact integer.
    private JsValue ToRawJson(JsValue value)
    {
        if (_numberSources.TryGetSource(value, out string? source))
        {
            return _rawJsonFunction.Call(new JsString(source));
        }

        if (!value.IsBigInt())
        {
            return value;
        }

        BigInteger integer = TypeConverter.ToBigInt(value);

        if (integer.GetBitLength() > MaxBigIntBits)
        {
            throw new InvalidOperationException(
                "The result holds a BigInt that is too long to write: the limit is about 10,000 digits.");
        }

        return _rawJsonFunction.Call(new JsString(integer.ToString(CultureInfo.InvariantCulture)));
    }

    private void Check(long length)
    {
        if (length > _maxLength)
        {
            throw new InvalidOperationException(
                $"The result is longer than the limit of {_maxLength} characters of JSON.");
        }
    }

    private static JsValue Unwrap(JsValue value)
    {
        if (value is not ObjectInstance || value is not IJsPrimitive primitive)
        {
            return value;
        }

        return primitive.Type switch
        {
            Types.String => new JsString(TypeConverter.ToString(value)),
            Types.BigInt => primitive.PrimitiveValue,
            _ => value,
        };
    }

    private long ValueLength(JsValue value)
    {
        if (value.IsString())
        {
            return QuotedLength(value.ToString());
        }

        // The serializer writes the text of JSON.rawJSON as it is, without calling the replacer again.
        return value is ObjectInstance and not (JsObject or JsArray) && _isRawJsonFunction.Call(value).AsBoolean()
            ? value.Get(_rawJsonProperty).ToString().Length
            : 1;
    }

    // JSON.rawJSON passes an unpaired surrogate through raw. JSON.stringify writes one as an escape such as \ud800,
    // which Core rejects when it writes the result.
    private static byte[] ToValidUtf8(string text)
    {
        try
        {
            return _strictUtf8.GetBytes(text);
        }
        catch (EncoderFallbackException exception)
        {
            throw new InvalidOperationException(
                "The expression result contains a string with an unpaired surrogate.",
                exception);
        }
    }

    // The escapes Jint's serializer writes.
    private static long QuotedLength(string text)
    {
        long length = QuotesLength + text.Length;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];

            if (character is '"' or '\\' or '\b' or '\f' or '\n' or '\r' or '\t')
            {
                length += ShortEscapeLength - 1;
            }
            else if (char.IsSurrogatePair(text, index))
            {
                index++;
            }
            else if (character < ' ' || char.IsSurrogate(character))
            {
                length += UnicodeEscapeLength - 1;
            }
        }

        return length;
    }
}

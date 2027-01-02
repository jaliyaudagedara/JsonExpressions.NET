using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Acornima.Ast;
using Jint;
using Jint.Native;
using Jint.Native.Object;
using Jint.Runtime;
using Jint.Runtime.Interop;
using JsonExpressions.NET.JavaScript.Engines;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript.Values;

/// <summary>
/// Converts the result of an expression to a <see cref="JsonNode"/> with <c>JSON.stringify</c>.
/// </summary>
/// <remarks>
/// Jint's serializer has no length limit, and checks the memory limit only now and then. <see cref="Replace"/> is its
/// replacer: it runs before each value is written, counts a lower bound of the length, checks the limits, and gives
/// unchanged numbers their own text. Create it before the expression runs, so that no script can have replaced the
/// functions it keeps.
/// </remarks>
internal sealed class ResultSerializer
{
    private const int QuotesLength = 2;

    private const int ShortEscapeLength = 2;

    private const int UnicodeEscapeLength = 6;

    // The digits of the largest array index, 4294967294.
    private const int MaxArrayIndexLength = 10;

    private static readonly JsString _isRawJsonProperty = new("isRawJSON");

    private static readonly JsString _stringifyProperty = new("stringify");

    private static readonly JsString _rawJsonProperty = new("rawJSON");

    // The serializer runs inside this function: outside one, Jint resets the memory limit each time the replacer calls
    // a function of Jint.
    private static readonly Prepared<Script> _scriptFrame = Engine.PrepareScript(
        "(stringify, value, replacer) => stringify(value, replacer)");

    private readonly Engine _engine;

    private readonly JsValue _isRawJsonFunction;

    private readonly JsValue _rawJsonFunction;

    private readonly JsValue _stringifyFunction;

    private readonly JsValue _scriptFrameFunction;

    private readonly EngineLimits _engineLimits;

    private readonly NumberSources _numberSources;

    private readonly int _maxLength;

    private long _length;

    public ResultSerializer(
        Engine engine,
        int maxLength,
        NumberSources numberSources,
        EngineLimits engineLimits)
    {
        _engine = engine;
        ObjectInstance json = engine.GetValue("JSON").AsObject();
        _isRawJsonFunction = json.Get(_isRawJsonProperty);
        _rawJsonFunction = json.Get(_rawJsonProperty);
        _stringifyFunction = json.Get(_stringifyProperty);
        _scriptFrameFunction = engine.Evaluate(_scriptFrame);
        _engineLimits = engineLimits;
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
                throw new InvalidOperationException($"The result is {LanguageMessages.FunctionProblem}");
            }

            return null;
        }

        string text = json.AsString();
        Check(text.Length);

        return JsonNode.Parse(text);
    }

    private JsValue Replace(JsValue holder, JsValue[] arguments)
    {
        _engineLimits.Check();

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

    // Writes an unchanged number of a variable with its source text, and a BigInt as its exact integer.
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

        if (integer.GetBitLength() > JsonLimits.MaxIntegerBits)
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
            throw new InvalidOperationException(LanguageMessages.ResultTooLong(_maxLength));
        }
    }

    // The text of a String object can be a long one, so it is counted.
    private static JsValue Unwrap(JsValue value)
    {
        return value is ObjectInstance and IJsPrimitive { Type: Types.String }
            ? new JsString(TypeConverter.ToString(value))
            : value;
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

    // The escapes Jint's serializer writes. Counts no further than the limit.
    private long QuotedLength(string text)
    {
        long length = QuotesLength + text.Length;
        for (int index = 0; index < text.Length && length <= _maxLength; index++)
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

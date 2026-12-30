using System.Globalization;
using System.Text;
using System.Text.Json;

namespace JsonExpressions.NET;

/// <summary>
/// The caller's JSON text with parts of it replaced, and the way back from a position in the new text.
/// </summary>
internal sealed class JsonRewrite
{
    private readonly string _json;

    // Where each replacement starts and ends, in both texts.
    private readonly List<(int CallerIndex, int RewrittenIndex)> _anchors = [];

    private StringBuilder? _rewritten;

    private int _copiedLength;

    public JsonRewrite(string json)
    {
        _json = json;
    }

    public bool IsChanged => _rewritten is not null;

    /// <summary>
    /// Gets the new text, which is the caller's own string when nothing was replaced.
    /// </summary>
    public string Text => _rewritten is null
        ? _json
        : string.Concat(_rewritten.ToString(), _json.AsSpan(_copiedLength));

    /// <summary>
    /// Replaces a part of the caller's text. Each part must come after the one before it.
    /// </summary>
    public void Replace(int start, int length, string replacement)
    {
        _rewritten ??= new StringBuilder(_json.Length + 16);
        _rewritten.Append(_json, _copiedLength, start - _copiedLength);
        _anchors.Add((start, _rewritten.Length));
        _rewritten.Append(replacement);
        _copiedLength = start + length;
        _anchors.Add((_copiedLength, _rewritten.Length));
    }

    /// <summary>
    /// Moves the position of a parser error from the new text to the text of the caller.
    /// </summary>
    /// <returns><see langword="null"/> when the position is the same or not known.</returns>
    public JsonException? MoveToCallerText(JsonException exception)
    {
        if (exception.LineNumber is not long lineNumber
            || exception.BytePositionInLine is not long bytePositionInLine)
        {
            return null;
        }

        (long callerLineNumber, long callerBytePositionInLine) =
            PositionOf(ToCallerIndex(IndexAt(Text, lineNumber, bytePositionInLine)));

        if (callerLineNumber == lineNumber && callerBytePositionInLine == bytePositionInLine)
        {
            return null;
        }

        // The parser ends its message with the position.
        string message = exception.Message;
        string position = PositionText(lineNumber, bytePositionInLine);

        if (message.EndsWith(position, StringComparison.Ordinal))
        {
            message = string.Concat(
                message.AsSpan(0, message.Length - position.Length),
                PositionText(callerLineNumber, callerBytePositionInLine));
        }

        return new JsonException(message, exception.Path, callerLineNumber, callerBytePositionInLine);
    }

    /// <summary>
    /// Creates an error at an index of the caller's text. The message ends with the position, as the parser's does.
    /// </summary>
    public JsonException CreateException(string message, int callerIndex, Exception? innerException)
    {
        (long lineNumber, long bytePositionInLine) = PositionOf(callerIndex);

        return new JsonException(
            message + PositionText(lineNumber, bytePositionInLine),
            path: null,
            lineNumber,
            bytePositionInLine,
            innerException);
    }

    private int ToCallerIndex(int rewrittenIndex)
    {
        int anchor = _anchors.FindLastIndex(item => item.RewrittenIndex <= rewrittenIndex);

        return anchor < 0
            ? rewrittenIndex
            : _anchors[anchor].CallerIndex + rewrittenIndex - _anchors[anchor].RewrittenIndex;
    }

    // The parser counts lines from zero, by line feeds, and a position in a line in UTF-8 bytes.
    private (long LineNumber, long BytePositionInLine) PositionOf(int callerIndex)
    {
        ReadOnlySpan<char> before = _json.AsSpan(0, callerIndex);

        return (before.Count('\n'), Encoding.UTF8.GetByteCount(before[(before.LastIndexOf('\n') + 1)..]));
    }

    private static int IndexAt(string text, long lineNumber, long bytePositionInLine)
    {
        int index = 0;

        for (long line = 0; line < lineNumber; line++)
        {
            index += text.AsSpan(index).IndexOf('\n') + 1;
        }

        for (long bytes = 0; bytes < bytePositionInLine && index < text.Length;)
        {
            Rune.DecodeFromUtf16(text.AsSpan(index), out Rune rune, out int length);
            bytes += rune.Utf8SequenceLength;
            index += length;
        }

        return index;
    }

    private static string PositionText(long lineNumber, long bytePositionInLine)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $" LineNumber: {lineNumber} | BytePositionInLine: {bytePositionInLine}.");
    }
}

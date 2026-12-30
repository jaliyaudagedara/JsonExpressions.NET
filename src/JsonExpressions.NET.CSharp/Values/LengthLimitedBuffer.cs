using System.Buffers;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// The JSON text of a result while it is written. It throws when the text gets longer than the limit, or when the token
/// is cancelled, so it also stops System.Text.Json while it writes a list that never ends.
/// </summary>
internal sealed class LengthLimitedBuffer : IBufferWriter<byte>
{
    private readonly ArrayBufferWriter<byte> _buffer = new();

    private readonly int _maxLength;

    private readonly CancellationToken _cancellationToken;

    private long _length;

    public LengthLimitedBuffer(int maxLength, CancellationToken cancellationToken)
    {
        _maxLength = maxLength;
        _cancellationToken = cancellationToken;
    }

    public ReadOnlySpan<byte> WrittenSpan => _buffer.WrittenSpan;

    public void Advance(int count)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        int length = CountCharacters(_buffer.GetSpan()[..count]);
        ThrowIfTooLong(length);

        // Last, because Utf8JsonWriter calls again when it is disposed after an exception.
        _buffer.Advance(count);
        _length += length;
    }

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        return _buffer.GetMemory(sizeHint);
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        return _buffer.GetSpan(sizeHint);
    }

    public void ThrowIfTooLong(long nextLength)
    {
        if (_length + nextLength > _maxLength)
        {
            throw new InvalidOperationException(LanguageMessages.ResultTooLong(_maxLength));
        }
    }

    // Counted by byte, because a character can be split between two calls: every byte except 10xxxxxx starts one, and
    // one of four bytes is two characters in .NET.
    private static int CountCharacters(ReadOnlySpan<byte> utf8)
    {
        int count = 0;
        foreach (byte value in utf8)
        {
            count += value switch
            {
                >= 0xF0 => 2,
                >= 0x80 and < 0xC0 => 0,
                _ => 1,
            };
        }

        return count;
    }
}

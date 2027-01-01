namespace JsonExpressions.NET.Core.Tests;

/// <summary>
/// A clock that only a test moves.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly TimeSpan _advanceOnRead;

    private long _timestamp;

    public ManualTimeProvider(TimeSpan advanceOnRead = default)
    {
        _advanceOnRead = advanceOnRead;
    }

    public Action? OnRead { get; set; }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp()
    {
        long timestamp = _timestamp;
        Advance(_advanceOnRead);
        OnRead?.Invoke();

        return timestamp;
    }

    public void Advance(TimeSpan elapsed)
    {
        _timestamp += elapsed.Ticks;
    }
}

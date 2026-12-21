using System.Numerics;
using Jint.Native.Temporal;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Jint's time zone provider for <c>Temporal</c>, except that the default time zone is UTC instead of the host's.
/// </summary>
internal sealed class UtcDefaultTimeZoneProvider : ITimeZoneProvider
{
    private const string Utc = "UTC";

    private readonly DefaultTimeZoneProvider _provider = DefaultTimeZoneProvider.Instance;

    public static UtcDefaultTimeZoneProvider Instance { get; } = new();

    public string GetDefaultTimeZone()
    {
        return Utc;
    }

    public long GetOffsetNanosecondsFor(string timeZoneId, BigInteger epochNanoseconds)
    {
        return _provider.GetOffsetNanosecondsFor(timeZoneId, epochNanoseconds);
    }

    public BigInteger[] GetPossibleInstantsFor(
        string timeZoneId,
        int year,
        int month,
        int day,
        int hour,
        int minute,
        int second,
        int millisecond,
        int microsecond,
        int nanosecond)
    {
        return _provider.GetPossibleInstantsFor(
            timeZoneId,
            year,
            month,
            day,
            hour,
            minute,
            second,
            millisecond,
            microsecond,
            nanosecond);
    }

    public BigInteger? GetNextTransition(string timeZoneId, BigInteger epochNanoseconds)
    {
        return _provider.GetNextTransition(timeZoneId, epochNanoseconds);
    }

    public BigInteger? GetPreviousTransition(string timeZoneId, BigInteger epochNanoseconds)
    {
        return _provider.GetPreviousTransition(timeZoneId, epochNanoseconds);
    }

    public bool IsValidTimeZone(string timeZoneId)
    {
        return _provider.IsValidTimeZone(timeZoneId);
    }

    public string? CanonicalizeTimeZone(string timeZoneId)
    {
        return _provider.CanonicalizeTimeZone(timeZoneId);
    }

    public IReadOnlyCollection<string> GetAvailableTimeZones()
    {
        return _provider.GetAvailableTimeZones();
    }

    public string? GetPrimaryTimeZoneIdentifier(string timeZoneId)
    {
        return _provider.GetPrimaryTimeZoneIdentifier(timeZoneId);
    }
}

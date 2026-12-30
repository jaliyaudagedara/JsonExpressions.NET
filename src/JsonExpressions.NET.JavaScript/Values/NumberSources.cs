using System.Diagnostics.CodeAnalysis;
using Jint.Native;

namespace JsonExpressions.NET.JavaScript.Values;

/// <summary>
/// The text of each number that JavaScript would write differently, such as <c>10.10</c>, so a number that an
/// expression only reads stays as it is.
/// </summary>
internal sealed class NumberSources
{
    // By reference: a computed number with the same value, such as 5 + 5 for 10.0, is written as JavaScript does.
    private readonly Dictionary<JsValue, string> _sources = new(ReferenceEqualityComparer.Instance);

    public void Add(JsNumber number, string source)
    {
        _sources.Add(number, source);
    }

    public bool TryGetSource(JsValue value, [NotNullWhen(true)] out string? source)
    {
        return _sources.TryGetValue(value, out source);
    }
}

using System.Diagnostics.CodeAnalysis;
using Jint.Native;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// The source text of each context number that JavaScript would write differently, such as <c>10.10</c>, so that
/// a number the expression returns unchanged is written as the context gave it. One table serves one expression.
/// </summary>
internal sealed class NumberSources
{
    // By reference: a computed number equal in value, such as 5 + 5 for a bound 10.0, is another instance, and is
    // written with JavaScript's text.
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

using System.Text.Json.Serialization;

namespace JsonExpressions.NET.Samples.CSharp.Models;

/// <summary>
/// The result of a function. It is public, as every type of a function must be.
/// </summary>
public sealed record OrderSummary(
    [property: JsonPropertyName("placedOn")] string PlacedOn,
    [property: JsonPropertyName("total")] decimal Total);

namespace JsonExpressions.NET.Shared;

/// <summary>
/// The limits of JSON that are the same everywhere.
/// </summary>
internal static class JsonLimits
{
    // The default of System.Text.Json, so EvaluateJson and EvaluateNode accept and return the same documents.
    /// <summary>
    /// How deep a document or a result can be nested.
    /// </summary>
    public const int MaxDepth = 64;

    // Writing an integer takes time that grows with the square of its digits.
    /// <summary>
    /// How long an integer in a result can be: about 10,000 digits.
    /// </summary>
    public const int MaxIntegerBits = 33_220;
}

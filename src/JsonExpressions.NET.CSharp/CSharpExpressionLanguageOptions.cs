namespace JsonExpressions.NET.CSharp;

/// <summary>
/// The limit for each C# expression. There is none for time or memory.
/// </summary>
/// <remarks>
/// A language copies the options when it is created.
/// </remarks>
public sealed class CSharpExpressionLanguageOptions
{
    /// <summary>
    /// Gets or sets how many characters of JSON the result of an expression may have. The default is 4,194,304. A
    /// longer one fails with an <see cref="InvalidOperationException"/>.
    /// </summary>
    public int MaxResultLength { get; set; } = 4 * 1024 * 1024;
}

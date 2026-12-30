namespace JsonExpressions.NET.CSharp.Functions;

/// <summary>
/// A function of a language: text or a delegate.
/// </summary>
internal readonly record struct CSharpFunction(string Name, string? Text, Delegate? Delegate);

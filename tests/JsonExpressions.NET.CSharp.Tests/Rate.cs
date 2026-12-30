namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// An app's own delegate type, with what a <c>Func</c> cannot have.
/// </summary>
public delegate decimal Rate(decimal amount, int digits = 2, params int[] extra);

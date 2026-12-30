namespace JsonExpressions.NET.Samples.CSharp.Models;

/// <summary>
/// One line of an order. It is public, so that expressions can name it.
/// </summary>
public sealed record LineItem(string Name, decimal Price, int Quantity);

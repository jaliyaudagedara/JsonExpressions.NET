namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// The library of the facts that every language runs.
/// </summary>
public static class ShopLibrary
{
#pragma warning disable IDE1006 // The facts call it as they do in every language: shop.twice.
    public static JsonExpressionValue twice(JsonExpressionValue value)
    {
        return value * 2;
    }
#pragma warning restore IDE1006
}

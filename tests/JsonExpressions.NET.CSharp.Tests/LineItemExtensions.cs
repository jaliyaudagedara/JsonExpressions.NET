namespace JsonExpressions.NET.CSharp.Tests;

public static class LineItemExtensions
{
    public static decimal GetTotal(this LineItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Price * item.Quantity;
    }
}

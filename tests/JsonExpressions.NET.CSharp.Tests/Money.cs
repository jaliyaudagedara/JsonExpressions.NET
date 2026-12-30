using System.Net;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// An app's own class, which the tests give as a library.
/// </summary>
public class Money
{
    public Money(decimal amount)
    {
        Amount = amount;
    }

    public decimal Amount { get; }

    public static decimal Round(decimal value)
    {
        return Round(value, 2);
    }

    public static decimal Round(decimal value, int decimals)
    {
        return Math.Round(value, decimals, MidpointRounding.AwayFromZero);
    }

    public static int Count(IEnumerable<JsonExpressionValue> items)
    {
        return items.Count();
    }

    public static decimal Total(IEnumerable<LineItem> items)
    {
        return items.Sum(item => item.Price * item.Quantity);
    }

    public static LineItem CreateItem(string name, decimal price, int quantity)
    {
        return new LineItem(name, price, quantity);
    }

    // The type is in an assembly that expressions cannot use on their own.
    public static IPAddress ParseAddress(string text)
    {
        return IPAddress.Parse(text);
    }

    // An expression reads a nested class as money.Tax.
    public static class Tax
    {
        public const decimal Rate = 0.15m;
    }
}

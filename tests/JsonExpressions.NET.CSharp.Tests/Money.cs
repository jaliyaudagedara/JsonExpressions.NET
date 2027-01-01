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
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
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
}

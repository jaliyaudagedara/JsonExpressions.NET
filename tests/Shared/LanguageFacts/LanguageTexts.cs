namespace JsonExpressions.NET.Tests;

/// <summary>
/// The functions and the expressions that the facts use, each written in the language under test. Every language gives
/// them the same meaning, so one expression gives the same result in each.
/// </summary>
public sealed record LanguageTexts
{
    /// <summary>
    /// Gets a function without parameters that gives the number 42.
    /// </summary>
    public required string Answer { get; init; }

    /// <summary>
    /// Gets a function of one number that gives two times that number.
    /// </summary>
    public required string Twice { get; init; }

    /// <summary>
    /// Gets a function of two numbers that gives their sum.
    /// </summary>
    public required string Add { get; init; }

    /// <summary>
    /// Gets a function of one number that calls the function <c>twice</c> two times.
    /// </summary>
    public required string FourTimes { get; init; }

    /// <summary>
    /// Gets a function of one object that gives its field <c>name</c>.
    /// </summary>
    public required string NameOf { get; init; }

    /// <summary>
    /// Gets a function of one array that gives the number of its items.
    /// </summary>
    public required string CountOf { get; init; }

    /// <summary>
    /// Gets a function of one number that gives what <c>twice</c> of the library named <c>shop</c> gives.
    /// </summary>
    public required string TwiceFromShop { get; init; }

    /// <summary>
    /// Gets a function of one value that gives an array with that value alone.
    /// </summary>
    public required string ListOf { get; init; }

    /// <summary>
    /// Gets a function of one value that gives an object with that value as its field <c>value</c>.
    /// </summary>
    public required string ObjectOf { get; init; }

    /// <summary>
    /// Gets an expression on several lines, with comments, that gives the sum of the quantities of <c>order.items</c>.
    /// </summary>
    public required string TotalQuantityOnSeveralLines { get; init; }

    /// <summary>
    /// Gets an expression that gives the names of the first two of <c>order.items</c> as one text, with a line feed and
    /// then <c>and }} </c> between them. The line feed is typed inside a string of the expression.
    /// </summary>
    public required string NamesOnTwoLines { get; init; }
}

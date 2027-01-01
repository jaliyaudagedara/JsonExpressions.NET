namespace JsonExpressions.NET.Tests;

public abstract partial class LanguageFacts<TLibrary>
{
    [Theory]
    [InlineData("shop.twice(21)", "42")]
    [InlineData("shop.twice(order.items[0].quantity)", "4")]
    [InlineData("shop.twice(shop.twice(1)) + 1", "5")]
    public void Evaluate_Library_IsUsedByItsName(string expression, string expectedJson)
    {
        Assert.Equal(expectedJson, Evaluate(expression, TestShop.CreateContext(), WithShop()));
    }

    [Fact]
    public void Evaluate_LibraryThatNoExpressionUses_MakesNoDifference()
    {
        Assert.Equal("\"John Doe\"", Evaluate("customer.name", TestShop.CreateContext(), WithShop()));
    }

    [Fact]
    public void Evaluate_OneLibraryUnderTwoNames_BothWork()
    {
        TLibrary library = ShopLibrary;
        LanguageCode<TLibrary> languageCode = NoCode
            .WithLibraries("first", library)
            .WithLibraries("second", library);

        Assert.Equal("6", Evaluate("first.twice(1) + second.twice(2)", languageCode: languageCode));
    }

    [Fact]
    public void Evaluate_OneLibraryGivenToTwoLanguages_WorksInBoth()
    {
        LanguageCode<TLibrary> languageCode = NoCode
            .WithLibraries("shop", ShopLibrary);

        Assert.All([1, 2], _ => Assert.Equal("42", Evaluate("shop.twice(21)", languageCode: languageCode)));
    }

    [Fact]
    public void Build_OneBrokenLibraryUnderTwoNames_ErrorUsesTheNameItWasGiven()
    {
        TLibrary library = BrokenLibrary;

        Assert.All(
            ["first", "second"],
            name => BuildExpectingRefused(
                SharedFacts.LibraryKind,
                name,
                NoCode
                    .WithLibraries(name, library)));
    }
}

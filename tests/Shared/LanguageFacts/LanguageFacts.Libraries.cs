namespace JsonExpressions.NET.Tests;

public abstract partial class LanguageFacts<TLibrary>
{
    [Fact]
    public void Evaluate_Library_IsUsedByItsName()
    {
        Assert.Equal("4", Evaluate("shop.twice(order.items[0].quantity)", TestShop.CreateContext(), WithShop()));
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
}

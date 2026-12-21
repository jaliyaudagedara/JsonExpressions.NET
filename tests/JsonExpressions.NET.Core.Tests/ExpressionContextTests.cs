using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ExpressionContextTests
{
    [Theory]
    [InlineData("data")]
    [InlineData("_")]
    [InlineData("Order2")]
    [InlineData("class")]
    public void WithData_ValidName_AddsData(string name)
    {
        ExpressionContext context = new ExpressionContext().WithData(name, 1);

        Assert.True(context.Data.ContainsKey(name));
    }

    [Theory]
    [InlineData("first name")]
    [InlineData("1a")]
    [InlineData("")]
    [InlineData("data\n")]
    [InlineData("a-b")]
    [InlineData("caf\u00E9")]
    public void WithData_InvalidName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => new ExpressionContext().WithData(name, 1));
    }

    [Fact]
    public void WithData_NullName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ExpressionContext().WithData(null!, 1));
    }

    [Fact]
    public void WithData_NullValue_IsStored()
    {
        ExpressionContext context = new ExpressionContext().WithData("data", null);

        Assert.Null(context.Data["data"]);
    }

    [Fact]
    public void WithData_RepeatedName_ReplacesEarlierValue()
    {
        ExpressionContext context = new ExpressionContext()
            .WithData("data", 1)
            .WithData("data", 2);

        Assert.Single(context.Data);
        Assert.Equal(2, context.Data["data"]!.GetValue<int>());
    }

    [Fact]
    public void WithData_ReturnsNewInstance_LeavesOriginalUnchanged()
    {
        ExpressionContext original = new();

        ExpressionContext updated = original.WithData("data", JsonValue.Create(1));

        Assert.NotSame(original, updated);
        Assert.Empty(original.Data);
    }

    [Fact]
    public void Data_LookupIsCaseSensitive()
    {
        ExpressionContext context = new ExpressionContext().WithData("data", 1);

        Assert.False(context.Data.ContainsKey("Data"));
    }
}

using System.Globalization;
using System.Text.Json.Nodes;
using JsonExpressions.NET.CSharp;

// Outside the package's namespace, like the code of an expression. Inside it, C# would try the package's extension
// methods before those of LINQ, and hide a call that is ambiguous in an expression.
namespace JsonExpressions.NET.Tests;

/// <summary>
/// <see cref="JsonExpressionValue"/> used as the text of an expression uses it, with a dot for each property.
/// </summary>
public sealed class JsonExpressionValueInExpressionTests
{
    private const string NamedLikeMembersJson =
        """
        {
            "Properties": "property Properties",
            "To": "property To",
            "Count": 7,
            "Length": 8
        }
        """;

    private const string ProductJson =
        """
        {
            "name": "Pen",
            "status": "paid",
            "count": 2,
            "vip": true,
            "price": 10.10,
            "tags": [
                "new",
                "sale",
                5
            ]
        }
        """;

    private static readonly JsonExpressionValue _namedLikeMembers = Parse(NamedLikeMembersJson);

    private static readonly JsonExpressionValue _product = Parse(ProductJson);

    private static readonly JsonExpressionValue _order =
        JsonExpressionValue.FromNode(TestShop.CreateContext().Variables["order"])!;

    [Fact]
    public void PropertiesAndTo_PropertyWithTheSameName_BothWork()
    {
        Assert.Equal("property Properties", (string?)_namedLikeMembers.Properties);
        Assert.Equal("Properties", _namedLikeMembers.Properties().First().Key);
        Assert.Equal("property To", (string?)_namedLikeMembers.To);
        Assert.Equal("Pen", _product.name.To<string>());
    }

    [Fact]
    public void CountAndLength_Object_ReadTheProperty()
    {
        AssertJson("7", _namedLikeMembers.Count);
        AssertJson("8", _namedLikeMembers.Length);
        Assert.Null(_product.Count);
    }

    [Fact]
    public void CountAndLength_ArrayOrText_ThrowLikeAnyOtherName()
    {
        InvalidOperationException count = Assert.Throws<InvalidOperationException>(() => _order.items.Count);
        InvalidOperationException length = Assert.Throws<InvalidOperationException>(() => _product.name.Length);

        Assert.Equal("Cannot read 'Count': the value before it is an array, not an object.", count.Message);
        Assert.Equal("Cannot read 'Length': the value before it is a string, not an object.", length.Message);
    }

    [Fact]
    public void TextMethod_AfterToStringOrCast_IsTheOneOfString()
    {
        Assert.Equal("PEN", _product.name!.ToString().ToUpperInvariant());
        Assert.Equal(3, ((string)_product.name!).Length);
        Assert.Equal('P', _product.name!.ToString()[0]);

        bool sameName = string.Equals(_product.name, "PEN", StringComparison.OrdinalIgnoreCase);

        Assert.True(sameName);
    }

    [Fact]
    public void Any_Array_ComparesItems()
    {
        bool[] found =
        [
            _product.tags!.Any(tag => tag == "sale"),
            _product.tags!.Any(tag => tag == "sal"),
            _product.tags!.Any(tag => tag == 5),
            _product.tags!.Any(tag => tag == _product.name),
        ];

        Assert.Equal([true, false, true, false], found);
    }

    [Fact]
    public void Arithmetic_PropertiesAndCSharpNumbers_IsThatOfDecimal()
    {
        Assert.Equal(20.20m, _product.price * _product.count);
        Assert.Equal(8.10m, _product.price - _product.count);
        Assert.Equal(0.5m, _product.count / 4);
        Assert.Equal(0.10m, _product.price % _product.count);
        Assert.Equal(-10.10m, -_product.price);
        Assert.Equal(11.6150m, _product.price * 1.15m);
        Assert.Equal(20.20m, 2 * _product.price);
        Assert.Equal(9.10m, _product.price - 1L);
    }

    [Fact]
    public void ArithmeticAndComparison_Text_Throw()
    {
        InvalidOperationException product = Assert.Throws<InvalidOperationException>(() => _product.name * 2);
        InvalidOperationException comparison = Assert.Throws<InvalidOperationException>(() => _product.name > 1);

        Assert.Equal("The value is a string, not a number.", product.Message);
        Assert.Equal("The value is a string, not a number.", comparison.Message);
    }

    [Fact]
    public void Comparison_Numbers_IsThatOfDecimal()
    {
        Assert.True(_product.price > _product.count);
        Assert.True(_product.price >= 10.1m);
        Assert.True(_product.count < 3);
        Assert.False(_product.price <= 10);
    }

    [Fact]
    public void Linq_SelectorOfAProperty_Works()
    {
        Assert.Equal(3, _order.items!.Sum(i => (int)i.quantity!));
        AssertJson("10.10", _order.items!.Max(i => i.price));
        AssertJson("4.50", _order.items!.Min(i => i.price));
        AssertJson("\"NB-02\"", _order.items!.OrderBy(i => i.name).First().sku);
    }

    [Fact]
    public void Plus_TextOrNumbers_JoinsOrAddsThem()
    {
        AssertJson("\"paid!\"", _product.status + '!');
        AssertJson("12.10", _product.price + _product.count);
        AssertJson("11.60", _product.price + 1.5);
    }

    [Fact]
    public void Conditions_BooleanProperty_WorkLikeBool()
    {
        Assert.Equal("yes", _product.vip ? "yes" : "no");
        Assert.True(_product.vip && _product.count > 1);
        Assert.False(!_product.vip || _product.count < 1);
    }

    [Fact]
    public void Interpolation_FormatOfNumber_IsUsed()
    {
        Assert.Equal("10.10 10.1", string.Create(CultureInfo.InvariantCulture, $"{_product.price} {_product.price:F1}"));
        Assert.Equal("10.1", string.Format(CultureInfo.InvariantCulture, "{0:F1}", _product.price));
    }

    [Fact]
    public void NullConditional_MissingProperty_GivesNull()
    {
        Assert.Null(_product.note?.name);
        Assert.Equal("none", (string?)(_product.note ?? "none"));
    }

    private static JsonExpressionValue Parse(string json)
    {
        return JsonExpressionValue.FromNode(JsonNode.Parse(json))!;
    }

    private static void AssertJson(string expected, JsonExpressionValue? actual)
    {
        Assert.Equal(expected, actual?.Node.ToJsonString());
    }
}

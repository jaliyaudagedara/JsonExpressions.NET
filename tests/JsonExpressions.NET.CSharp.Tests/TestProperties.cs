using JsonExpressions.NET.CSharp;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// The extension properties that the C# language generates for the property names in an expression.
/// </summary>
internal static class TestProperties
{
#pragma warning disable IDE1006 // The names are those of JSON properties.
    extension(JsonExpressionValue? value)
    {
        public JsonExpressionValue? items => JsonExpressionValue.GetProperty(value, "items");

        public JsonExpressionValue? sku => JsonExpressionValue.GetProperty(value, "sku");

        public JsonExpressionValue? name => JsonExpressionValue.GetProperty(value, "name");

        public JsonExpressionValue? price => JsonExpressionValue.GetProperty(value, "price");

        public JsonExpressionValue? quantity => JsonExpressionValue.GetProperty(value, "quantity");

        public JsonExpressionValue? tags => JsonExpressionValue.GetProperty(value, "tags");

        public JsonExpressionValue? status => JsonExpressionValue.GetProperty(value, "status");

        public JsonExpressionValue? count => JsonExpressionValue.GetProperty(value, "count");

        public JsonExpressionValue? vip => JsonExpressionValue.GetProperty(value, "vip");

        public JsonExpressionValue? note => JsonExpressionValue.GetProperty(value, "note");

        public JsonExpressionValue? Count => JsonExpressionValue.GetProperty(value, "Count");

        public JsonExpressionValue? Length => JsonExpressionValue.GetProperty(value, "Length");

        public JsonExpressionValue? Properties => JsonExpressionValue.GetProperty(value, "Properties");

        public JsonExpressionValue? To => JsonExpressionValue.GetProperty(value, "To");
    }
#pragma warning restore IDE1006
}

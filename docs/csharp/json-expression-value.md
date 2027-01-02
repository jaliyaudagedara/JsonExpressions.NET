# The `JsonExpressionValue` type

A `JsonExpressionValue` is a value from your data. Every variable in a C# expression is one, and so is every value you read from it.

It wraps a `JsonNode` of `System.Text.Json`. With a `JsonNode`, you would write `(decimal)order["items"][0]["price"] * 2`. With a `JsonExpressionValue`, it is `order.items[0].price * 2`, and `==` compares the values. Your app still passes in a `JsonNode` and gets one back.

To use it in an expression, see [Reading data](README.md#reading-data), [Null and missing properties](README.md#null-and-missing-properties) and [When you need a cast](README.md#when-you-need-a-cast).

## `To<T>()`

`To<T>()` converts a value to a .NET type, or to a class of your app. With the [example data](../example-data.md):

| Expression | Result |
|---|---|
| `${{ order.placedAt.To<DateTimeOffset>().Year }}` | `2026` |
| `${{ order.discount?.To<int>() }}` | `null`, because there is no `discount` |
| `${{ order.discount.To<int>() }}` | Error: `Cannot call 'To': the value before it is null or missing. Use '?.' to get null instead.` |

For a class of your app, such as [`LineItem`](references-and-usings.md), the property `price` in the JSON fills `Price`. If an expression gives such an object as its result, the JSON has the names of the class, such as `Price`.

For dates, use `DateTimeOffset`, also to compare or sort them. `DateTime` can change the time to the time zone of the machine.

## Changing data

A `JsonExpressionValue` can't be changed. To change some of it, convert it to a `JsonNode`:

```text
{
    "store": "${{
        JsonNode changed = store.To<JsonNode>();
        changed["shippingFee"] = 0;

        return changed;
    }}"
}
```

This gives `{"store":{"currency":"NZD","freeShippingOver":50,"shippingFee":0}}`.

The `JsonNode` is a copy, so your data stays the same.

## `GetProperties()`

`GetProperties()` gives the names and values in an object. `${{ store.GetProperties().Select(property => property.Key) }}` gives `["currency","freeShippingOver","shippingFee"]`.

## In the code of your app

A [lambda or a method of your app](functions.md) can take a `JsonExpressionValue`. The C# compiler of your app doesn't know the properties of your data, so write `item["price"]` instead of `item.price`.

To call such a method in a test, create the value with `JsonExpressionValue.FromNode(node)`.

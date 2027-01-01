using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class ExpressionTests
{
    // More kinds of values than TestShop has: null, true and false, nested lists, and names that C# reserves.
    private const string ShopJson =
        """
        {
            "order": {
                "id": 12345678901234567890,
                "placedAt": "2026-12-22T09:30:00Z",
                "items": [
                    {
                        "sku": "PEN-01",
                        "name": "pen",
                        "price": 10.10,
                        "quantity": 2,
                        "gift": true,
                        "tags": [
                            "a",
                            "b"
                        ],
                        "discount": 1.5
                    },
                    {
                        "sku": "NB-02",
                        "name": "notebook",
                        "price": 4.50,
                        "quantity": 1,
                        "gift": false,
                        "tags": [
                            "b"
                        ]
                    }
                ],
                "giftMessage": "it's a gift",
                "note": null,
                "code": "12.5"
            },
            "customer": {
                "name": "John Doe",
                "first name": "John",
                "email": "john.doe@example.com",
                "vip": true
            },
            "store": {
                "currency": "NZD",
                "freeShippingOver": 50,
                "shippingFee": 6.00,
                "limit": 1,
                "index": 1,
                "class": "A",
                "rates": {
                    "NZD": 1,
                    "USD": 0.6
                }
            }
        }
        """;

    private const string MemberNamesJson =
        """
        {
            "ToString": "property ToString",
            "Equals": "property Equals",
            "GetType": "property GetType",
            "To": "property To",
            "Properties": "property Properties",
            "Count": 7,
            "Length": 8,
            "JsonExpressionValue": "property JsonExpressionValue",
            "Json": "property Json",
            "get_text": "property get_text",
            "property": "property property",
            "text": " pen "
        }
        """;

    private static readonly CSharpExpressionLanguage _withNullableParameters = new TestCode()
        .WithFunctions("add", "(decimal? left, decimal? right) => (left ?? 0) + (right ?? 0)")
        .WithFunctions("addNumbers", (decimal? left, decimal? right) => (left ?? 0) + (right ?? 0))
        .WithFunctions("addIntegers", (int? left, int? right) => (left ?? 0) + (right ?? 0))
        .BuildLanguage();

    [Theory]
    [InlineData("order.items.Sum(i => i.price * i.quantity)", "24.70")]
    [InlineData("order.items.Where(i => i.price > 5).Select(i => i.name).ToList()", """["pen"]""")]
    [InlineData("order.items.Count()", "2")]
    [InlineData("order.items.Count() == 2", "true")]
    [InlineData("order.items.First().name.ToString().ToUpper()", "\"PEN\"")]
    [InlineData("order.giftMessage.ToString().Length", "11")]
    [InlineData("order.items.OrderByDescending(i => i.price).First().sku", "\"PEN-01\"")]
    [InlineData("$\"{customer.name} owes {order.items.Sum(i => i.price)}\"", "\"John Doe owes 14.60\"")]
    [InlineData(
        "order.items.GroupBy(i => i.sku).Select(g => new { g.Key, n = g.Sum(x => x.quantity) })",
        """[{"Key":"PEN-01","n":2},{"Key":"NB-02","n":1}]""")]
    [InlineData("customer[\"first name\"]", "\"John\"")]
    [InlineData("order.items.Average(i => i.price)", "7.30")]
    [InlineData("order.items.Max(i => i.price)", "10.10")]
    [InlineData("order.items.Min(i => i.price)", "4.50")]
    [InlineData("order.items.Sum(i => i.price) > store.freeShippingOver ? 0 : store.shippingFee", "6.00")]
    [InlineData(
        "order.items.Select(i => new { i.name, total = i.price * i.quantity })",
        """[{"name":"pen","total":20.20},{"name":"notebook","total":4.50}]""")]
    [InlineData(
        "DateTime.Parse(order.placedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal).Year",
        "2026")]
    [InlineData("order.placedAt.ToString().Substring(0, 4)", "\"2026\"")]
    [InlineData("string.Join(\", \", order.items.Select(i => i.name))", "\"pen, notebook\"")]
    [InlineData("Math.Round(order.items[0].price, 1)", "10.1")]
    [InlineData("Math.Max(order.items[0].price, 3)", "10.10")]
    [InlineData("order.items.Take((int)store.limit).Count()", "1")]
    [InlineData("order.items[store.index].name", "\"notebook\"")]
    [InlineData("order.items[0].quantity / 4", "0.5")]
    [InlineData("order.items.Sum(i => i.discount ?? 0)", "1.5")]
    [InlineData("order.items.Where(i => i.gift).Count()", "1")]
    [InlineData("customer.email.ToString().Contains(\"@\")", "true")]
    [InlineData("from i in order.items where i.price > 5 orderby i.name select i.name", """["pen"]""")]
    [InlineData("store.@class", "\"A\"")]
    [InlineData("order.items.SelectMany(i => i.tags).Distinct()", """["a","b"]""")]
    [InlineData("order.items.ToDictionary(i => i.sku, i => i.price)", """{"PEN-01":10.10,"NB-02":4.50}""")]
    [InlineData("store.rates[customer.vip ? \"USD\" : \"NZD\"] * 2", "1.2")]
    [InlineData("-order.items[0].price", "-10.10")]
    [InlineData("((int)order.items[0].quantity).ToString(\"000\")", "\"002\"")]
    [InlineData("customer.vip ? \"a\" : \"b\"", "\"a\"")]
    [InlineData("!customer.vip && order.items.Any()", "false")]
    [InlineData("string.IsNullOrEmpty(order.note)", "true")]
    [InlineData("new[] { \"John Doe\", \"Jane Doe\" }.Contains(customer.name)", "true")]
    [InlineData("order.items.MaxBy(i => i.price).name", "\"pen\"")]
    [InlineData("customer.vip ? order.items[0].price : 0", "10.10")]
    [InlineData(
        "decimal.TryParse(order.code, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal c) ? c : 0",
        "12.5")]
    [InlineData("order.items.Aggregate(0m, (sum, i) => sum + i.price)", "14.60")]
    [InlineData("customer.name.ToString().PadLeft(10)", "\"  John Doe\"")]
    [InlineData("customer.name.ToString()[0]", "\"J\"")]
    [InlineData("order.items.Last().tags[0]", "\"b\"")]
    [InlineData("order.items[^1].name", "\"notebook\"")]
    [InlineData("customer.name.Equals(\"John Doe\")", "true")]
    [InlineData(
        "new { total = order.items.Sum(i => i.price), who = customer }",
        """{"total":14.60,"who":{"name":"John Doe","first name":"John","email":"john.doe@example.com","vip":true}}""")]
    [InlineData("order.items.Sum(i => i.price) * 1.15m", "16.7900")]
    [InlineData("customer.name + '!'", "\"John Doe!\"")]
    [InlineData("store is { rates.USD: var rate } ? rate : 0", "0.6")]
    public void Evaluate_ExpressionOverTheLargerShop_GivesItsJson(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, CreateShopContext()));
    }

    [Theory]
    [InlineData("new[] { \"jane\", \"john\" }.Any(s => customer.email.ToString().StartsWith(s))", "true")]
    [InlineData("order.items.Any(i => i.name.ToString() is var x && x == \"pen\")", "true")]
    [InlineData(
        "$\"{order[\"items\"][0][\"sku\"]}: {(customer.name == \"John Doe\" ? \"yes\" : \"no\")}\"",
        "\"PEN-01: yes\"")]
    public void Evaluate_ExpressionOverTestShop_GivesItsJson(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, TestShop.CreateContext()));
    }

    [Theory]
    [InlineData("3 / 2", "1")]
    [InlineData("JsonSerializer.Serialize(1)", "\"1\"")]
    [InlineData("JsonDocument.Parse(\"[1, 2]\").RootElement.GetArrayLength()", "2")]
    [InlineData("Regex.Replace(\"a1b2\", \"[0-9]\", \"\")", "\"ab\"")]
    [InlineData("new StringBuilder(\"a\").Append('b').ToString()", "\"ab\"")]
    [InlineData("new JsonArray(1, \"a\")", "[1,\"a\"]")]
    [InlineData("new Uri(\"https://example.com/a?b=1\").Query", "\"?b=1\"")]
    [InlineData("CultureInfo.CurrentCulture.Name", "\"\"")]
    [InlineData("new List<int> { 1, 2 }", "[1,2]")]
    [InlineData("1 // one\n", "1")]
    [InlineData("\"\"\"#line \"5\" \"\"\"", "\"#line \\u00225\\u0022 \"")]
    [InlineData("System.Security.Cryptography.SHA256.HashData(new byte[0]).Length", "32")]
    [InlineData("null", "null")]
    [InlineData("default", "null")]
    public void Evaluate_WithoutVariables_GivesItsJson(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression));
    }

    [Fact]
    public void Evaluate_JsonSerializerWithAValue_GivesItsJsonAsText()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ JsonSerializer.Serialize(order.items[0]) }}",
            new CSharpExpressionLanguage(),
            TestShop.CreateContext());

        Assert.Equal("""{"sku":"PEN-01","name":"pen","price":10.10,"quantity":2}""", result!.GetValue<string>());
    }

    [Fact]
    public void Evaluate_ToJsonNode_GivesACopyThatCanBeChanged()
    {
        const string expression =
            """
            JsonNode item = order.items[0].To<JsonNode>();
            item["name"] = "pencil";

            return new { changed = item["name"], original = order.items[0].name };
            """;

        Assert.Equal(
            """{"changed":"pencil","original":"pen"}""",
            TestEvaluator.Evaluate(expression, TestShop.CreateContext()));
    }

    [Theory]
    [InlineData("JsonExpressionValue", "JsonExpressionValue.name")]
    [InlineData("System", "System.name")]
    [InlineData("Equals", "Equals.name")]
    [InlineData("ToString", "ToString.name")]
    [InlineData("Finalize", "Finalize.name")]
    [InlineData("event", "@event.name")]
    [InlineData("name", "name.name")]
    [InlineData("var", "@var.name")]
    [InlineData("Math", "Math.name")]
    [InlineData("_", "_.name")]
    [InlineData("order", "\\u006frder.n\\u0061me")]
    public void Evaluate_VariableNamedLikeSomethingInCSharp_IsRead(string name, string expression)
    {
        ExpressionContext expressionContext = TestEvaluator.WithJson(
            name,
            """
            {
                "name": "pen"
            }
            """);

        Assert.Equal("\"pen\"", TestEvaluator.Evaluate(expression, expressionContext));
    }

    [Fact]
    public void Evaluate_PatternVariableNamedLikeAVariable_HidesItInTheLambda()
    {
        const string expression = "order.items.Any(i => i.name.ToString() is var x && x == \"pen\")";
        ExpressionContext expressionContext = TestShop.CreateContext()
            .WithString("x", "data");

        Assert.Equal("true", TestEvaluator.Evaluate(expression, expressionContext));
        Assert.Equal("\"data\"", TestEvaluator.Evaluate("x", expressionContext));
    }

    [Theory]
    [InlineData("sbyte", "-128", "127", "128")]
    [InlineData("byte", "0", "255", "-1")]
    [InlineData("byte", "0", "255", "256")]
    [InlineData("short", "-32768", "32767", "32768")]
    [InlineData("ushort", "0", "65535", "65536")]
    [InlineData("int", "-2147483648", "2147483647", "2147483648")]
    [InlineData("uint", "0", "4294967295", "4294967296")]
    [InlineData("long", "-9223372036854775808", "9223372036854775807", "9223372036854775808")]
    [InlineData("ulong", "0", "18446744073709551615", "-1")]
    [InlineData("ulong", "0", "18446744073709551615", "18446744073709551616")]
    public void Evaluate_CastToInteger_GivesItsWholeRangeAndRefusesOtherNumbers(
        string type,
        string smallest,
        string largest,
        string tooFar)
    {
        ExpressionContext expressionContext = TestEvaluator.WithJson(
            "data",
            $$"""
            {
                "smallest": {{smallest}},
                "largest": {{largest}},
                "tooFar": {{tooFar}},
                "price": 10.10
            }
            """);

        Assert.Equal(
            $"[{smallest},{largest}]",
            TestEvaluator.Evaluate(
                $"new object[] {{ ({type})data.smallest, ({type})data.largest }}",
                expressionContext));
        Assert.Equal(largest, TestEvaluator.Evaluate($"({type}?)data.largest", expressionContext));
        Assert.Equal(
            "true",
            TestEvaluator.Evaluate($"((object)({type})data.largest).GetType() == typeof({type})", expressionContext));
        TestEvaluator.EvaluateExpectingFailure<OverflowException>($"({type})data.tooFar", expressionContext);
        Assert.Equal(
            "The number is not an integer. Use Math.Round or Math.Truncate first.",
            TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(
                $"({type})data.price",
                expressionContext).Message);
        Assert.Equal(
            "The value is null or missing. Use '??' to give a default.",
            TestEvaluator
                .EvaluateExpectingFailure<InvalidOperationException>($"({type})data.missing", expressionContext)
                .Message);
    }

    // The char and the nint have no conversion of their own. The methods of Math take several number types.
    [Theory]
    [InlineData("(float)order.items[0].price", "10.1")]
    [InlineData("(float?)order.items[0].price", "10.1")]
    [InlineData("(double)order.items[0].price", "10.1")]
    [InlineData("(decimal)order.items[0].price", "10.10")]
    [InlineData("((object)(float)order.items[0].price).GetType() == typeof(float)", "true")]
    [InlineData("(char)(order.items[0].quantity + 63)", "\"A\"")]
    [InlineData("((nint)order.items[0].quantity).ToString()", "\"2\"")]
    [InlineData("Math.Round(order.items[0].price)", "10")]
    [InlineData("Math.Round(order.items[0].price, 1)", "10.1")]
    [InlineData("Math.Max(order.items[0].price, 1)", "10.10")]
    [InlineData("Math.Abs(order.items[0].price)", "10.10")]
    public void Evaluate_NumberForAnotherType_Works(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, TestShop.CreateContext()));
    }

    [Theory]
    [InlineData("sbyte")]
    [InlineData("byte")]
    [InlineData("short")]
    [InlineData("ushort")]
    [InlineData("int")]
    [InlineData("uint")]
    [InlineData("long")]
    [InlineData("ulong")]
    [InlineData("float")]
    [InlineData("double")]
    [InlineData("decimal")]
    public void Evaluate_CastToNullableNumber_GivesNullForNullOrMissing(string type)
    {
        ExpressionContext expressionContext = CreateNullableContext();

        Assert.Equal("null", TestEvaluator.Evaluate($"({type}?)data.missing", expressionContext));
        Assert.Equal("null", TestEvaluator.Evaluate($"({type}?)data.none", expressionContext));
        Assert.Equal("7", TestEvaluator.Evaluate($"({type}?)data.missing ?? 7", expressionContext));
        Assert.Equal("2", TestEvaluator.Evaluate($"({type}?)data.count ?? 7", expressionContext));
        Assert.Equal("true", TestEvaluator.Evaluate($"((object?)({type}?)data.count) is {type}", expressionContext));
        Assert.Equal(
            "The value is a string, not a number.",
            TestEvaluator
                .EvaluateExpectingFailure<InvalidOperationException>($"({type}?)data.name", expressionContext)
                .Message);
    }

    [Fact]
    public void Evaluate_CastToNullableBoolean_GivesNullForNullOrMissing()
    {
        ExpressionContext expressionContext = CreateNullableContext();

        Assert.Equal("null", TestEvaluator.Evaluate("(bool?)data.missing", expressionContext));
        Assert.Equal("null", TestEvaluator.Evaluate("(bool?)data.none", expressionContext));
        Assert.Equal("false", TestEvaluator.Evaluate("(bool?)data.missing ?? false", expressionContext));
        Assert.Equal("true", TestEvaluator.Evaluate("(bool?)data.vip ?? false", expressionContext));
        Assert.Equal(
            "The value is a number, not a boolean.",
            TestEvaluator
                .EvaluateExpectingFailure<InvalidOperationException>("(bool?)data.count", expressionContext)
                .Message);
    }

    // .NET puts the failure of a comparison inside one of its own.
    [Fact]
    public void Evaluate_SortOfValuesOfDifferentKinds_FailsWithTheCauseInside()
    {
        InvalidOperationException exception = TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(
            "data.mixed.OrderBy(item => item)",
            CreateNullableContext());

        Assert.Equal("Cannot compare a number with a string.", exception.InnerException?.Message);
    }

    // Whether the author casts a value to a string or not does not change the order.
    [Theory]
    [InlineData("data.names.Order()", """["apple","Pen","Zebra"]""")]
    [InlineData("data.names.Select(name => (string)name).Order()", """["apple","Pen","Zebra"]""")]
    [InlineData("data.names.OrderByDescending(name => name)", """["Zebra","Pen","apple"]""")]
    [InlineData("data.names.Min()", "\"apple\"")]
    [InlineData("data.dates.Max()", "\"2026-10-01T08:00:00Z\"")]
    public void Evaluate_SortOfTexts_IsTheOrderOfCSharp(string expression, string expected)
    {
        ExpressionContext expressionContext = TestEvaluator.WithJson(
            "data",
            """
            {
                "names": [
                    "Zebra",
                    "apple",
                    "Pen"
                ],
                "dates": [
                    "2026-09-30T23:00:00Z",
                    "2026-10-01T08:00:00Z",
                    "2025-12-31T23:59:59Z"
                ]
            }
            """);

        Assert.Equal(expected, TestEvaluator.Evaluate(expression, expressionContext));
    }

    // The casts to a nullable type are more ways from a JsonExpressionValue to a .NET value. None may make C# unsure
    // which to take.
    [Theory]
    [InlineData("(decimal)data.price", "10.10")]
    [InlineData("(double)data.price + (float)data.count + (long)data.count + (byte)data.count", "16.1")]
    [InlineData("data.missing ?? 0", "0")]
    [InlineData("data.count ?? 0", "2")]
    [InlineData("data.count + 1", "3")]
    [InlineData("1.5m * data.count - data.price / 2 % 3", "0.95")]
    [InlineData("data.count < 3 && data.price >= 10.1m && 1 <= data.count", "true")]
    [InlineData("data.vip ? 1 : 2", "1")]
    [InlineData("!data.vip || data.vip && true", "true")]
    [InlineData("Math.Max(data.price, 1) + Math.Round(data.price) + Math.Abs(data.count)", "22.10")]
    [InlineData("(int?)data.count == data.count", "true")]
    [InlineData("(int?)data.count is int count ? count : 0", "2")]
    [InlineData("$\"{(int?)data.count}{(int?)data.missing}{(bool?)data.vip}\"", "\"2True\"")]
    [InlineData("((nint?)data.count).ToString() + ((nint?)data.missing).HasValue", "\"2False\"")]
    [InlineData("(int)(double?)data.price!", "10")]
    [InlineData("(DayOfWeek?)(int?)data.missing", "null")]
    [InlineData("new decimal?[] { data.count, 1 }.Sum()", "3")]
    [InlineData("new[] { (int?)data.count, (int?)data.missing, null }.Count(number => number is null)", "2")]
    [InlineData("data.numbers.Select(number => (int?)number).Sum()", "3")]
    [InlineData("data.numbers.Sum(number => (decimal?)number ?? 10)", "13")]
    [InlineData("add(data.count, 1) + add((decimal?)data.missing, null)", "3")]
    [InlineData("addNumbers(data.count, 1)", "3")]
    [InlineData("addIntegers((int?)data.count, (int?)data.missing)", "2")]
    public void Evaluate_NumbersAndBooleansBesideTheCastsToNullable_AreNotAmbiguous(
        string expression,
        string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, _withNullableParameters, CreateNullableContext()));
    }

    // Without a cast, C# has only the conversions to decimal and bool. With one to decimal? or bool? to choose from as
    // well, a missing value next to a nullable C# value would give null or false, and Sum would leave it out.
    [Theory]
    [InlineData("add(data.missing, 1)")]
    [InlineData("addNumbers(data.missing, 1)")]
    [InlineData("((Func<decimal?>)(() => data.missing))()")]
    [InlineData("((Func<bool?>)(() => data.none))()")]
    [InlineData("data.missing < (decimal?)5")]
    [InlineData("data.missing > data.numbers.Take(2).Select(number => (int?)number).Max()")]
    [InlineData("data.count >= data.none")]
    [InlineData("data.numbers.Sum(number => number)")]
    [InlineData("data.numbers.Average(number => number)")]
    [InlineData("data.missing ? 1 : 2")]
    [InlineData("!data.missing")]
    [InlineData("data.numbers.Where(number => data.missing).Count()")]
    [InlineData("Math.Round(data.missing, 1)")]
    public void Evaluate_NullOrMissingValueWhereANumberOrBooleanIsNeeded_Fails(string expression)
    {
        Assert.Equal(
            "The value is null or missing. Use '??' to give a default.",
            TestEvaluator
                .EvaluateExpectingFailure<InvalidOperationException>(
                    expression,
                    _withNullableParameters,
                    CreateNullableContext())
                .Message);
    }

    [Theory]
    [InlineData(
        "$\"{order.items[0].name:dd MMM yyyy}\"",
        "The format 'dd MMM yyyy' is for a number, but the value is a string. For a date, use To<DateTimeOffset>() "
        + "first.")]
    [InlineData("$\"{order.items:F1}\"", "The format 'F1' is for a number, but the value is an array.")]
    [InlineData("$\"{order:F1}\"", "The format 'F1' is for a number, but the value is an object.")]
    [InlineData(
        "$\"{((JsonExpressionValue)true):F1}\"",
        "The format 'F1' is for a number, but the value is a boolean.")]
    public void Evaluate_FormatOfAValueThatIsNotANumber_Throws(string expression, string expected)
    {
        Assert.Equal(
            expected,
            TestEvaluator
                .EvaluateExpectingFailure<InvalidOperationException>(expression, TestShop.CreateContext())
                .Message);
    }

    [Theory]
    [InlineData("$\"{order.items[0].name,6}|{order.missing:F1}|{order.items[0].price:F1}\"", "\"   pen||10.1\"")]
    [InlineData("string.Format(\"{0}|{1:F1}\", order.items[0].name, order.items[0].price)", "\"pen|10.1\"")]
    public void Evaluate_NoFormatOrANumber_Works(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, TestShop.CreateContext()));
    }

    // Each public member hides a data property with its name, so a new one breaks the stored expressions that read
    // such a property with a dot. Make it an extension method instead, because a property comes before that.
    [Fact]
    public void JsonExpressionValue_PublicMembers_AreOnlyTheDocumentedOnes()
    {
        string[] documented =
        [
            "Equals",
            "FromNode",
            "GetHashCode",
            "GetProperty",
            "GetType",
            "JsonExpressionValue",
            "ReferenceEquals",
            "ToString",
        ];

        // An operator and an indexer have no name in an expression.
        IEnumerable<string> members = typeof(JsonExpressionValue)
            .GetMembers(
                BindingFlags.Public
                | BindingFlags.Instance
                | BindingFlags.Static
                | BindingFlags.FlattenHierarchy)
            .Where(member => member is not MethodBase { IsSpecialName: true }
                && !(member is PropertyInfo property && property.GetIndexParameters().Length > 0))
            .Select(member => member.Name)
            .Append(nameof(JsonExpressionValue))
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(documented, members);
    }

    [Theory]
    [InlineData("data[\"ToString\"]", "\"property ToString\"")]
    [InlineData("data[\"JsonExpressionValue\"]", "\"property JsonExpressionValue\"")]
    [InlineData("data.Json", "\"property Json\"")]
    [InlineData("data.To", "\"property To\"")]
    [InlineData("data.To + data.text.To<string>()", "\"property To pen \"")]
    [InlineData("data.Properties + data.Properties().First().Key", "\"property PropertiesToString\"")]
    [InlineData("data.Count + data.Length", "15")]
    [InlineData("data.Count + data.Properties().Count()", "19")]
    [InlineData("data.text + data.get_text + data.property", "\" pen property get_textproperty property\"")]
    [InlineData("data is { text: var text, To: var to } ? $\"{to}{text}\" : null", "\"property To pen \"")]
    [InlineData("data?.text?.To<string>()", "\" pen \"")]
    public void Evaluate_PropertyNamedLikeAMember_ReadsTheProperty(string expression, string expected)
    {
        Assert.Equal(expected, TestEvaluator.Evaluate(expression, TestEvaluator.WithJson("data", MemberNamesJson)));
    }

    [Theory]
    [InlineData("data.ToString")]
    [InlineData("data.Equals")]
    [InlineData("data.GetType")]
    [InlineData("data.JsonExpressionValue")]
    public void Evaluate_PropertyNamedLikeAMemberOfObject_FailsWithADot(string expression)
    {
        TestEvaluator.EvaluateExpectingFailure<InvalidOperationException>(
            expression,
            TestEvaluator.WithJson("data", MemberNamesJson));
    }

    [Theory]
    [InlineData("""{ "note": null, "items": null }""", "null", "null")]
    [InlineData("""{ }""", "null", "null")]
    [InlineData("""{ "note": "Call first.", "items": [] }""", "\"Call first.\"", "0")]
    [InlineData("""{ "note": { "text": 1 }, "items": [ { "price": 1.50 }, { } ] }""", """{"text":1}""", "1.50")]
    public void Evaluate_DocumentsOfOtherShapes_Compile(string order, string expectedNote, string expectedTotal)
    {
        ExpressionContext expressionContext = TestEvaluator.WithJson("order", order);

        Assert.Equal(expectedNote, TestEvaluator.Evaluate("order.note", expressionContext));
        Assert.Equal(expectedTotal, TestEvaluator.Evaluate("order.items?.Sum(i => i.price ?? 0)", expressionContext));
    }

    [Fact]
    public void Evaluate_ThreadWithAnotherCulture_IsInvariantAndRestoresIt()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo german = CultureInfo.GetCultureInfo("de-DE");
        CultureInfo.CurrentCulture = german;
        try
        {
            Assert.Equal(
                "\"10.10 10.5\"",
                TestEvaluator.Evaluate("$\"{order.items[0].price} {10.5}\"", TestShop.CreateContext()));

            // Calculated only while the result is written.
            Assert.Equal("[\"1.5\"]", TestEvaluator.Evaluate("new[] { 1.5 }.Select(n => n.ToString())"));
            Assert.Same(german, CultureInfo.CurrentCulture);

            TestEvaluator.EvaluateExpectingFailure<FormatException>("int.Parse(\"x\")");
            Assert.Same(german, CultureInfo.CurrentCulture);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    private static ExpressionContext CreateShopContext()
    {
        return JsonNode.Parse(ShopJson)!.AsObject().Aggregate(
            new ExpressionContext(),
            (expressionContext, variable) => expressionContext
                .WithNode(variable.Key, variable.Value));
    }

    private static ExpressionContext CreateNullableContext()
    {
        return TestEvaluator.WithJson(
            "data",
            """
            {
                "none": null,
                "name": "pen",
                "count": 2,
                "vip": true,
                "price": 10.10,
                "mixed": [
                    1,
                    "pen"
                ],
                "numbers": [
                    1,
                    2,
                    null
                ]
            }
            """);
    }
}

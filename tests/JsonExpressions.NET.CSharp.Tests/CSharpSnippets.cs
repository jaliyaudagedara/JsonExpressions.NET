namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// C# as people write it, with every kind of text and comment.
/// </summary>
internal static class CSharpSnippets
{
    private static readonly string[] _all =
    [
        """
        var customer = customers[0];
        var folder = @"C:\temp\";

        return $"{folder}{customer.firstName}\n";
        """,
        """
        new { customer = new { name = "Jane" }}
        """,
        """
        "a }} b"
        """,
        """
        "say \"hi\""
        """,
        """"
        """a "quoted" word"""
        """",
        """
        $"{string.Concat("it's", " ok")}"
        """,
        """
        System.Text.RegularExpressions.Regex.IsMatch((string)text, @"^\w\d")
        """,
        """
        // it's a comment with }} and "
        return customers[0].firstName;
        """,
        """
        text.ToString().Split('\n').Length
        """,
        """
        path.ToString().Split('\\').Length
        """,
        """
        '"'.ToString()
        """,
        """
        customers[0].firstName
        """,
        """"
        return """{"a":{"b":1}}""";
        """",
        """
        string n = "x"; return $"{n}'s {{literal}}";
        """,
        """
        if (true) { return @"\"; } return "";
        """,
        """
        return 1 /* }} */ + 1;
        """,
        """"
        return $$"""{{{customers.Count()}}}""";
        """",
        """
        // C# #1
        return $"{12.5m:#,##0.0} #";
        """,
    ];

    // Short ones, which are added to each other.
    private static readonly string[] _parts =
    [
        """
        "a }} b"
        """,
        """
        "say \"hi\""
        """,
        """
        '\''.ToString()
        """,
        """
        '\u0027'.ToString()
        """,
        """
        '\\'.ToString()
        """,
        """
        '"'.ToString()
        """,
        """
        "\\"
        """,
        """
        @"C:\"
        """,
        """
        $"{4 / 2}}}"
        """,
        """"
        """a "b" c"""
        """",
        """
        "</p>"
        """,
        """
        "a/b".Split('/').Length
        """,
        """
        /* }} */ 1
        """,
    ];

    public static TheoryData<string> Parts => [.. _parts];

    public static TheoryData<string> All => [.. _all];
}

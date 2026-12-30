namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// C# as people write it, with every kind of text and comment.
/// </summary>
internal static class CSharpSnippets
{
    private static readonly string[] _all =
    [
        """
        new { firstName = "Jane" }
        """,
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
        customers.Where(c => c.firstName == "Jane").Select(c => new { c.firstName })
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
        """
        return customers.First(c => c.firstName == "Jane");
        """,
        """
        return @"C:\temp\" + "x";
        """,
        """
        return System.Text.RegularExpressions.Regex.IsMatch("12", @"^\d+$");
        """,
        """"
        return @"say ""hi""";
        """",
        """"
        return """say "hi" now""";
        """",
        """"
        return """5" long""";
        """",
        """"
        return """{"a":{"b":1}}""";
        """",
        """"
        return """a"}}"b""";
        """",
        """"
        return """C:\""";
        """",
        """
        string n = "x"; return $"{n}'s {{literal}}";
        """,
        """
        return $"{string.Join(", ", new[] { "a", "b" })}";
        """,
        """
        return $"{string.Concat("it's", "x")}";
        """,
        """
        return "a\"b".IndexOf('"');
        """,
        """
        return "a}}b".Split('}').Length;
        """,
        """
        return @"a\b".IndexOf('\\');
        """,
        """
        return new { a = new { b = 1 }};
        """,
        """
        // don't
        return 1;
        """,
        """
        return "}}".Length;
        """,
        """
        return "a\nb".Length;
        """,
        """
        if (true) { return @"\"; } return "";
        """,
        """
        return @"\";
        """,
        """
        return (int)'\n';
        """,
        """
        return (int)'\\';
        """,
        """
        return (int)'\'';
        """,
        """
        return (int)'\u0041';
        """,
        """
        return (int)'\t';
        """,
        """
        return (int)'\"';
        """,
        """
        return (int)'\b';
        """,
        """
        return "a\nb".Split('\n').Length;
        """,
        """
        return customers.Count();
        """,
        """
        return 1 /* }} */ + 1;
        """,
        """"
        return $$"""{{{customers.Count()}}}""";
        """",
        """
        '\''.ToString()
        """,
        """
        '\u0041'.ToString()
        """,
        """
        '\t'.ToString()
        """,
        """
        (int)'\0'
        """,
        """
        (int)'\b'
        """,
        """
        (int)'\x41'
        """,
        """
        text.ToString().Replace('\n', ' ').Split(' ').Length
        """,
        """
        '#'.ToString()
        """,
        """
        // C# #1
        return $"{12.5m:#,##0.0} #";
        """,
        """
        1 + 1
        """,
    ];

    public static TheoryData<string> All => new(_all);
}

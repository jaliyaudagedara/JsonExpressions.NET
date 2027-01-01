namespace JsonExpressions.NET.JavaScript.Tests;

/// <summary>
/// JavaScript as people write it, with every kind of text, comment and regular expression.
/// </summary>
internal static class JavaScriptSnippets
{
    private static readonly string[] _all =
    [
        """
        ({ firstName: "Jane" })
        """,
        """
        let customer = customers[0];

        customer.firstName = "Jane"; // it's new
        customer.lastName = 'Roe';

        return customer;
        """,
        """
        ({ customer: { name: "Jane" }})
        """,
        """
        "a }} b"
        """,
        """
        "say \"hi\""
        """,
        """
        text.replace(/"/g, '')
        """,
        """
        /[{"}]/.test(text)
        """,
        """
        /* }} " */ customers[0].firstName
        """,
        """
        text.split("\n").length
        """,
        """
        text.split('\n').length
        """,
        """
        path.split('\\').length
        """,
        """
        text.replace(/\bb/, 'X')
        """,
        """
        /^\d{3}-\d{2}$/.test("123-45")
        """,
        """
        /[/]/.test("a/b")
        """,
        """
        `${customers.map(c => `${c.firstName}'s`).join(", ")}`
        """,
        """
        `${{a:1}.a}`
        """,
        """
        if (true) { if (true) { return 1; }} return 2;
        """,
        """
        customers.length // count
        """,
        """
        /a{2}}/.test("aa}")
        """,
        """
        'a\\b'.replace(/\\/g, '/')
        """,
        """
        /api\/v1/.test('/api/v1')
        """,
        """
        'a/b/c'.split(/\//).length
        """,
        """
        /(a\/)+b/.test('a/a/b') ? /a/.test('a') / 2 : 0
        """,
        """
        /a/.test('a') / 2
        """,
    ];

    // Valid JSON when typed on one line, and code after JSON has read the backslashes.
    private static readonly string[] _followJsonOnOneLine =
    [
        """
        /\\d/.test('\\d')
        """,
        """
        'a\\b'.length
        """,
        """
        'a\\nb\/c'
        """,
        """
        ['a','b'].join('\\n') + '\/'
        """,
    ];

    public static TheoryData<string> All => [.. _all];

    public static TheoryData<string> FollowJsonOnOneLine => [.. _followJsonOnOneLine];
}

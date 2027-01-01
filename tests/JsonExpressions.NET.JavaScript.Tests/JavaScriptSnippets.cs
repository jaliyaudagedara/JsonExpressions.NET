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
        /a\/(b)/i.test('a/b')
        """,
        """
        '/orders/7/'.replace(/^\/|\/$/g, '')
        """,
        """
        /^https?:\/\/[^\/]+\/orders/.test('https://example.com/orders')
        """,
        """
        '2026/12/22'.replace(/([0-9]+)\/([0-9]+)\/([0-9]+)/g, '$3-$2-$1')
        """,
        """
        /a/['source'] + 'a/b'
        """,
        """
        /\\/.test(path) ? 4 / 2 / 1 : 0
        """,
        """
        /(a\/)+b/.test('a/a/b') ? /a/.test('a') / 2 : 0
        """,
        """
        /a/.test('a') / 2
        """,
        """
        const open = /</g // it's }}
        return 'a<b'.replace(open, '&lt;')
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

    // Short ones, which are added to each other.
    private static readonly string[] _parts =
    [
        """
        "a }} b"
        """,
        """
        'it\'s'
        """,
        """
        "C:\\temp"
        """,
        """
        '</p>'
        """,
        """
        '\n'
        """,
        """
        `${ 4 / 2 }}}`
        """,
        """
        /<\/i>/.test('a</i>')
        """,
        """
        'a</i>b'.replace(/<\/i|b/g, '')
        """,
        """
        'a</b>'.replace(/<\/(b)/g, '$1')
        """,
        """
        '</</'.replace(/</g, '&lt;')
        """,
        """
        /[/"]/.test(text)
        """,
        """
        'a/b'.split(/\//).length
        """,
        """
        /\d+/.test(text)
        """,
        """
        /* }} */ 1
        """,
        """
        (text.length / 2)
        """,
        """
        path.split("\\").length
        """,
    ];

    public static TheoryData<string> Parts => [.. _parts];

    public static TheoryData<string> All => [.. _all];

    public static TheoryData<string> FollowJsonOnOneLine => [.. _followJsonOnOneLine];
}

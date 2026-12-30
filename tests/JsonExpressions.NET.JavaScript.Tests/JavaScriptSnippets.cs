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
        text.match(/\d+/)[0]
        """,
        """
        /[{"}]/.test(text)
        """,
        """
        `Hi ${customers.map(c => `${c.firstName}'s`).join(", ")}`
        """,
        """
        customers.filter(c => c.firstName === "Jane").map(c => ({ name: c.firstName }))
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
        customers[0].firstName
        """,
        """
        customers.find(c => c.firstName === "Jane")
        """,
        """
        /^\d{3}-\d{2}$/.test("123-45")
        """,
        """
        ["a","b"].join("\n")
        """,
        """
        "Jane Doe".replace(/\bDoe\b/, "Roe")
        """,
        """
        name.replace(/"/g, "")
        """,
        """
        name.replace(/'/g, "''")
        """,
        """
        /[^"]+/.exec('say "hi"')[0]
        """,
        """
        /}}/.test("a}}")
        """,
        """
        /[/]/.test("a/b")
        """,
        """
        /https?:\/\//.test("http://x")
        """,
        """
        "a//b".split(/[//]/).length
        """,
        """
        `Hello ${customers[1].firstName}!`
        """,
        """
        `${customers.map(c => `${c.firstName} ${c.lastName}`).join(", ")}`
        """,
        """
        `${customers.map(c => `${c.firstName}'s`).join(", ")}`
        """,
        """
        `${{a:1}.a}`
        """,
        """
        ({ a: { b: 1 }})
        """,
        """
        if (true) { if (true) { return 1; }} return 2;
        """,
        """
        // don't
        return 1;
        """,
        """
        /* a " b */ 1
        """,
        """
        "}}".length
        """,
        """
        customers.length // count
        """,
        """
        10 / 2 / 5
        """,
        """
        "it's".length
        """,
        """
        /a{2}}/.test("aa}")
        """,
        """
        '<a href="x">' + "</a>"
        """,
        """
        "don't".replace(/[^a-z']/g, "")
        """,
        """
        (10 / 2) + "/" + '"'
        """,
        """
        'a\nb'.length
        """,
        """
        'a\tb'.length
        """,
        """
        'a/b'.replace(/\//g, '-')
        """,
        """
        'a\\b'.replace(/\\/g, '/')
        """,
        """
        /^\d+$/.test('12')
        """,
        """
        'Jane Doe'.replace(/\bDoe\b/, 'Roe')
        """,
        """
        '\u0041'
        """,
        """
        'it\'s'
        """,
        """
        `a\nb`.length
        """,
        """
        customers.length
        """,
        """
        (customers.length) / 2
        """,
        """
        [1,2].map(x => { return x / 2 })[1] / 1
        """,
        """
        [1].map(x => { return /a}}/.test('a}}') })[0]
        """,
        """
        /^a\d/.test(text)
        """,
        """
        '\t'.length
        """,
        """
        path.split(/[\\]/).length
        """,
        """
        /api\/v1/.test('/api/v1')
        """,
        """
        /^http:\/\/x/.test('http://x')
        """,
        """
        /x\/api/i.test('X/API')
        """,
        """
        'api/v1'.match(/api\/(v1)/)[1]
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
        """
        /a/ in ({})
        """,
        """
        /a/ instanceof RegExp
        """,
        """
        /a/g
        / 2 / 1
        """,
        """
        1 + 1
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
        'C:\\temp'.length
        """,
        """
        path.split(/[\\/]/).length
        """,
        """
        new RegExp('\\d+').test('12')
        """,
        """
        /a\/(b)/i.test('a/b')
        """,
        """
        String.raw`a\\b`.length
        """,
    ];

    public static TheoryData<string> All => new(_all);

    public static TheoryData<string> FollowJsonOnOneLine => new(_followJsonOnOneLine);
}

namespace JsonExpressions.NET.Tests;

/// <summary>
/// The rows of the facts about expressions on several lines. In an expression, <c>&lt;br&gt;</c> stands for a line
/// break.
/// </summary>
public static class SeveralLinesData
{
    private static readonly string[] _lineBreaks = ["\n", "\r\n", "\r"];

    private static readonly (string Expression, string ExpectedJson)[] _commentRows =
    [
        ("order.items[0].quantity // don't count the rest<br> + 1", "3"),
        ("order.items[0].quantity /* it's { one */ + 1", "3"),
        ("order.items[0].quantity /* }} */ + 1", "3"),
        ("order.items[0].quantity /* one<br> } two */ + 1", "3"),
        ("<br>1 +<br>1 // done }}<br>", "2"),
        ("1 + 1<br>// that's the last line<br>", "2"),
        ("// \"first<br>/* 'second */ 1 + 1", "2"),
        ("\"http://example.com/*\" // a comment after a text<br>", "\"http://example.com/*\""),
        ("order.items[0].quantity / order.items[1].quantity // 2 / 1<br>", "2"),
    ];

    public static TheoryData<string, string, string> CommentsWithEachLineBreak => new(
        from row in _commentRows
        from lineBreak in _lineBreaks
        select (row.Expression, row.ExpectedJson, lineBreak));

    public static TheoryData<string> LineBreaks => new(_lineBreaks);
}

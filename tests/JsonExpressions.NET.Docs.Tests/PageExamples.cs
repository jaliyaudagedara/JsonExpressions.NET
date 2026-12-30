using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace JsonExpressions.NET.Docs.Tests;

/// <summary>
/// An example with the result that its page gives: JSON, or <c>Error:</c> and the message of the inner exception.
/// </summary>
internal sealed record Example(int Line, string Language, string Text, string Result);

/// <summary>
/// What a page says that the C# block above a line prints.
/// </summary>
internal sealed record Output(int Line, string Language, string Text);

/// <summary>
/// The examples of a page that have a result. A page writes one in three ways: in a table, in the column before the one
/// named <c>Result</c>.
/// </summary>
internal sealed partial class PageExamples
{
    private const string ResultColumn = "Result";
    private const string ExampleColumn = "Example";
    private const string OutputStart = "prints:";
    private const string ExampleBlock = "text";

    private static readonly ConcurrentDictionary<Page, PageExamples> _read = new();

    private readonly Page _page;

    private PageExamples(Page page)
    {
        _page = page;
        Problems.AddRange(page.Problems);

        foreach (TextLine line in page.Lines)
        {
            if (line.Header is not null)
            {
                ReadRow(line, line.Header);
                continue;
            }

            foreach (Match match in SentencePattern().Matches(line.Text))
            {
                string? language = match.Groups[3].Success ? match.Groups[3].Value : line.Language;
                Add(line.Line, language, match.Groups[1].Value, InBackticks(match.Groups[2].Value));
            }

            if (NoResultPattern().IsMatch(line.Text))
            {
                AddProblem(
                    line.Line,
                    "an expression in backticks is followed by other code in the same sentence, so it may be a "
                    + "result that isn't checked. Write `${{ expression }}` gives `result`, or put a full stop "
                    + "between them.");
            }

            bool isOutput = line.Text.Contains("his prints", StringComparison.Ordinal);

            if (isOutput && !line.Text.EndsWith(OutputStart, StringComparison.Ordinal))
            {
                AddProblem(
                    line.Line,
                    $"write what a program prints as a line that ends with '{OutputStart}', with the output in a "
                    + "block below it.");
            }
        }

        foreach (Block block in page.Blocks.Where(block => block.Info != Page.Code))
        {
            Match result = BlockResultPattern().Match(block.After);

            if (block.Before.EndsWith(OutputStart, StringComparison.Ordinal))
            {
                Outputs.AddRange(Page.LanguagesOf(block.Language)
                    .Select(language => new Output(block.Line, language, block.Text)));
            }
            else if (block.Info == ExampleBlock && result.Success)
            {
                Add(block.Line, block.Language, block.Text, result.Groups[1].Value);
            }
            else if (block.Info == ExampleBlock && ExpressionPattern().IsMatch(block.Text))
            {
                AddProblem(
                    block.Line,
                    $"a {ExampleBlock} block with an expression is an example. Write its result as the next line: "
                    + "This gives `result`.");
            }
        }
    }

    public List<Example> Examples { get; } = [];

    public List<Output> Outputs { get; } = [];

    public List<string> Problems { get; } = [];

    public static PageExamples Of(Page page)
    {
        return _read.GetOrAdd(page, static page => new PageExamples(page));
    }

    private static string InBackticks(string text)
    {
        return $"`{text}`";
    }

    private static bool IsExample(string cell)
    {
        return OnlyCodePattern().IsMatch(cell) && ExpressionPattern().IsMatch(cell);
    }

    private void ReadRow(TextLine row, IReadOnlyList<string> header)
    {
        IReadOnlyList<string> cells = Page.Cells(row.Text);
        int result = header.ToList().IndexOf(ResultColumn);

        if (cells.SequenceEqual(header) || cells.All(cell => cell.Trim('-', ':').Length == 0))
        {
            return;
        }

        Match example = result > 0 && cells.Count == header.Count
            ? OnlyCodePattern().Match(cells[result - 1])
            : Match.Empty;

        if (example.Success)
        {
            Add(row.Line, row.Language, example.Groups[1].Value, cells[result]);
        }
        else if (result >= 0)
        {
            AddProblem(
                row.Line,
                $"the cell before the {ResultColumn} column must be one example in backticks, and nothing else.");
        }
        else if (cells.Where((cell, column) => header.ElementAtOrDefault(column) != ExampleColumn).Any(IsExample))
        {
            AddProblem(
                row.Line,
                $"the table has an expression, but no column named {ResultColumn}. Name the column after the "
                + $"expressions {ResultColumn}, or name the column of the expressions {ExampleColumn} if the table "
                + "shows no results.");
        }
    }

    private void Add(int line, string? language, string text, string result)
    {
        Match read = ResultPattern().Match(result);

        if (!read.Success)
        {
            AddProblem(
                line,
                $"the check can't read the result '{result}'. Start it with the result in backticks, or with "
                + "'Error: ' and the message of the inner exception in backticks.");

            return;
        }

        string expected = read.Groups[1].Value + read.Groups[2].Value;

        try
        {
            _ = read.Groups[1].Length > 0 ? null : JsonNode.Parse(expected);
        }
        catch (JsonException)
        {
            AddProblem(line, $"the result `{expected}` is not JSON. Write text in quotes, as in `\"NZD\"`.");

            return;
        }

        Examples.AddRange(Page.LanguagesOf(language).Select(each => new Example(line, each, text, expected)));
    }

    private void AddProblem(int line, string message)
    {
        Problems.Add($"{_page.Path} line {line}: {message}");
    }

    [GeneratedRegex(@"\$\{\{\s*\S[\s\S]*?\}\}")]
    private static partial Regex ExpressionPattern();

    [GeneratedRegex(@"`([^`]*\$\{\{[^`]*)` gives `([^`]+)`(?: in (JavaScript|C#)(?!\w))?")]
    private static partial Regex SentencePattern();

    [GeneratedRegex(@"`[^`]*\$\{\{\s*[^\s`][^`]*\}\}[^`]*`(?! gives `)[^`.]*`(?![^`]*\$\{\{)[^`]+`")]
    private static partial Regex NoResultPattern();

    [GeneratedRegex(@"^This gives (`[^`]+`)")]
    private static partial Regex BlockResultPattern();

    [GeneratedRegex(@"^`([^`]+)`$")]
    private static partial Regex OnlyCodePattern();

    [GeneratedRegex(@"^(Error: )?`([^`]+)`")]
    private static partial Regex ResultPattern();
}

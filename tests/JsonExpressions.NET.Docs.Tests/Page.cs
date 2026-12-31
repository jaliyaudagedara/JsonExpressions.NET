using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace JsonExpressions.NET.Docs.Tests;

/// <summary>
/// A fenced block. Its line is that of its first line of code.
/// </summary>
internal sealed record Block(int Line, string? Language, string Info, string Text, string Before)
{
    public string After { get; set; } = string.Empty;

    public int LastLine => Line + Text.Count(character => character == '\n');
}

/// <summary>
/// A line of text outside the blocks. A row of a table has the header of its table.
/// </summary>
internal sealed record TextLine(int Line, string? Language, string Text, IReadOnlyList<string>? Header);

/// <summary>
/// A page, read line by line. The language of a line is that of its folder, of the last heading that names one
/// language, or of the last sentence that starts with "In JavaScript" or "In C#".
/// </summary>
internal sealed partial class Page
{
    public const string JavaScript = "JavaScript";
    public const string CSharp = "C#";
    public const string Code = "csharp";

    private const string Fence = "```";

    // The languages that the blocks of the pages are written in. The check looks for its blocks by these names.
    private static readonly string[] _blockLanguages = [Code, "text", "json", "shell"];
    private const string Solution = "JsonExpressions.NET.slnx";

    private static readonly ConcurrentDictionary<string, Page> _read = new(StringComparer.Ordinal);

    private Page(string path)
    {
        string[] lines = File.ReadAllLines(System.IO.Path.Combine(Root, path));
        string? ofFolder = LanguageOfFolder(path);
        Language = ofFolder;
        string? language = null;
        IReadOnlyList<string>? header = null;
        string before = string.Empty;
        Block? last = null;
        Path = path;

        for (int index = 0; index < lines.Length; index++)
        {
            string line = lines[index];

            if (line.TrimStart().StartsWith(Fence, StringComparison.Ordinal))
            {
                int end = Array.FindIndex(lines, index + 1, other => other.Trim() == Fence);
                string info = line.Trim()[Fence.Length..];

                if (end < 0 || line != line.Trim() || lines[end] != Fence || !_blockLanguages.Contains(info))
                {
                    Problems.Add(
                        $"{path} line {index + 1}: a block starts with {Fence} and one of "
                        + $"{string.Join(", ", _blockLanguages)}, and ends with {Fence}, with no spaces around them.");
                    end = end < 0 ? lines.Length : end;
                }

                string text = string.Join('\n', lines[(index + 1)..end]);
                last = new Block(index + 2, ofFolder ?? language, info, text, before);
                Blocks.Add(last);
                before = string.Empty;
                index = end;
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                header = null;
                continue;
            }

            Match heading = HeadingPattern().Match(line);
            bool isRow = line.StartsWith('|');
            Match start = isRow || line.StartsWith('-') ? Match.Empty : StartOfLanguagePattern().Match(line);

            if (heading.Success)
            {
                language = LanguageOfHeading(line);
                Anchors.Add(Anchor(heading.Groups[1].Value));
            }
            else if (start.Success)
            {
                language = start.Groups[1].Value;
            }

            header = !isRow ? null : header ?? Cells(line);
            Lines.Add(new TextLine(index + 1, ofFolder ?? language, line, header));
            before = line;
            last?.After = last.After.Length == 0 ? line : last.After;
        }
    }

    public static string Root { get; } = FindRoot();

    public static IReadOnlyList<string> Languages { get; } = [JavaScript, CSharp];

    /// <summary>
    /// The pages that are checked.
    /// </summary>
    public static IReadOnlyList<Page> All { get; } =
    [
        .. new[] { "README.md", "samples/README.md" }
            .Concat(Directory
                .EnumerateFiles(System.IO.Path.Combine(Root, "docs"), "*.md", SearchOption.AllDirectories)
                .Select(file => System.IO.Path.GetRelativePath(Root, file).Replace('\\', '/'))
                .Order(StringComparer.Ordinal))
            .Select(Get),
    ];

    /// <summary>
    /// The path from the repository root, with <c>/</c> between its parts.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// The language of a page in the folder of one language.
    /// </summary>
    public string? Language { get; }

    public List<Block> Blocks { get; } = [];

    public List<TextLine> Lines { get; } = [];

    /// <summary>
    /// What the page writes in a way that the check can't read.
    /// </summary>
    public List<string> Problems { get; } = [];

    /// <summary>
    /// The anchors that GitHub gives the headings.
    /// </summary>
    public HashSet<string> Anchors { get; } = new(StringComparer.Ordinal);

    public static Page Get(string path)
    {
        return _read.GetOrAdd(path, static path => new Page(path));
    }

    /// <summary>
    /// Gives the languages that a line or a block is for.
    /// </summary>
    public static IReadOnlyList<string> LanguagesOf(string? language)
    {
        return language is null ? Languages : [language];
    }

    /// <summary>
    /// Splits a row of a table into its cells. A <c>\|</c> is a <c>|</c> inside a cell.
    /// </summary>
    public static IReadOnlyList<string> Cells(string row)
    {
        return [.. CellEndPattern().Split(row.Trim().Trim('|')).Select(cell => cell.Trim().Replace(@"\|", "|"))];
    }

    private static string? LanguageOfFolder(string path)
    {
        if (path.StartsWith("docs/javascript/", StringComparison.Ordinal))
        {
            return JavaScript;
        }

        return path.StartsWith("docs/csharp/", StringComparison.Ordinal) ? CSharp : null;
    }

    private static string? LanguageOfHeading(string line)
    {
        bool isJavaScript = line.Contains(JavaScript, StringComparison.Ordinal);
        bool isCSharp = line.Contains(CSharp, StringComparison.Ordinal);

        if (isJavaScript == isCSharp)
        {
            return null;
        }

        return isJavaScript ? JavaScript : CSharp;
    }

    private static string Anchor(string heading)
    {
        return NotInAnchorPattern().Replace(heading.ToLowerInvariant(), string.Empty).Replace(' ', '-');
    }

    private static string FindRoot()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);

        while (folder is not null && !File.Exists(System.IO.Path.Combine(folder.FullName, Solution)))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException($"No folder above {AppContext.BaseDirectory} has {Solution}.");
    }

    [GeneratedRegex(@"^#{1,6} +(.*?)\s*$")]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"(?:^|[.:] )In (JavaScript|C#)[,:]")]
    private static partial Regex StartOfLanguagePattern();

    [GeneratedRegex(@"(?<!\\)\|")]
    private static partial Regex CellEndPattern();

    [GeneratedRegex(@"[^\p{L}\p{N} _-]")]
    private static partial Regex NotInAnchorPattern();
}

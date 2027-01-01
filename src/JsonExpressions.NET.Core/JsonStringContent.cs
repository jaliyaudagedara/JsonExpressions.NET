using System.Globalization;
using System.Text;

namespace JsonExpressions.NET;

/// <summary>
/// The characters that text stands for as the content of a JSON string, up to where JSON does not allow it.
/// </summary>
internal sealed class JsonStringContent
{
    private const string Escapes = "\"\\/bfnrt";

    private const string EscapedCharacters = "\"\\/\b\f\n\r\t";

    // Where each character starts in the text that was read, and where reading stopped.
    private readonly List<int> _starts = [];

    private JsonStringContent(ReadOnlySpan<char> text)
    {
        StringBuilder characters = new();
        int index = 0;
        char previous = '\0';

        while (index < text.Length)
        {
            int length = ReadCharacter(text[index..], out char character);

            // Half of a surrogate pair is no value that System.Text.Json reads.
            if (length == 0 || char.IsHighSurrogate(previous) != char.IsLowSurrogate(character))
            {
                break;
            }

            characters.Append(character);
            _starts.Add(index);
            index += length;
            previous = character;
        }

        _starts.Add(index);
        Characters = characters.ToString();
    }

    public string Characters { get; }

    public static JsonStringContent Read(ReadOnlySpan<char> text)
    {
        return new JsonStringContent(text);
    }

    /// <summary>
    /// Returns whether text has both <c>/</c> and <c>\/</c>. Most programs write every slash the same way, so a
    /// person typed these: a regular expression has plain slashes around it, and escaped ones inside. Programs also
    /// write only the slash of <c>&lt;/</c> as <c>&lt;\/</c>, for HTML, so that one does not count.
    /// </summary>
    public static bool HasTypedSlashes(ReadOnlySpan<char> text)
    {
        bool hasPlain = false;
        bool hasEscaped = false;

        for (int index = 0; index < text.Length && !(hasPlain && hasEscaped); index++)
        {
            if (text[index] == '/')
            {
                hasPlain = true;
            }
            else if (text[index] == '\\')
            {
                bool isAfterLessThan = index > 0 && text[index - 1] == '<';
                index++;
                hasEscaped |= !isAfterLessThan && index < text.Length && text[index] == '/';
            }
        }

        return hasPlain && hasEscaped;
    }

    /// <summary>
    /// Gives the index in the text that was read for an index in <see cref="Characters"/>.
    /// </summary>
    public int ToTextIndex(int index)
    {
        return _starts[index];
    }

    // Returns the length of the character in the text, or 0 when JSON does not allow it.
    private static int ReadCharacter(ReadOnlySpan<char> text, out char character)
    {
        character = text[0];

        if (character is '"' or < ' ')
        {
            return 0;
        }

        return character == '\\' ? ReadEscape(text, out character) : 1;
    }

    private static int ReadEscape(ReadOnlySpan<char> text, out char character)
    {
        const int escapeLength = 2;
        const int unicodeEscapeLength = 6;

        character = '\0';

        if (text.Length < escapeLength)
        {
            return 0;
        }

        int escape = Escapes.IndexOf(text[1], StringComparison.Ordinal);

        if (escape >= 0)
        {
            character = EscapedCharacters[escape];

            return escapeLength;
        }

        if (text[1] != 'u'
            || text.Length < unicodeEscapeLength
            || !ushort.TryParse(
                text[escapeLength..unicodeEscapeLength],
                NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture,
                out ushort codeUnit))
        {
            return 0;
        }

        character = (char)codeUnit;

        return unicodeEscapeLength;
    }
}

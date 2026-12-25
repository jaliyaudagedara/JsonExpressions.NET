using System.Text;

namespace JsonExpressions.NET.Core.Tests;

public sealed class ExpressionLibraryTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.js");

    public void Dispose()
    {
        File.Delete(_path);
    }

    [Fact]
    public void FromText_Text_IsKeptUnchanged()
    {
        ExpressionLibrary library = ExpressionLibrary.FromText(" exports.a = 1;\n");

        Assert.Equal(" exports.a = 1;\n", library.Source);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void FromText_WithoutText_Throws(string source)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => ExpressionLibrary.FromText(source));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void FromText_Null_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => ExpressionLibrary.FromText(null!));

        Assert.Equal("source", exception.ParamName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FromFile_File_GivesItsTextWithoutByteOrderMark(bool hasByteOrderMark)
    {
        File.WriteAllText(_path, "exports.a = 'caf\u00E9';", new UTF8Encoding(hasByteOrderMark));

        ExpressionLibrary library = ExpressionLibrary.FromFile(_path);

        Assert.Equal("exports.a = 'caf\u00E9';", library.Source);
    }

    [Fact]
    public void FromFile_FileChangedOrDeletedLater_KeepsTheFirstText()
    {
        File.WriteAllText(_path, "first");
        ExpressionLibrary library = ExpressionLibrary.FromFile(_path);

        File.WriteAllText(_path, "second");
        string? sourceAfterChange = library.Source;
        File.Delete(_path);

        Assert.Equal("first", sourceAfterChange);
        Assert.Equal("first", library.Source);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void FromFile_FileWithoutText_ThrowsNamingThePath(string text)
    {
        File.WriteAllText(_path, text);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => ExpressionLibrary.FromFile(_path));

        Assert.Equal("path", exception.ParamName);
        Assert.Contains(_path, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FromFile_MissingFile_ThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => ExpressionLibrary.FromFile(_path));
    }

    [Fact]
    public void FromFile_NullPath_Throws()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => ExpressionLibrary.FromFile(null!));

        Assert.Equal("path", exception.ParamName);
    }
}

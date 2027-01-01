using System.Text.Json.Nodes;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class JavaScriptLibraryTests
{
    [Fact]
    public void FromText_Null_ThrowsArgumentNullException()
    {
        Assert.Equal("text", Assert.Throws<ArgumentNullException>(() => JavaScriptLibrary.FromText(null!)).ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void FromText_NoText_ThrowsArgumentException(string text)
    {
        Assert.Equal("text", Assert.Throws<ArgumentException>(() => JavaScriptLibrary.FromText(text)).ParamName);
    }

    [Fact]
    public void FromFile_FileWithText_GivesALibraryThatExpressionsCanUse()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        File.WriteAllText(path, "exports.value = 'caf\u00E9';");
        try
        {
            TestCode testCode = new TestCode()
                .WithLibraries("shop", JavaScriptLibrary.FromFile(path));

            JsonNode? result = TestEvaluator.EvaluateString("${{ shop.value }}", testCode.BuildLanguage());

            Assert.Equal("caf\u00E9", result?.GetValue<string>());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromFile_FileChangedOrDeletedLater_KeepsTheFirstText()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        File.WriteAllText(path, "exports.value = 1;");
        try
        {
            JavaScriptLibrary library = JavaScriptLibrary.FromFile(path);
            File.WriteAllText(path, "exports.value = 2;");
            TestCode testCode = new TestCode()
                .WithLibraries("shop", library);
            JavaScriptExpressionLanguage afterChange = testCode.BuildLanguage();
            File.Delete(path);
            JavaScriptExpressionLanguage afterDelete = testCode.BuildLanguage();

            Assert.Equal("1", TestEvaluator.EvaluateString("${{ shop.value }}", afterChange)?.ToJsonString());
            Assert.Equal("1", TestEvaluator.EvaluateString("${{ shop.value }}", afterDelete)?.ToJsonString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void FromFile_FileWithoutText_ThrowsNamingTheFile(string text)
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        File.WriteAllText(path, text);
        try
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(() => JavaScriptLibrary.FromFile(path));

            Assert.Equal("path", exception.ParamName);
            Assert.StartsWith($"The library file '{path}' has no text.", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FromFile_NullOrEmptyPathOrMissingFile_ThrowsWhatReadingTheFileThrows()
    {
        string missing = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        Assert.Throws<ArgumentNullException>(() => JavaScriptLibrary.FromFile(null!));
        Assert.Throws<ArgumentException>(() => JavaScriptLibrary.FromFile(""));
        Assert.Throws<FileNotFoundException>(() => JavaScriptLibrary.FromFile(missing));
    }

    [Fact]
    public void Build_LibraryThatDoesNotParseUsedTwice_GivesTheSameFailure()
    {
        TestCode testCode = new TestCode()
            .WithLibraries("shop", JavaScriptLibrary.FromText("export default 1;"));

        Exception first = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "shop");
        Exception second = TestEvaluator.BuildExpectingRefused(testCode, SharedFacts.LibraryKind, "shop");

        Assert.StartsWith("The library is an ES module", first.Message, StringComparison.Ordinal);
        Assert.Equal(first.Message, second.Message);
        Assert.Equal(first.GetType(), second.GetType());
    }
}

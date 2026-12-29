using System.Text;
using KotoPeek.UI;
using SkiaSharp;

namespace KotoPeek.Tests;

public sealed class CopiedColorsTests
{
    private static readonly CopiedColors Expected = new(SKColor.Parse("#4b8dff"), SKColor.Parse("#4ac34a"), SKColor.Parse("#e8a735"));

    [Theory]
    [InlineData("#4b8dff #4ac34a #e8a735")]
    [InlineData(" New: #4B8DFF\r\nLearning: #4ac34aff\r\nDue: #e8a735 ")]
    public void ReadThreePlainColors(string text) => Assert.Equal(Expected, CopiedColors.Read(text));

    [Fact]
    public void ReadAThemeCode()
    {
        string code = Encode("""
            {"v":1,"name":"海","states":{
              "new":{"effects":[{"type":"opacity","value":1},{"type":"text-colour","colour":"#4b8dff"}]},
              "young":{"effects":[{"type":"underline","colour":"#4ac34a","style":"solid","thickness":2}]},
              "due":{"effects":[{"type":"underline","colour":"#111111"},{"type":"text-colour","colour":"#e8a735"}]}}}
            """);

        Assert.Equal(Expected, CopiedColors.Read(code));
        Assert.Equal(Expected, CopiedColors.Read(code.TrimEnd('=')));
    }

    [Fact]
    public void ReadTheCssOfReaders()
    {
        const string css = """
            /* .jpdb-word.new { color: #000000; } */
            .jpdb-word.new, .jpdb-word.not-in-deck { background-color: #123456; color: rgb(75, 141, 255) !important; }
            :where(.jpdb-word.learning) { color: rgba(74, 195, 74, 0.5); }
            .jiten-word.due { color: #000; }
            .jiten-word.due { color: #e8a735; }
            .jiten-word.due:hover { color: #ffffff; }
            """;

        Assert.Equal(Expected, CopiedColors.Read(css));
    }

    [Fact]
    public void KeepOtherColorsForWhatIsMissing()
    {
        CopiedColors copied = CopiedColors.Read(".jiten-word.new { color: #4b8dff }")!;

        WordColors colors = copied.Over(new WordColors("Other", "#111111", "#222222", "#333333"), "Imported");

        Assert.True(copied.IsPartial);
        Assert.Equal(new WordColors("Imported", "#4b8dff", "#222222", "#333333"), colors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Just some text")]
    [InlineData("#4b8dff #4ac34a")]
    [InlineData("#4b8df #4ac34a #e8a735")]
    [InlineData("body { color: #4b8dff; }")]
    [InlineData("jtr:1not a code")]
    [InlineData("jtr:1W10=")]
    [InlineData("jtr:1eyJzdGF0ZXMiOnsibmV3IjoxfX0=")]
    public void IgnoreEverythingElse(string text) => Assert.Null(CopiedColors.Read(text));

    private static string Encode(string json) => "jtr:1" + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
}

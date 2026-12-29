using KotoPeek.Lookup;
using KotoPeek.Services;

namespace KotoPeek.Tests;

public sealed class OwnWordsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly WordList _words;

    public OwnWordsTests()
    {
        TestDictionary.WriteWords(
            _folder.PathOf("words.zip"),
            TestDictionary.Index("Words"),
            TestDictionary.Fish,
            """["大きい","おおきい","","adj-i",50,["big"],2,""]""",
            """["食べる","たべる","","v1",50,["to eat"],3,""]""",
            """["を","","","",50,["particle"],4,""]""");
        var dictionaries = new Dictionaries();
        dictionaries.Load(_folder.Root, _folder.PathOf("index"), _ => { });
        _words = WordList.Load(dictionaries.Installed, _folder.PathOf("words.list"));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task SplitsTextAndFindsTheBasicFormOfWords()
    {
        const string text = "大きかった魚を食べました。";

        Token[] tokens = (await new OwnWords(() => _words).ParseAsync(new[] { text }))[0];
        Word[] words = await Task.WhenAll(tokens.Select(token => token.Card.LoadWordAsync()));

        Assert.Equal(new[] { "大きかった", "魚", "を", "食べました" }, tokens.Select(token => text[token.Start..token.End]));
        Assert.Equal(new[] { "大きい", "魚", "を", "食べる" }, words.Select(word => word.Spelling));
    }
}

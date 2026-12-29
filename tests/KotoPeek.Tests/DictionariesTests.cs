using KotoPeek.Lookup;

namespace KotoPeek.Tests;

public sealed class DictionariesTests : IDisposable
{
    // With lists, labels, a table, a link and furigana
    private const string Structured = """
        [{"type":"structured-content","content":[
          {"tag":"ul","style":{"listStyleType":"none"},"data":{"content":"sense-groups"},"content":{"tag":"li","content":[
            {"tag":"span","title":"noun (common)","data":{"class":"tag"},"content":"noun"},
            {"tag":"span","title":"takes suru","data":{"class":"tag"},"content":"suru"},
            {"tag":"ol","content":[
              {"tag":"li","style":{"listStyleType":"\"①\""},"content":[
                {"tag":"ul","data":{"content":"glossary"},"style":{"listStyleType":"none"},"content":[
                  {"tag":"li","content":"harvest"},{"tag":"li","content":"crop"}]}]},
              {"tag":"li","style":{"listStyleType":"\"②\""},"content":["gains; ",
                {"tag":"a","href":"?query=x","content":[{"tag":"ruby","content":["成果",
                  {"tag":"rp","content":"("},{"tag":"rt","content":"せいか"},{"tag":"rp","content":")"}]}]}]}]}]}},
          {"tag":"table","content":[{"tag":"tr","content":[{"tag":"th","content":"form"},{"tag":"td","content":"収穫"}]}]},
          {"tag":"img","path":"a.png"},{"tag":"br"},{"tag":"div","content":"JMdict"}]}]
        """;

    private readonly TemporaryFolder _folder = new();
    private readonly Dictionaries _dictionaries = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void PutsRowsOfOneWordTogether()
    {
        TestDictionary.WriteWords(
            _folder.PathOf("simple.zip"),
            TestDictionary.Index("Simple"),
            """["収穫","しゅうかく","1 n vs","",5,["harvest","crop"],7,"P"]""",
            """["収穫","しゅうかく","2 n","",4,["fruits (of one's labors)"],7,"P"]""");
        Load();

        WordEntry entry = LookUpEntry("収穫", "しゅうかく");

        Assert.Equal("1. harvest; crop\n2. fruits (of one's labors)", entry.Text);
        Assert.Equal("n, vs", entry.Facts);
    }

    [Fact]
    public void ReadsStructuredContent()
    {
        TestDictionary.WriteWords(
            _folder.PathOf("rich.zip"),
            TestDictionary.Index("Rich"),
            $"""["収穫","しゅうかく","★","",100,{Structured},10,""]""",
            $"""["収獲","しゅうかく","","",1,{Structured},10,""]""");
        Load();

        WordEntry entry = LookUpEntry("収穫", "しゅうかく");

        Assert.Equal("noun suru\n① harvest; crop\n② gains; {成果|せいか}\nform 収穫\nJMdict", entry.Text);
        Assert.Equal(2, entry.Words.Count);
    }

    [Fact]
    public void ReadsKanji()
    {
        TestDictionary.Write(_folder.PathOf("kanji.zip"), TestDictionary.Index("Kanji"), ("kanji_bank_1.json", """
            [["収","シュウ","おさ.める おさ.まる","jouyou",["income","obtain"],{"strokes":"4","grade":6,"freq":"337"}]]
            """));
        Load();

        KanjiEntry kanji = _dictionaries.LookUp("収穫", "しゅうかく").Kanji.Single().Characters.Single();

        Assert.Equal("income; obtain", kanji.Text);
        Assert.Equal("4 strokes · grade 6", kanji.Details);
        Assert.Equal("シュウ、おさ.める、おさ.まる", kanji.Readings);
    }

    [Fact]
    public void SaysWhyAFileCannotBeUsed()
    {
        File.WriteAllText(_folder.PathOf("broken.zip"), "not a zip");
        TestDictionary.Write(_folder.PathOf("old.zip"), """{"title":"Old","version":1,"revision":"1"}""", ("term_bank_1.json", "[]"));
        TestDictionary.Write(_folder.PathOf("frequency.zip"), TestDictionary.Index("Frequency"), ("term_meta_bank_1.json", "[]"));
        TestDictionary.WriteWords(_folder.PathOf("good.zip"), TestDictionary.Index("Good"), TestDictionary.Fish);
        Load();

        Assert.Equal("Good", _dictionaries.Installed.Single().Info.Name);
        Assert.Equal(3, _dictionaries.Problems.Count);
    }

    [Fact]
    public void UsesTheNewestFileOfTheSameDictionary()
    {
        string old = TestDictionary.WriteWords(
            _folder.PathOf("a.zip"),
            TestDictionary.Index("Words [2025-10-24]", "1"),
            TestDictionary.Fish);
        TestDictionary.WriteWords(_folder.PathOf("b.zip"), TestDictionary.Index("Words [2025-11-24]", "2"), TestDictionary.Fish);
        File.SetLastWriteTimeUtc(old, new DateTime(2025, 10, 24, 0, 0, 0, DateTimeKind.Utc));
        Load();

        InstalledDictionary dictionary = _dictionaries.Installed.Single();

        Assert.Equal("Words", dictionary.Info.Name);
        Assert.Equal("2", dictionary.Revision);
        Assert.Single(_dictionaries.Problems);
    }

    [Fact]
    public void DoesNotAskThoseThatAreOff()
    {
        TestDictionary.WriteWords(_folder.PathOf("a.zip"), TestDictionary.Index("A"), TestDictionary.Fish);
        TestDictionary.WriteWords(_folder.PathOf("b.zip"), TestDictionary.Index("B"), TestDictionary.Fish);
        Load();
        string off = _dictionaries.Installed[0].Info.Id;

        _dictionaries.IsOff = id => id == off;

        Assert.Equal("B", _dictionaries.LookUp("魚", "さかな").Words.Single().Dictionary.Name);
        Assert.Equal(2, _dictionaries.Count);
    }

    [Fact]
    public void FindsWordsBySpellingFirstAndByReadingForKana()
    {
        WordEntry[] entries = { CreateEntry("多分", 5), CreateEntry("他聞", 9) };

        Assert.Equal(new[] { "多分" }, HeadsFor("多分"));
        Assert.Equal(new[] { "他聞", "多分" }, HeadsFor("たぶん"));
        Assert.Null(HeadsFor("太文"));

        IEnumerable<string>? HeadsFor(string spelling) =>
            Dictionaries.FindWord(entries, spelling, "たぶん")?.Entries.Select(entry => entry.Head);
    }

    private static WordEntry CreateEntry(string head, int score) =>
        new(head, true, new Dictionary<string, int> { [head] = score }, head, "");

    private void Load() => _dictionaries.Load(_folder.Root, _folder.PathOf("index"), _ => { });

    private WordEntry LookUpEntry(string spelling, string reading) =>
        _dictionaries.LookUp(spelling, reading).Words.Single().Entries.Single();
}

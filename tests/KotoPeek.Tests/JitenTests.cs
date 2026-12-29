using System.Net;
using System.Text.RegularExpressions;
using KotoPeek.Services;
using KotoPeek.Tests.Fakes;

namespace KotoPeek.Tests;

public class JitenTests
{
    private const string Parsed = """
        {
          "tokens":[[{"wordId":1,"readingIndex":2,"start":0,"end":3}]],
          "vocabulary":[{
            "wordId":1,"readingIndex":2,"spelling":"借りる","reading":"借[か]りる","meaningsChunks":[["to borrow"]],
            "knownState":[4],"studyDeckIds":[7],"frequencyRank":2572,"pitchAccents":[0]
          }]
        }
        """;

    private readonly FakeWeb _web = new()
    {
        ["reader/parse"] = Parsed,
        ["reader/lookup-vocabulary"] = """{"result":[[1]],"decks":[[5,7]]}""",
        ["srs/review"] = "",
        ["srs/undo-review"] = "",
        ["srs/study-decks/5/words"] = "",
        ["srs/reader-study-decks"] = """
            [{"userStudyDeckId":5,"name":"Mining","deckType":2},{"userStudyDeckId":7,"name":"A show","deckType":0}]
            """
    };

    [Fact]
    public async Task WorksWithoutAKey()
    {
        var web = new FakeWeb
        {
            ["vocabulary/parse"] = """
                [{"wordId":1,"readingIndex":0,"originalText":"本"},{"wordId":0,"readingIndex":0,"originalText":"、"},
                 {"wordId":1,"readingIndex":0,"originalText":"本"}]
                """,
            ["vocabulary/1/0/info"] = """
                {"mainReading":{"text":"本[ほん]","frequencyRank":120},"definitions":[{"meanings":["book","volume"]}],"pitchAccents":null}
                """
        };

        Token[] tokens = (await new Jiten("", web).ParseAsync(new[] { "本、本" }))[0];
        Word word = await tokens[0].Card.LoadWordAsync();
        await tokens[1].Card.LoadWordAsync();

        Assert.Equal(new[] { (0, 1), (2, 3) }, tokens.Select(token => (token.Start, token.End)));
        Assert.Equal(("本", "ほん", 120), (word.Spelling, word.Reading, word.Frequency));
        Assert.Equal("book; volume", word.Meanings[0]);
        Assert.Equal(2, web.Requests.Count); // the details are only loaded once
        Assert.Empty(tokens[0].Card.Grades);
        Assert.False(tokens[0].Card.CanUseDecks);
    }

    [Fact]
    public async Task FindsWordsWithNormalDigits()
    {
        var web = new FakeWeb
        {
            ["vocabulary/parse"] = """
                [{"wordId":0,"readingIndex":0,"originalText":"、"},{"wordId":1,"readingIndex":1,"originalText":"１日"}]
                """
        };

        Token token = Assert.Single((await new Jiten("", web).ParseAsync(new[] { "、1日" }))[0]);

        Assert.Equal((1, 3), (token.Start, token.End));
    }

    [Fact]
    public async Task SendsWideDigits()
    {
        await new Jiten("key", _web).ParseAsync(new[] { "1日" });

        Assert.Contains("１日", Regex.Unescape(_web.Requests[0]));
    }

    [Fact]
    public async Task KnowsStateReadingAndFrequency()
    {
        Card card = await GetCardAsync();
        Word word = await card.LoadWordAsync();

        Assert.Equal(new[] { "due" }, card.States);
        Assert.Equal(("かりる", 2572), (word.Reading, word.Frequency));
        Assert.All(_web.Keys, key => Assert.Equal("ApiKey key", key));
    }

    [Fact]
    public async Task SavesAGradeOnceAndTakesItBack()
    {
        Card card = await GetCardAsync();

        await card.RateAsync(2);
        Assert.Single(_web.Requests, request => request.StartsWith("srs/review") && request.Contains("\"rating\":3"));
        Assert.Equal(new[] { "young" }, card.States);

        _web["reader/lookup-vocabulary"] = """{"result":[[4]],"decks":[[5,7]]}""";
        await card.UndoAsync();
        string undo = Assert.Single(_web.Requests, request => request.StartsWith("srs/undo-review"));
        Assert.Contains("\"wordId\":1", undo);
        Assert.Contains("\"readingIndex\":2", undo);
        Assert.Equal(new[] { "due" }, card.States);
    }

    [Fact]
    public async Task OffersOnlyWordListsAsDecks()
    {
        Card card = await GetCardAsync();

        Assert.Equal(new[] { "Mining" }, (await card.ListDecksAsync()).Select(deck => deck.Name));
    }

    [Fact]
    public async Task NoticesDecksThatWereChangedOnTheWebsite()
    {
        Card card = await GetCardAsync();
        Assert.Equal(new[] { 7L }, card.DeckIds);

        await card.CheckDecksAsync(5);

        Assert.Equal(new[] { 5L, 7L }, card.DeckIds);
    }

    [Fact]
    public async Task AddsToADeckWhenTheStateCannotBeUpdated()
    {
        Card card = await GetCardAsync();
        _web.Status["reader/lookup-vocabulary"] = HttpStatusCode.InternalServerError;

        await card.AddToDeckAsync(5);

        Assert.Contains(5, card.DeckIds);
    }

    private async Task<Card> GetCardAsync() => (await new Jiten("key", _web).ParseAsync(new[] { "借りた" }))[0][0].Card;
}

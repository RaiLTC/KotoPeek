using System.Net;
using KotoPeek.Services;
using KotoPeek.Tests.Fakes;

namespace KotoPeek.Tests;

public class JpdbTests
{
    private readonly FakeWeb _web = new()
    {
        ["parse"] = """
            {"tokens":[[[0,2,3]]],
             "vocabulary":[[9,8,"借りる","かりる",[["to borrow"]],["due"],["LHHH"],1800],[9,9,"珍語","ちんご",[["rare word"]],null,[],null]]}
            """,
        ["review"] = "",
        ["lookup-vocabulary"] = """{"vocabulary_info":[[["known"]]]}""",
        ["list-user-decks"] = """{"decks":[[3,"Mining"],["blacklist","Blacklist"]]}""",
        ["deck/add-vocabulary"] = ""
    };

    [Fact]
    public async Task KnowsPositionStateAndFrequency()
    {
        Token token = await GetTokenAsync();

        Assert.Equal((2, 5), (token.Start, token.End));
        Assert.Equal(new[] { "due" }, token.Card.States);
        Assert.Equal(1800, (await token.Card.LoadWordAsync()).Frequency);
        Assert.Contains("frequency_rank", _web.Requests[0]);
    }

    [Fact]
    public async Task KeepsTheStateWhenAGradeCannotBeSaved()
    {
        Card card = (await GetTokenAsync()).Card;
        _web.Status["review"] = HttpStatusCode.InternalServerError;

        var error = await Assert.ThrowsAsync<ServiceException>(() => card.RateAsync(3));

        Assert.Contains("can't be reached", error.Message);
        Assert.Equal(new[] { "due" }, card.States);
    }

    [Fact]
    public async Task SavesAGrade()
    {
        Card card = (await GetTokenAsync()).Card;

        await card.RateAsync(3);

        Assert.Contains(_web.Requests, request => request.Contains("\"grade\":\"okay\""));
        Assert.Equal(new[] { "mature" }, card.States);
        Assert.False(card.CanUndo);
    }

    [Fact]
    public async Task OffersOnlyTheUsersDecks()
    {
        Card card = (await GetTokenAsync()).Card;

        Assert.Equal(new[] { 3L }, (await card.ListDecksAsync()).Select(deck => deck.Id));
    }

    [Theory]
    [InlineData("[[9,8],[1,2]]", true)]
    [InlineData("[[9,9],[8,9]]", false)]
    public async Task KnowsWhetherAWordIsInADeck(string words, bool expected)
    {
        Card card = (await GetTokenAsync()).Card;
        _web["deck/list-vocabulary"] = $$"""{"vocabulary":{{words}}}""";

        await card.CheckDecksAsync(3);
        await card.CheckDecksAsync(3);

        Assert.Equal(expected, card.DeckIds.Contains(3));
        Assert.Single(_web.Requests, request => request.StartsWith("deck/list-vocabulary"));
    }

    [Fact]
    public async Task KeepsAWordThatWasJustAdded()
    {
        Card card = (await GetTokenAsync()).Card;
        _web["deck/list-vocabulary"] = """{"vocabulary":[]}""";
        await card.CheckDecksAsync(3);

        await card.AddToDeckAsync(3);
        Assert.Contains(3, card.DeckIds);

        _web["deck/list-vocabulary"] = """{"vocabulary":[[9,8]]}""";
        await card.CheckDecksAsync(3);
        Assert.Contains(3, card.DeckIds);
    }

    [Fact]
    public async Task DoesNotShowARefusedWordAsAdded()
    {
        Card card = (await GetTokenAsync()).Card;
        _web.Status["deck/add-vocabulary"] = HttpStatusCode.BadRequest;

        var error = await Assert.ThrowsAsync<ServiceException>(() => card.AddToDeckAsync(3));

        Assert.Contains("error 400", error.Message);
        Assert.Empty(card.DeckIds);
    }

    [Fact]
    public async Task SaysThatItNeedsAKey()
    {
        var error = await Assert.ThrowsAsync<ServiceException>(() => new Jpdb("", _web).ParseAsync(new[] { "本" }));

        Assert.Contains("needs an API key", error.Message);
    }

    [Fact]
    public async Task SaysThatAKeyIsRefused()
    {
        _web.Status["parse"] = HttpStatusCode.Unauthorized;

        var error = await Assert.ThrowsAsync<ServiceException>(GetTokenAsync);

        Assert.Contains("did not accept", error.Message);
    }

    private async Task<Token> GetTokenAsync() => (await new Jpdb("key", _web).ParseAsync(new[] { "を、借りた" }))[0][0];
}

using KotoPeek.Lookup;
using KotoPeek.Services;
using KotoPeek.Settings;
using KotoPeek.Tests.Fakes;
using KotoPeek.UI;
using KotoPeek.Voice;
using SkiaSharp;

namespace KotoPeek.Tests;

public sealed class PopupTests : IDisposable
{
    private static readonly Word Quick = new("早い", "はやい", new[] { "early" }, new[] { Pitch.FromDrop("はやい", 2) }, 312);

    private readonly TemporaryFolder _folder = new();
    private readonly Dictionaries _dictionaries = new();
    private readonly ModSettings _settings = new() { Theme = Themes.NormalName };
    private readonly FakeSpeaker _speaker = new();

    public PopupTests() => _dictionaries.Load(_folder.Root, _folder.PathOf("index"), _ => { });

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task PlaysTheWord()
    {
        WindowDriver popup = await OpenAsync(new FakeCard(Quick));

        popup.Click("hear service");
        popup.Click("hear voicevox");

        Assert.Equal(new[] { "clip", "早い" }, _speaker.Heard);
    }

    [Fact]
    public async Task SavesOneReviewForADoubleClick()
    {
        var card = new FakeCard(Quick, "due");
        WindowDriver popup = await OpenAsync(card);

        popup.Click("grade 2");
        popup.Click("grade 2");
        await popup.WaitForAsync("undo");

        Assert.Equal(new[] { "rate 2" }, card.Done);
    }

    [Fact]
    public async Task TakesBackOnlyTheGradeThatWasJustGiven()
    {
        var card = new FakeCard(Quick, "due");
        WindowDriver popup = await OpenAsync(card);
        Assert.False(popup.Has("undo"));

        popup.Click("grade 2");
        await popup.WaitForAsync("undo");
        await Task.Delay(1200); // clicks right after a grade are ignored
        popup.Click("undo");
        await Task.Delay(100);

        Assert.Equal(new[] { "rate 2", "undo" }, card.Done);
        Assert.False(popup.Has("undo"));
    }

    [Fact]
    public async Task HasOnlyTwoGradesWhenWanted()
    {
        _settings.TwoGrades = true;

        WindowDriver popup = await OpenAsync(new FakeCard(Quick, "due"));

        Assert.Equal(new[] { true, false, true, false }, Enumerable.Range(0, 4).Select(i => popup.Has($"grade {i}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GradesRedundantWordsOnlyWhenWanted(bool isWanted)
    {
        _settings.GradeRedundant = isWanted;

        WindowDriver popup = await OpenAsync(new FakeCard(Quick, "young", "redundant"));

        Assert.Equal(isWanted, popup.Has("grade 0"));
    }

    [Theory]
    [InlineData(true, WordState.Learning)]
    [InlineData(false, null)]
    public void ColorsRedundantWordsOnlyWhenWanted(bool isWanted, WordState? expected)
    {
        _settings.ColorRedundant = isWanted;

        Assert.Equal(expected, new FakeCard(Quick, "young", "redundant").StateFor(_settings));
    }

    [Theory]
    [InlineData("mature", WordState.Mature)]
    [InlineData("mastered", WordState.Mastered)]
    [InlineData("blacklisted", null)]
    public void KnownWordsKeepTheGamesColorInEverySet(string name, WordState? expected)
    {
        WordState? state = new FakeCard(Quick, name).StateFor(_settings);

        Assert.Equal(expected, state);
        if (state is { } known) Assert.All(Themes.All.SelectMany(theme => theme.WordColors), set => Assert.Null(set.Of(known)));
    }

    [Theory]
    [InlineData(true, 242)]
    [InlineData(false, 255)]
    public async Task IsAsSeeThroughAsWanted(bool isSeeThrough, byte opacity)
    {
        _settings.SeeThrough = isSeeThrough;

        WindowDriver popup = await OpenAsync(new FakeCard(Quick));
        using SKBitmap picture = popup.Render();

        Assert.Equal(opacity, picture.GetPixel(picture.Width / 2, 10).Alpha);
        Assert.Equal(opacity, picture.GetPixel(8, picture.Height - 40).Alpha);
    }

    [Theory]
    [InlineData(null, new long[0], false)]
    [InlineData(null, new[] { 2L }, true)] // no deck was picked yet, so any counts
    [InlineData(2L, new[] { 2L }, true)]
    [InlineData(1L, new[] { 2L }, false)] // it is only in a deck the user no longer uses
    [InlineData(9L, new[] { 2L }, true)] // the picked deck was deleted
    [InlineData(null, new[] { 7L }, false)] // not one that words can be added to
    public async Task SaysWhetherTheWordIsInTheUsersDeck(long? picked, long[] website, bool expected)
    {
        _settings.Deck = picked;
        var card = new FakeCard(Quick) { Decks = new Deck[] { new(1, "New"), new(2, "Old") }, DecksOnWebsite = website };
        Popup popup = Create(card);

        await WaitForCheckAsync(popup, card);

        Assert.Equal(expected, popup.IsInUsersDeck);
    }

    [Fact]
    public async Task AddsToTheOnlyDeckAndRemembersIt()
    {
        var card = new FakeCard(Quick) { Decks = new Deck[] { new(3, "Mining") } };
        Popup popup = Create(card);
        await WaitForCheckAsync(popup, card);
        Assert.False(popup.IsInUsersDeck);

        new WindowDriver(popup).Click("decks");
        for (int i = 0; i < 100 && !popup.IsInUsersDeck; i++)
        {
            await Task.Delay(20);
            popup.Update();
        }

        Assert.True(popup.IsInUsersDeck);
        Assert.Equal(new[] { "check 3", "add 3" }, card.Done);
        Assert.Equal(3, _settings.Deck);
    }

    private static async Task WaitForCheckAsync(Popup popup, FakeCard card)
    {
        for (int i = 0; i < 100 && card.Done.Count == 0; i++)
        {
            popup.Update();
            await Task.Delay(20);
        }
        Assert.Single(card.Done);
        await new WindowDriver(popup).WaitForAsync("decks");
    }

    private Popup Create(Card card) => new(card, new FakeService(), _dictionaries, _settings, new Fonts(), _speaker);

    private async Task<WindowDriver> OpenAsync(Card card)
    {
        var popup = new WindowDriver(Create(card));
        await popup.WaitForAsync("hear voicevox");
        return popup;
    }
}

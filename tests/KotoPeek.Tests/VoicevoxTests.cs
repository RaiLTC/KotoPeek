using KotoPeek.Tests.Fakes;
using KotoPeek.Voice;

namespace KotoPeek.Tests;

public class VoicevoxTests
{
    private readonly FakeVoicevox _app = new();

    [Fact]
    public void SplitsTextIntoSentences()
    {
        IReadOnlyList<string> sentences = Voicevox.SentencesOf("今日はいい\n天気だね。畑は\nどう？…\n「はい」\nまたね<");

        Assert.Equal(new[] { "今日はいい天気だね。", "畑はどう？…", "「はい」", "またね" }, sentences);
    }

    [Theory]
    [InlineData("…。！")]
    [InlineData("")]
    public void HasNothingToReadWithoutWords(string text) => Assert.Empty(Voicevox.SentencesOf(text));

    [Fact]
    public async Task OffersNewCharactersAsBothAndNoSingers()
    {
        var voicevox = new Voicevox(_app);

        Assert.Equal(new[] { "青山龍星", "新しい人" }, await voicevox.CharactersAsync(true));
        Assert.Equal(new[] { "四国めたん", "新しい人" }, await voicevox.CharactersAsync(false));
    }

    [Fact]
    public async Task ReadsWithTheNormalStyleAndRemembersIt()
    {
        var voicevox = new Voicevox(_app);

        Sound sound = await voicevox.SpeakAsync("畑 & 海", "四国めたん");
        int requests = _app.Requests.Count;
        await voicevox.SpeakAsync("畑 & 海", "四国めたん");

        Assert.Equal((24000, 1, 8), (sound.Rate, sound.Channels, sound.Samples.Length));
        Assert.Contains("/audio_query?text=畑 %26 海&speaker=2", _app.Requests);
        Assert.Equal(requests, _app.Requests.Count);
    }

    [Fact]
    public async Task FailsWhenTheAppIsClosed()
    {
        _app.IsClosed = true;

        await Assert.ThrowsAsync<HttpRequestException>(() => new Voicevox(_app).SpeakAsync("海", "四国めたん"));
    }
}

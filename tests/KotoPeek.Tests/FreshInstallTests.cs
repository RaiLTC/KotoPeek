using KotoPeek.Hosting;
using KotoPeek.Lookup;
using KotoPeek.Services;
using KotoPeek.Settings;
using KotoPeek.Tests.Fakes;
using KotoPeek.UI;
using KotoPeek.Voice;
using MinimalGame;

namespace KotoPeek.Tests;

/// <summary>What players see who have set up nothing, or only a part.</summary>
public sealed class FreshInstallTests : IDisposable
{
    private static readonly Word Fish = new("魚", "さかな", new[] { "fish" }, Array.Empty<bool[]>());

    private readonly TemporaryFolder _folder = new();
    private readonly ModSettings _settings = new() { Theme = Themes.NormalName };

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void AHeldKeySaysWhatToDoWhenNothingIsSetUp()
    {
        var game = new MyGame("魚を食べる。");
        using var mod = new KotoPeekMod(game, _folder.Root, _ => { });
        game.Player.HeldKey = "Left Alt";
        game.Player.Mouse = game.CenterOf("魚");

        for (int i = 0; i < 500 && !game.ShowsWindow; i++)
        {
            game.StartFrame();
            mod.Update(1 / 60f);
            Thread.Sleep(10);
        }

        Assert.True(game.ShowsWindow);
    }

    [Fact]
    public async Task ADictionaryThatIsAddedLaterIsUsedAtOnce()
    {
        var library = new WordLibrary(_folder.Root, _settings, _ => { });
        await UpdateUntilNewWordsAsync(library);
        Assert.Contains("Add a dictionary", library.MissingSetup(_settings));

        TestDictionary.WriteWords(_folder.PathOf("words.zip"), TestDictionary.Index("Words"), TestDictionary.Fish);
        await library.Updates.ReloadAsync();
        await UpdateUntilNewWordsAsync(library);

        Assert.Null(library.MissingSetup(_settings));
        IReadOnlyList<Token[]> words = await library.CreateService(_settings).ParseAsync(new[] { "魚" });
        Assert.Single(words[0]);
    }

    [Theory]
    [InlineData(ModSettings.Jiten, "", false)] // works without a key
    [InlineData(ModSettings.Jpdb, "", true)]
    [InlineData(ModSettings.Jpdb, "made-up-key", false)]
    public async Task AWebsiteNeedsNoDictionaries(string service, string key, bool isMissing)
    {
        (_settings.Service, _settings.JpdbApiKey) = (service, key);
        var library = new WordLibrary(_folder.Root, _settings, _ => { });
        await UpdateUntilNewWordsAsync(library);

        Assert.Equal(isMissing, library.MissingSetup(_settings) != null);
    }

    [Fact]
    public async Task WithoutDictionariesNothingIsAWord()
    {
        IReadOnlyList<Token[]> words = await new OwnWords(() => new WordList()).ParseAsync(new[] { "デイヴ" });

        Assert.Empty(words[0]);
    }

    [Fact]
    public async Task ButtonsForVoicevoxAppearOnceItIsOpen()
    {
        var speaker = new FakeSpeaker { CanSpeak = false };
        var popup = new Popup(new FakeCard(Fish), new FakeService(), new Dictionaries(), _settings, new Fonts(), speaker);
        var driver = new WindowDriver(popup);
        await driver.WaitForAsync("hear service");
        Assert.False(driver.Has("hear voicevox"));

        speaker.CanSpeak = true;
        popup.Update();

        Assert.True(popup.Changed);
        Assert.True(driver.Has("hear voicevox"));
    }

    [Fact]
    public async Task VoicevoxCountsAsClosedAfterTwoTries()
    {
        var app = new FakeVoicevox();
        var voicevox = new Voicevox(app);
        Assert.False(voicevox.IsOpen);
        await voicevox.CheckAsync();
        Assert.True(voicevox.IsOpen);

        app.IsClosed = true;
        await voicevox.CheckAsync();
        Assert.True(voicevox.IsOpen);
        await voicevox.CheckAsync();
        Assert.False(voicevox.IsOpen);
    }

    private static async Task UpdateUntilNewWordsAsync(WordLibrary library)
    {
        for (int i = 0; i < 500; i++)
        {
            library.Update();
            if (library.TakeNewWords()) break;
            await Task.Delay(10);
        }
        await Task.Delay(50); // until the reading task is done too
    }
}

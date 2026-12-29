using KotoPeek.Settings;
using KotoPeek.Tests.Fakes;
using KotoPeek.Voice;

namespace KotoPeek.Tests;

public sealed class CharacterVoicesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly ModSettings _settings = new() { MaleVoice = "picked man", FemaleVoice = "picked woman" };
    private readonly Dictionary<string, bool> _isMale = new() { ["デイブ"] = true, ["エリー"] = false };

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task UseThePickedVoiceWhenRandomIsOff()
    {
        _settings.VoiceIsMale = true;

        Assert.Equal("picked man", await Create().PickAsync("エリー"));
    }

    [Fact]
    public async Task FitTheCharacterAndNotTheSwitch()
    {
        _settings.Random = RandomVoice.PerCharacter;
        CharacterVoices voices = Create();

        Assert.Contains(await voices.PickAsync("デイブ"), new[] { "青山龍星", "新しい人" });
        Assert.Contains(await voices.PickAsync("エリー"), new[] { "四国めたん", "新しい人" });
        Assert.Equal("picked woman", await voices.PickAsync("")); // nobody says it
    }

    [Fact]
    public async Task StayTheSameWithASave()
    {
        _settings.Random = RandomVoice.PerCharacter;
        CharacterVoices before = Create();
        string voice = await before.PickAsync("デイブ");
        before.SaveTo("slot 1");

        for (int i = 0; i < 20; i++)
        {
            CharacterVoices after = Create();
            after.LoadFrom("slot 1");
            Assert.Equal(voice, await after.PickAsync("デイブ"));
        }
    }

    private CharacterVoices Create() => new(_settings, new Voicevox(new FakeVoicevox()), _isMale, _folder.PathOf("voices.json"));
}

using KotoPeek.Settings;
using KotoPeek.UI;
using MinimalGame;

namespace KotoPeek.Tests;

public sealed class ModSettingsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly MyGame _game = new("");

    private string FilePath => _folder.PathOf("config.json");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void AreSavedAndReadBack()
    {
        ModSettings settings = Load();
        settings.JitenApiKey = "made-up-key";
        settings.WordColors = 1;
        settings.Service = ModSettings.Jiten;
        settings.Deck = 5;
        settings.Random = RandomVoice.PerCharacter;
        settings.Save();

        ModSettings again = Load();

        Assert.Equal("made-up-key", again.JitenApiKey);
        Assert.Equal(1, again.WordColors);
        Assert.Equal(5, again.Deck);
        Assert.Equal(RandomVoice.PerCharacter, again.Random);
        Assert.DoesNotContain("made-up-key", File.ReadAllText(FilePath));
    }

    [Fact]
    public void KeepImportedColors()
    {
        ModSettings settings = Load();
        settings.Imported = new WordColors("Imported", "#4b8dff", "#4ac34a", "#e8a735");
        settings.WordColors = ModSettings.ImportedPosition;
        settings.Save();

        Assert.Equal(settings.Imported, Themes.WordColorsOf(Load()));
    }

    [Fact]
    public void DropImportedColorsThatCannotBeRead()
    {
        File.WriteAllText(FilePath, """{"ImportedColors": ["#4b8dff", "blue-ish", null]}""");

        Assert.Null(Load().Imported);
    }

    [Fact]
    public void StartWithoutAService()
    {
        ModSettings settings = Load();

        Assert.Equal(ModSettings.NoService, settings.Service);
        Assert.Equal(_game.DefaultTheme, settings.Theme);
        Assert.Equal("Left Alt", settings.PopupKey);
    }

    [Fact]
    public void RepairWhatWasChangedByHand()
    {
        File.WriteAllText(FilePath, """
            {"Theme":"gone","Service":"other","PopupKey":"F13","TextSize":900,"VoiceVolume":-5,"DictionariesOff":null}
            """);

        ModSettings settings = Load();

        Assert.Equal(_game.DefaultTheme, settings.Theme);
        Assert.Equal(ModSettings.NoService, settings.Service);
        Assert.Equal("Left Alt", settings.PopupKey);
        Assert.Equal(ModSettings.LargestText, settings.TextSize);
        Assert.Equal(0, settings.VoiceVolume);
        Assert.Empty(settings.DictionariesOff);
    }

    [Fact]
    public void StartOverWhenTheFileIsBroken()
    {
        File.WriteAllText(FilePath, "{ not json");
        var log = new List<string>();

        ModSettings settings = ModSettings.Load(FilePath, _game, log.Add);

        Assert.Equal(ModSettings.NoService, settings.Service);
        Assert.Single(log);
    }

    private ModSettings Load() => ModSettings.Load(FilePath, _game, _ => { });
}

using KotoPeek.Lookup;
using KotoPeek.Settings;
using KotoPeek.Tests.Fakes;
using KotoPeek.UI;
using KotoPeek.Voice;
using SkiaSharp;

namespace KotoPeek.Tests;

public sealed class SettingsWindowTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly Dictionaries _dictionaries = new();
    private readonly ModSettings _settings = new() { Theme = Themes.NormalName, PopupKey = "Left Alt", Service = ModSettings.Jiten };
    private readonly FakeVoicevox _voicevox = new();
    private readonly FakeSpeaker _speaker = new();
    private readonly SettingsWindow _window;
    private readonly WindowDriver _driver;
    private string _clipboard = "";
    private int _connected, _closed;

    public SettingsWindowTests()
    {
        TestDictionary.WriteWords(_folder.PathOf("words.zip"), TestDictionary.Index("Words"), TestDictionary.Fish);
        _dictionaries.IsOff = id => _settings.DictionariesOff.Contains(id);
        _dictionaries.Load(_folder.Root, _folder.PathOf("index"), _ => { });
        var actions = new SettingsActions(() => _clipboard, Connect, () => { }, () => _closed++);
        var updates = new DictionaryUpdates(_dictionaries);
        _window = new SettingsWindow(_settings, new Fonts(), updates, new Voicevox(_voicevox), _speaker, actions);
        _driver = new WindowDriver(_window);

        FakeService Connect()
        {
            _connected++;
            return new FakeService();
        }
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void TakeAnyKeyForThePopup()
    {
        _driver.Click("key");
        Assert.True(_window.IsPickingKey);

        _window.PickKey("Mouse 4");
        _window.Update();

        Assert.Equal(("Mouse 4", false), (_settings.PopupKey, _window.IsPickingKey));
    }

    [Fact]
    public void KeepTheOldPopupKeyWhenCancelled()
    {
        _driver.Click("key");

        _window.PickKey(null);
        _window.Update();

        Assert.Equal(("Left Alt", false), (_settings.PopupKey, _window.IsPickingKey));
    }

    [Fact]
    public void DoNotTakeOtherCopiedTextAsAKey()
    {
        _clipboard = "not a key";

        _driver.Click("paste");

        Assert.Equal("", _settings.JitenApiKey);
        Assert.Equal(0, _connected);
    }

    [Fact]
    public void KeepAKeyForEachService()
    {
        _clipboard = " test-key-1234 \r\n";

        _driver.Click("paste");
        _driver.Click("service JPDB");

        Assert.Equal(("test-key-1234", ""), (_settings.JitenApiKey, _settings.JpdbApiKey));
        Assert.Equal(2, _connected);
    }

    [Fact]
    public void StartCustomColorsFromThePickedSet()
    {
        _driver.Click("colours 1");
        WordColors reef = Themes.WordColorsOf(_settings);

        _driver.Click("colours -1");
        Assert.Equal(reef with { Name = "Custom" }, Themes.WordColorsOf(_settings));

        _driver.Click("colour Learning");
        _window.Type('4');
        _driver.Click("colour Due"); // leaves the unfinished one as it was
        foreach (char key in "4b8dff") _window.Type(key);
        WordColors custom = Themes.WordColorsOf(_settings);
        Assert.Equal((reef.New, reef.Learning), (custom.New, custom.Learning));
        Assert.NotEqual(reef.Due, custom.Due);

        // The set itself stays as it was, and the own one is kept
        _driver.Click("colours 1");
        Assert.Equal(reef, Themes.WordColorsOf(_settings));
        _driver.Click("colours -1");
        Assert.Equal(custom, Themes.WordColorsOf(_settings));
    }

    [Theory]
    [InlineData("4b8dff", "#4b8dff")]
    [InlineData("#4B8D\b\b8dff", "#4b8dff")]
    [InlineData("4b8\r", null)]
    [InlineData("hello\r", null)]
    public void TypeAColor(string keys, string? expected)
    {
        _driver.Click("colours -1");
        SKColor before = Themes.WordColorsOf(_settings).New;

        _driver.Click("colour New");
        foreach (char key in keys) _window.Type(key);

        Assert.Equal(expected == null ? before : SKColor.Parse(expected), Themes.WordColorsOf(_settings).New);
    }

    [Fact]
    public void ColorKnownWordsOnlyWhenWanted()
    {
        _driver.Click("colours -1");
        Assert.Null(Themes.WordColorsOf(_settings).Mature);

        _driver.Click("colour Mature");
        foreach (char key in "4b8dff") _window.Type(key);
        _driver.Click("colour Mastered");
        foreach (char key in "4ac34a") _window.Type(key);
        _driver.Click("colour Mature"); // clicking elsewhere changes nothing
        _driver.Click("colour Mastered");
        _window.Type('\r'); // an empty field removes the color

        WordColors colors = Themes.WordColorsOf(_settings);
        Assert.Equal((SKColor.Parse("#4b8dff"), null), (colors.Mature, colors.Mastered));
    }

    [Fact]
    public void ImportCopiedColors()
    {
        _clipboard = "#4b8dff #4ac34a #e8a735";
        _driver.Click("colours -1");

        _driver.Click("import colours");

        Assert.Equal(new WordColors("Custom", "#4b8dff", "#4ac34a", "#e8a735"), Themes.WordColorsOf(_settings));
    }

    [Fact]
    public void KeepTheColorsWhenOtherTextWasCopied()
    {
        _clipboard = "not colours";
        _driver.Click("colours -1");
        WordColors before = Themes.WordColorsOf(_settings);

        _driver.Click("import colours");

        Assert.Equal(before, Themes.WordColorsOf(_settings));
    }

    [Fact]
    public void OfferSupportOnlyWhenTheModHasAPage()
    {
        Assert.False(_driver.Has("support"));
        int opened = 0;
        var actions = new SettingsActions(() => "", () => new FakeService(), () => { }, () => { }, OpenSupport: () => opened++);
        var updates = new DictionaryUpdates(_dictionaries);
        var driver = new WindowDriver(new SettingsWindow(_settings, new Fonts(), updates, new Voicevox(_voicevox), _speaker, actions));

        driver.Click("support");

        Assert.Equal(1, opened);
    }

    [Fact]
    public void RemoveAKey()
    {
        _settings.JitenApiKey = "test-key-1234";

        _driver.Click("remove");

        Assert.Equal("", _settings.JitenApiKey);
    }

    [Fact]
    public void SwitchADictionaryOffAndOn()
    {
        string button = $"use {_dictionaries.Installed.Single().ZipPath}";

        _driver.Click(button);
        Assert.Empty(_dictionaries.InUse);

        _driver.Click(button);
        Assert.Single(_dictionaries.InUse);
    }

    [Fact]
    public void AcceptATypedTextSize()
    {
        _driver.Click("size");
        foreach (char key in "24\r") _window.Type(key);

        Assert.Equal(24, _settings.TextSize);
    }

    [Fact]
    public async Task PickAVoiceFromTheList()
    {
        _driver.Click("voices male");
        await _driver.WaitForAsync("list 1");
        _driver.Click("list 1");

        Assert.Equal(("新しい人", true), (_settings.MaleVoice, _settings.VoiceIsMale));
        Assert.Single(_speaker.Heard);
    }

    [Fact]
    public void HideWhatTheGameOrServiceDoesNotHave()
    {
        Assert.False(_driver.Has("furigana on"));
        Assert.True(_driver.Has("colour redundant on"));

        _driver.Click("service JPDB");

        Assert.False(_driver.Has("colour redundant on"));
    }

    [Fact]
    public void Close()
    {
        _driver.Click("close");

        Assert.Equal(1, _closed);
    }
}

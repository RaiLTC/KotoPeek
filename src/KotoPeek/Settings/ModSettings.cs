using System.Text.Json;
using System.Text.Json.Serialization;
using KotoPeek.Hosting;
using KotoPeek.UI;
using KotoPeek.Voice;
using SkiaSharp;

namespace KotoPeek.Settings;

/// <summary>The settings in config.json. API keys are encrypted there.</summary>
public sealed class ModSettings
{
    public const string NoService = "None", Jiten = "Jiten", Jpdb = "JPDB";
    public const int SmallestText = 12, LargestText = 32;

    /// <summary>Stands for the custom word colors, which come after those of any theme.</summary>
    public const int CustomPosition = -1;

    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };

    private string? _path;
    private Action<string> _log = _ => { };

    /// <summary>The name of one of <see cref="Themes.All"/>.</summary>
    public string Theme { get; set; } = "";
    public bool Dark { get; set; }

    /// <summary>Whether the game can be seen a little through the windows.</summary>
    public bool SeeThrough { get; set; } = true;

    /// <summary>Whether the game's texts have small readings above the kanji.</summary>
    public bool Furigana { get; set; } = true;

    /// <summary>The position of the picked set of word colors for each theme, or <see cref="CustomPosition"/>.</summary>
    public Dictionary<string, int> WordColorsByTheme { get; set; } = new();

    [JsonIgnore]
    public int WordColors
    {
        get => WordColorsByTheme.TryGetValue(Theme, out int picked) ? picked : Themes.Find(Theme).DefaultWordColors;
        set => WordColorsByTheme[Theme] = value;
    }

    /// <summary>
    /// The custom colors for new, learning, due, mature and mastered words, such as #6cb6ff.
    /// The last two can be null, for the game's own color.
    /// </summary>
    public string?[]? CustomColors { get; set; }

    [JsonIgnore]
    public WordColors? Custom
    {
        get
        {
            if (CustomColors == null) return null;
            SKColor?[] colors = CustomColors.Select(ParseColor).ToArray();
            return new WordColors("Custom", colors[0]!.Value, colors[1]!.Value, colors[2]!.Value, colors[3], colors[4]);
        }
        set => CustomColors = value == null
            ? null
            : new[] { value.New, value.Learning, value.Due, value.Mature, value.Mastered }.Select(color => color?.ToString()).ToArray();
    }

    /// <summary><see cref="NoService"/>, <see cref="Jiten"/> or <see cref="Jpdb"/>.</summary>
    public string Service { get; set; } = NoService;

    /// <summary>The id of the deck that was picked last on each website.</summary>
    public Dictionary<string, long> DeckByService { get; set; } = new();

    [JsonIgnore]
    public long? Deck
    {
        get => DeckByService.TryGetValue(Service, out long id) ? id : null;
        set
        {
            if (value is { } id) DeckByService[Service] = id;
            else DeckByService.Remove(Service);
        }
    }

    [JsonConverter(typeof(SecretConverter))]
    public string JitenApiKey { get; set; } = "";

    [JsonConverter(typeof(SecretConverter))]
    public string JpdbApiKey { get; set; } = "";

    /// <summary>Only Again and Good instead of all grades.</summary>
    public bool TwoGrades { get; set; }

    /// <summary>Whether words that only mirror another form get a color.</summary>
    public bool ColorRedundant { get; set; } = true;

    /// <summary>Whether words that only mirror another form can be rated.</summary>
    public bool GradeRedundant { get; set; }

    /// <summary>The dictionary, or the website, whose explanation was picked last. The first one until then.</summary>
    public string WordButton { get; set; } = "";
    public string KanjiButton { get; set; } = "";

    /// <summary>The ids of the dictionaries that are switched off.</summary>
    public string[] DictionariesOff { get; set; } = Array.Empty<string>();

    public bool VoiceIsMale { get; set; }
    public string MaleVoice { get; set; } = Voicevox.DefaultMale;
    public string FemaleVoice { get; set; } = Voicevox.DefaultFemale;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public RandomVoice Random { get; set; }

    /// <summary>From 0 to 100.</summary>
    public int VoiceVolume { get; set; } = 80;

    /// <summary>From <see cref="SmallestText"/> to <see cref="LargestText"/>.</summary>
    public int TextSize { get; set; } = 18;

    /// <summary>The key that opens the pop-up and selects text, see <see cref="IGameInput.FindPressedKey"/>.</summary>
    public string PopupKey { get; set; } = "";

    /// <summary>Called after each change.</summary>
    [JsonIgnore]
    public Action OnSave { get; set; } = () => { };

    /// <summary>Reads the settings, with the game's own defaults for what isn't there or can't be used.</summary>
    public static ModSettings Load(string path, GameAdapter game, Action<string> log)
    {
        ModSettings settings = Read(path, log);
        (settings._path, settings._log) = (path, log);
        settings.Repair(game);
        return settings;
    }

    /// <summary>How large windows are drawn. Text of 18 pixels is the normal size on a screen that is 1080 pixels high.</summary>
    internal float ScaleFor(SKSizeI screen) => TextSize / 18f * screen.Height / 1080f;

    public void Save()
    {
        OnSave();
        if (_path == null) return;
        try
        {
            SafeFile.WriteAllText(_path, JsonSerializer.Serialize(this, Format));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log($"Can't save the settings: {error.Message}");
        }
    }

    private static ModSettings Read(string path, Action<string> log)
    {
        try
        {
            if (File.Exists(path)) return JsonSerializer.Deserialize<ModSettings>(File.ReadAllText(path)) ?? new ModSettings();
        }
        catch (JsonException error)
        {
            log($"The settings can't be read and start over: {error.Message}");
        }
        return new ModSettings();
    }

    private static SKColor? ParseColor(string? text) => SKColor.TryParse(text, out SKColor color) ? color : null;

    // The file can be changed by hand
    private void Repair(GameAdapter game)
    {
        if (Service is not (Jiten or Jpdb)) Service = NoService;
        if (!Themes.Exists(Theme)) Theme = game.DefaultTheme;
        if (PopupKey == null || !game.Input.KnowsKey(PopupKey)) PopupKey = game.Input.DefaultPopupKey;
        WordColorsByTheme ??= new Dictionary<string, int>();
        DeckByService ??= new Dictionary<string, long>();
        if (CustomColors?.Length != 5 || CustomColors.Take(3).Any(color => ParseColor(color) == null)) CustomColors = null;
        DictionariesOff ??= Array.Empty<string>();
        MaleVoice ??= Voicevox.DefaultMale;
        FemaleVoice ??= Voicevox.DefaultFemale;
        TextSize = Math.Clamp(TextSize, SmallestText, LargestText);
        VoiceVolume = Math.Clamp(VoiceVolume, 0, 100);
    }

    private sealed class SecretConverter : JsonConverter<string>
    {
        public override string Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            SecretText.FromFile(reader.GetString() ?? "");

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
            writer.WriteStringValue(SecretText.ToFile(value));
    }
}

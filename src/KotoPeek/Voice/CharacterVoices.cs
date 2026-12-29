using System.Text.Json;
using KotoPeek.Settings;

namespace KotoPeek.Voice;

/// <summary>
/// Picks the voice for a text. Each character can have a random one, which stays the same for the whole playthrough.
/// That is kept in KotoPeek's own file, the game's saves are never touched.
/// </summary>
public sealed class CharacterVoices
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };

    private readonly ModSettings _settings;
    private readonly Voicevox _voicevox;
    private readonly IReadOnlyDictionary<string, bool> _isMale;
    private readonly string _path;
    private readonly Random _random = new();
    private readonly object _lock = new();
    private readonly Notes _notes;
    private string _playthrough = CreateId();

    /// <param name="isMale">Whether each character has a male voice. Those who aren't in there can get any.</param>
    /// <param name="path">The file that remembers who got which voice.</param>
    public CharacterVoices(ModSettings settings, Voicevox voicevox, IReadOnlyDictionary<string, bool> isMale, string path)
    {
        _settings = settings;
        _voicevox = voicevox;
        _isMale = isMale;
        _path = path;
        _notes = Read(path);
    }

    /// <summary>Call it when the player starts a new game.</summary>
    public void StartNewGame() => _playthrough = CreateId();

    /// <summary>Call it when the player loads a game.</summary>
    /// <param name="slot">Any name for the place of the save, as long as it stays the same.</param>
    public void LoadFrom(string slot)
    {
        lock (_lock)
        {
            if (_notes.Slots.TryGetValue(slot, out string? known)) _playthrough = known;
            else _notes.Slots[slot] = _playthrough = CreateId();
        }
    }

    /// <summary>Call it when the game is saved.</summary>
    public void SaveTo(string slot)
    {
        lock (_lock)
        {
            if (_notes.Slots.TryGetValue(slot, out string? old) && old == _playthrough) return;
            _notes.Slots[slot] = _playthrough;
            Write();
        }
    }

    /// <param name="speaker">The name of the character, or "" when nobody says it.</param>
    internal async Task<string> PickAsync(string speaker)
    {
        string picked = _settings.VoiceIsMale ? _settings.MaleVoice : _settings.FemaleVoice;
        if (_settings.Random == RandomVoice.Any)
            return PickFrom(await _voicevox.CharactersAsync(_settings.VoiceIsMale).ConfigureAwait(false), picked);
        if (_settings.Random == RandomVoice.Off || speaker == "") return picked;

        string playthrough = _playthrough; // it can change while the voices are loaded
        IReadOnlyList<string> voices = await ListVoicesAsync(speaker).ConfigureAwait(false);
        lock (_lock)
        {
            if (!_notes.Voices.TryGetValue(playthrough, out var cast)) _notes.Voices[playthrough] = cast = new();
            if (cast.TryGetValue(speaker, out string? known) && voices.Contains(known)) return known;

            // Voices that nobody has yet come first
            string[] free = voices.Except(cast.Values).ToArray();
            cast[speaker] = PickFrom(free.Length > 0 ? free : voices, picked);
            Write();
            return cast[speaker];
        }
    }

    private async Task<IReadOnlyList<string>> ListVoicesAsync(string speaker)
    {
        if (_isMale.TryGetValue(speaker, out bool male)) return await _voicevox.CharactersAsync(male).ConfigureAwait(false);
        IReadOnlyList<string> men = await _voicevox.CharactersAsync(true).ConfigureAwait(false);
        IReadOnlyList<string> women = await _voicevox.CharactersAsync(false).ConfigureAwait(false);
        return men.Union(women).ToArray();
    }

    private string PickFrom(IReadOnlyList<string> voices, string otherwise)
    {
        lock (_random) return voices.Count == 0 ? otherwise : voices[_random.Next(voices.Count)];
    }

    private static string CreateId() => Guid.NewGuid().ToString("N")[..12];

    private static Notes Read(string path)
    {
        try
        {
            if (File.Exists(path)) return JsonSerializer.Deserialize<Notes>(File.ReadAllText(path)) ?? new Notes();
        }
        catch (JsonException) { } // only the picked voices are lost
        return new Notes();
    }

    private void Write() => SafeFile.WriteAllText(_path, JsonSerializer.Serialize(_notes, Format));

    private sealed class Notes
    {
        /// <summary>Which playthrough is in which save slot of the game.</summary>
        public Dictionary<string, string> Slots { get; set; } = new();

        /// <summary>The voice of each character in each playthrough.</summary>
        public Dictionary<string, Dictionary<string, string>> Voices { get; set; } = new();
    }
}

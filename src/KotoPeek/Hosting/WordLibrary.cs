using KotoPeek.Lookup;
using KotoPeek.Services;
using KotoPeek.Settings;

namespace KotoPeek.Hosting;

/// <summary>
/// Reads the player's dictionaries in the background, and the words in them, which split texts when no website is
/// picked.
/// </summary>
internal sealed class WordLibrary
{
    private readonly Action<string> _log;
    private readonly string _index;
    private volatile WordList? _words;
    private IReadOnlyList<InstalledDictionary> _wordsFrom = Array.Empty<InstalledDictionary>();
    private Task _reading = Task.CompletedTask;
    private volatile bool _hasNewWords;

    /// <param name="folder">Where the player puts dictionaries for Yomitan.</param>
    public WordLibrary(string folder, ModSettings settings, Action<string> log)
    {
        Folder = folder;
        _index = Path.Combine(folder, "index");
        _log = log;
        Dictionaries = new Dictionaries { IsOff = id => settings.DictionariesOff.Contains(id) };
        Updates = new DictionaryUpdates(Dictionaries);
        Task.Run(LoadDictionaries);
    }

    public string Folder { get; }
    public Dictionaries Dictionaries { get; }
    public DictionaryUpdates Updates { get; }

    /// <summary>Reads the words again when other dictionaries are used. Call it once per frame.</summary>
    public void Update()
    {
        if (!Dictionaries.IsReady || !_reading.IsCompleted) return;
        IReadOnlyList<InstalledDictionary> inUse = Dictionaries.InUse;
        if (_words != null && inUse.SequenceEqual(_wordsFrom)) return;
        _wordsFrom = inUse;
        _reading = Task.Run(() => LoadWords(inUse));
    }

    /// <summary>Whether the words are others than at the last call. Texts have to be split again then.</summary>
    public bool TakeNewWords()
    {
        bool hasNew = _hasNewWords;
        _hasNewWords = false;
        return hasNew;
    }

    /// <summary>What the player has to do before words can be looked up, or null when they can, or when it isn't known yet.</summary>
    public string? MissingSetup(ModSettings settings)
    {
        if (settings.Service == ModSettings.Jpdb && settings.JpdbApiKey.Trim() == "") return "JPDB needs your API key. You can add it in the settings.";
        if (settings.Service != ModSettings.NoService || _words is not { Count: 0 } || !_reading.IsCompleted) return null;
        return Dictionaries.Count > 0
            ? "None of the dictionaries that are switched on has words in it. Switch one on in the settings, or pick Jiten or JPDB there."
            : "There is nothing to look words up in yet. Add a dictionary for Yomitan in the settings, or pick Jiten or JPDB there.";
    }

    /// <summary>Starts using the website and key that are set now.</summary>
    public IWordService CreateService(ModSettings settings) => settings.Service switch
    {
        ModSettings.Jiten => new Jiten(settings.JitenApiKey.Trim()),
        ModSettings.Jpdb => new Jpdb(settings.JpdbApiKey.Trim()),
        _ => new OwnWords(() => _words)
    };

    private void LoadDictionaries()
    {
        try
        {
            Dictionaries.Load(Folder, _index, _log);
            _log($"{Dictionaries.Count} dictionaries ready");
        }
        catch (Exception error)
        {
            _log($"Can't read the dictionaries: {error}");
        }
    }

    private void LoadWords(IReadOnlyList<InstalledDictionary> dictionaries)
    {
        try
        {
            _words = WordList.Load(dictionaries, Path.Combine(_index, "words.list"));
            _log($"{_words.Count} words ready");
        }
        catch (Exception error)
        {
            _words = new WordList();
            _log($"Can't read the words: {error}");
        }
        _hasNewWords = true;
    }
}

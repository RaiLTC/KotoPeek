using KotoPeek.Lookup;
using KotoPeek.Services;
using KotoPeek.Settings;
using KotoPeek.Voice;
using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>The popup of one word: what it shows, and what its buttons do.</summary>
public sealed partial class Popup : Window
{
    private const string ServiceButton = "service";
    private const string SettingsKey = "F8";
    private static readonly TimeSpan RateAgainAfter = TimeSpan.FromSeconds(1);

    private static readonly SKColor Red = SKColor.Parse("#d32c27"); // 言ノ果テ
    private static readonly SKColor Teal = SKColor.Parse("#1f7a72"); // other dictionaries
    private static readonly Dictionary<string, SKColor> GradeColors = new()
    {
        ["Again"] = SKColor.Parse("#ff6b6b"),
        ["Hard"] = SKColor.Parse("#ffb454"),
        ["Good"] = SKColor.Parse("#6fd08c"),
        ["Easy"] = SKColor.Parse("#5cb8ff"),
        ["Nothing"] = SKColor.Parse("#e0605c"),
        ["Something"] = SKColor.Parse("#ff6b6b"),
        ["Okay"] = SKColor.Parse("#6fd08c")
    };
    private static readonly string[] SimpleGrades = { "Again", "Nothing", "Good", "Okay" };

    private readonly Card _card;
    private readonly IWordService _service;
    private readonly Dictionaries _dictionaries;
    private readonly ISpeaker _speaker;

    private readonly Func<Word, Task<bool[]?>>? _guessPitch;
    private readonly Action? _openSettings;

    private Word? _word;
    private bool[]? _guessedPitch;
    private LookupResult? _lookup;
    private string _problem = "";
    private string _note = "";
    private string? _openKanji;
    private bool _rating, _justRated;
    private bool _addingToDeck;
    private IReadOnlyList<Deck> _decks = Array.Empty<Deck>();

    /// <param name="guessPitch">
    /// Used when the website has no pitch accent for the word: whether each mora is high, or null when that isn't known
    /// either.
    /// </param>
    /// <param name="openSettings">What the button with the key of the settings does. Without it, there is no such button.</param>
    public Popup(
        Card card,
        IWordService service,
        Dictionaries dictionaries,
        ModSettings settings,
        Fonts fonts,
        ISpeaker speaker,
        Func<Word, Task<bool[]?>>? guessPitch = null,
        Action? openSettings = null)
        : base(settings, fonts)
    {
        (_card, _service, _dictionaries, _speaker) = (card, service, dictionaries, speaker);
        (_guessPitch, _openSettings) = (guessPitch, openSettings);
        Run(LoadAsync, error => _problem = error);
        if (card.CanUseDecks) Run(CheckDecksAsync, _ => { }); // the button still works without it
    }

    private IReadOnlyList<string> Grades => Settings.GradeRedundant ? _card.GradesWhenRedundant : _card.Grades;

    /// <summary>Without a website, everything comes from the dictionaries.</summary>
    private bool HasService => _service.Name != "";

    protected override void LayOutHead(Page page, float height)
    {
        if (_word == null) return;
        float space = page.Width - 32 - 10;
        if (_card.CanUseDecks)
        {
            var button = new RowButton("decks", IsInUsersDeck ? "In deck" : "Deck +", Plain, ToggleDecks);
            float width = page.WidthOf(button);
            var bounds = SKRect.Create(page.Width - 32 - 8 - width, (height - 32) / 2, width, 32);
            page.Button(button, bounds);
            ShowList("decks", bounds, true, true, _decks.Select(deck =>
            {
                string label = IsIn(deck) ? $"{deck.Name} ✓" : deck.Name;
                return (label, deck.Id == UsersDeck, (Action)(() => Pick(deck)));
            }).ToArray());
            space = bounds.Left - 10;
        }
        if (_openSettings != null)
        {
            var button = new RowButton("settings", SettingsKey, Plain, _openSettings);
            float width = page.WidthOf(button);
            float right = _card.CanUseDecks ? space + 10 - 8 : page.Width - 32 - 8;
            page.Button(button, SKRect.Create(right - width, (height - 32) / 2, width, 32));
            space = right - width - 10;
        }

        const float reading = 16;
        float size = 25;
        bool hasReading = _word.Reading != _word.Spelling && _word.Reading != "";
        float Both() => page.Measure(_word.Spelling, size, true) + (hasReading ? 10 + page.Measure(_word.Reading, reading) : 0);
        if (Both() <= space || !hasReading)
        {
            while (size > 14 && Both() > space) size--;
            page.Label(page.Shorten(_word.Spelling, size, space, true), 0, height / 2 - size * 0.75f, size, Theme.Text, bold: true);
            if (!hasReading) return;
            float baseline = height / 2 - size * 0.75f + size * 0.98f;
            page.Label(_word.Reading, page.Measure(_word.Spelling, size, true) + 10, baseline - reading * 0.98f, reading, Theme.Muted);
            return;
        }
        // A long word has its reading above it
        size = 20;
        while (size > 12 && page.Measure(_word.Spelling, size, true) > space) size--;
        page.Label(page.Shorten(_word.Reading, 12, space), 0, 5, 12, Theme.Muted);
        page.Label(page.Shorten(_word.Spelling, size, space, true), 0, 34 - size * 0.75f, size, Theme.Text, bold: true);
    }

    protected override void LayOut(Page page)
    {
        if (_word == null)
        {
            page.Text(_problem == "" ? "Loading…" : _problem, 16, Theme.Text);
            return;
        }
        LayOutFacts(page);

        var sounds = new List<RowButton>();
        if (_card.HasSound) sounds.Add(new("hear service", $"▶ {_service.Name}", Plain, () => Hear(PlayFromService)));
        sounds.Add(new("hear voicevox", "▶ VOICEVOX", Plain, () => Hear(onProblem => _speaker.Speak(_word, onProblem))));
        page.Row(sounds);

        RowButton[] grades = GradeButtons().ToArray();
        if (grades.Length > 0)
        {
            page.Y += 9;
            page.Row(grades);
        }
        if (_note != "")
        {
            page.Y += 6;
            if (_justRated && _card.CanUndo) LayOutUndo(page);
            else page.Text(_note, 13.5f, Theme.Muted);
        }

        page.Band(Theme.Box, SidePadding, 11, () => LayOutWord(page));
        if (_lookup?.Kanji.Count > 0) LayOutKanji(page);
        else page.Y -= 12;
    }

    private static SKColor ColorOf(DictionaryInfo dictionary) => dictionary.IsKotonohate ? Red : Teal;

    private static SKColor Dimmed(SKColor color, bool dim) => dim ? color.WithAlpha(110) : color;

    /// <summary>The deck that was picked last, or the only one. Null when it isn't known which one the user wants.</summary>
    private long? UsersDeck
    {
        get
        {
            if (Settings.Deck is { } picked && (_decks.Count == 0 || _decks.Any(deck => deck.Id == picked))) return picked;
            return _decks.Count == 1 ? _decks[0].Id : null;
        }
    }

    /// <summary>Whether the word is in the user's deck. Until they have picked one, any of their decks counts.</summary>
    internal bool IsInUsersDeck => UsersDeck is { } id ? _card.DeckIds.Contains(id) : _decks.Any(IsIn);

    private bool IsIn(Deck deck) => _card.DeckIds.Contains(deck.Id);

    /// <summary>What to do when there are none, or "" when there are.</summary>
    private string NoDictionaries()
    {
        if (_dictionaries.InUse.Count > 0) return "";
        return _dictionaries.Count > 0
            ? $"All dictionaries are off, see {SettingsKey}"
            : $"Put dictionaries for Yomitan in the mod's folder to see their explanations, see {SettingsKey}";
    }

    private async Task LoadAsync()
    {
        Word word = await _card.LoadWordAsync().ConfigureAwait(false);
        Arrived.Enqueue(() => _word = word);
        Run(() => GuessPitchAsync(word), _ => { });
        while (!_dictionaries.IsReady)
        {
            Arrived.Enqueue(() => _problem = "Reading the dictionaries, this is only needed once…");
            await Task.Delay(250).ConfigureAwait(false);
        }
        LookupResult lookup = _dictionaries.LookUp(word.Spelling, word.Reading);
        Arrived.Enqueue(() => (_lookup, _problem) = (lookup, NoDictionaries()));
    }

    private void Hear(Action<Action<string>> play)
    {
        _justRated = false;
        _note = "";
        play(problem => Arrived.Enqueue(() => _note = problem));
    }

}

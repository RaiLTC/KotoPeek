using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using KotoPeek.Voice;

namespace KotoPeek.Services;

/// <summary>jiten.moe. Without an API key it splits texts and explains words, but knows no states.</summary>
public sealed class Jiten : IWordService
{
    private const int WordList = 2; // the only type of deck that words can be added to
    private static readonly string[] StateNames = { "new", "young", "mature", "blacklisted", "due", "mastered", "redundant", "suspended" };
    private static readonly string[] GradeNames = { "Again", "Hard", "Good", "Easy" };

    private readonly WebClient _web;
    private readonly bool _hasKey;
    private readonly DeckList _decks;
    private readonly ConcurrentDictionary<(int, int), JitenCard> _cards = new();

    public Jiten(string apiKey, HttpMessageHandler? handler = null)
    {
        _hasKey = apiKey != "";
        _web = new WebClient(Name, "https://api.jiten.moe/api/", _hasKey ? new AuthenticationHeaderValue("ApiKey", apiKey) : null, handler);
        _decks = new DeckList(LoadDecksAsync);
    }

    public string Name => "Jiten";
    public string Color => "#9333ea";
    public bool KnowsStates => _hasKey;
    public int MaxTexts => _hasKey ? 20 : 1;
    public TimeSpan Interval => TimeSpan.FromMilliseconds(_hasKey ? 1000 : 600);

    public Task<IReadOnlyList<Token[]>> ParseAsync(IReadOnlyList<string> texts) =>
        _hasKey ? ParseWithKeyAsync(texts.Select(Readable).ToArray()) : ParseWithoutKeyAsync(Readable(texts[0]));

    /// <summary>
    /// 1日 -> １日, … -> 。 Jiten only knows such words with wide digits, and doesn't split words between dots.
    /// The length stays the same.
    /// </summary>
    private static string Readable(string text) => string.Concat(text.Select(character => character switch
    {
        >= '0' and <= '9' => (char)(character - '0' + '０'),
        '…' or '‥' => '。',
        _ => character
    }));

    private async Task<IReadOnlyList<Token[]>> ParseWithoutKeyAsync(string text)
    {
        JsonElement parts = await _web.GetAsync($"vocabulary/parse?text={Uri.EscapeDataString(text)}").ConfigureAwait(false);
        var tokens = new List<Token>();
        int end = 0;
        foreach (JsonElement part in parts.EnumerateArray())
        {
            string original = part.GetProperty("originalText").GetString()!;
            int start = text.IndexOf(original, end, StringComparison.Ordinal);
            if (start < 0) continue;
            end = start + original.Length;
            var id = IdOf(part);
            if (id.Word != 0) tokens.Add(new Token(start, end, _cards.GetOrAdd(id, _ => new JitenCard(this, id))));
        }
        return new[] { tokens.ToArray() };
    }

    private async Task<IReadOnlyList<Token[]>> ParseWithKeyAsync(IReadOnlyList<string> texts)
    {
        JsonElement answer = await _web.PostAsync("reader/parse", new { text = texts }).ConfigureAwait(false);
        foreach (JsonElement vocabulary in answer.GetProperty("vocabulary").EnumerateArray())
        {
            var id = IdOf(vocabulary);
            JitenCard card = _cards.GetOrAdd(id, _ => new JitenCard(this, id));
            card.Word = ReadWord(vocabulary.GetProperty("spelling").GetString()!, vocabulary.GetProperty("reading").GetString()!,
                vocabulary.Get("meaningsChunks").Items().Meanings(), vocabulary);
            card.States = StatesOf(vocabulary.Get("knownState"), "mature");
            card.DeckIds = vocabulary.Get("studyDeckIds").Items().Select(deck => deck.GetInt64()).ToArray();
        }
        return answer.GetProperty("tokens").EnumerateArray().Select(group => group.EnumerateArray()
            .Select(token => (Id: IdOf(token), Start: token.GetProperty("start").GetInt32(), End: token.GetProperty("end").GetInt32()))
            .Where(token => _cards.ContainsKey(token.Id))
            .Select(token => new Token(token.Start, token.End, _cards[token.Id])).ToArray()).ToArray();
    }

    private async Task<IReadOnlyList<Deck>> LoadDecksAsync()
    {
        JsonElement decks = await _web.PostAsync("srs/reader-study-decks", null).ConfigureAwait(false);
        return decks.EnumerateArray().Where(deck => deck.GetProperty("deckType").GetInt32() == WordList)
            .Select(deck => new Deck(deck.GetProperty("userStudyDeckId").GetInt64(), deck.GetProperty("name").GetString()!)).ToArray();
    }

    private static (int Word, int Reading) IdOf(JsonElement json) =>
        (json.GetProperty("wordId").GetInt32(), json.GetProperty("readingIndex").GetInt32());

    private static string[] StatesOf(JsonElement? states, string fallback)
    {
        int[] numbers = states.Items().Select(state => state.GetInt32()).ToArray();
        return numbers.Length == 0
            ? new[] { fallback }
            : numbers.Where(n => n >= 0 && n < StateNames.Length).Select(n => StateNames[n]).ToArray();
    }

    private static Word ReadWord(string spelling, string annotatedReading, IReadOnlyList<string> meanings, JsonElement details)
    {
        string reading = ReadingOf(annotatedReading);
        bool[][] pitches = details.Get("pitchAccents").Items().Select(drop => Pitch.FromDrop(reading, drop.GetInt32())).ToArray();
        return new Word(spelling, reading, meanings, pitches,
            (details.Get("mainReading") ?? details).Get("frequencyRank")?.GetInt32() ?? 0);
    }

    /// <summary>友[とも]達[だち] -> ともだち</summary>
    public static string ReadingOf(string annotated) => Regex.Replace(annotated, @"[^\u3040-\u30ff\[\]]+\[([^\]]*)\]", "$1");

    private static string SpellingOf(string annotated) => Regex.Replace(annotated, @"\[[^\]]*\]", "");

    private sealed class JitenCard : Card
    {
        private readonly Jiten _jiten;
        private readonly (int Word, int Reading) _id;
        private readonly ConcurrentDictionary<bool, Sound> _sounds = new();
        private int _refreshes;
        internal Word? Word;

        public JitenCard(Jiten jiten, (int, int) id) => (_jiten, _id) = (jiten, id);

        public override IReadOnlyList<string> Grades => States.Contains("redundant") ? Array.Empty<string>() : GradesWhenRedundant;

        public override IReadOnlyList<string> GradesWhenRedundant =>
            !_jiten._hasKey || States.Contains("suspended") ? Array.Empty<string>() : GradeNames;

        public override bool CanUseDecks => _jiten._hasKey && !States.Contains("redundant");

        public override async Task<Word> LoadWordAsync()
        {
            if (Word != null) return Word;
            JsonElement info = await _jiten._web.GetAsync($"vocabulary/{_id.Word}/{_id.Reading}/info").ConfigureAwait(false);
            string text = info.GetProperty("mainReading").GetProperty("text").GetString()!;
            var meanings = info.Get("definitions").Items().Select(d => d.GetProperty("meanings")).Meanings();
            return Word = ReadWord(SpellingOf(text), text, meanings, info);
        }

        public override bool HasSound => true;

        public override async Task<Sound> LoadSoundAsync(bool male)
        {
            if (!_sounds.TryGetValue(male, out Sound? sound))
            {
                string path = $"tts/word/{_id.Word}/{_id.Reading}?voice={(male ? "male" : "female")}";
                _sounds[male] = sound = OggOpus.Decode(await _jiten._web.GetBytesAsync(path).ConfigureAwait(false));
            }
            return sound;
        }

        public override async Task RateAsync(int grade)
        {
            var review = new { wordId = _id.Word, readingIndex = _id.Reading, rating = grade + 1, clientRequestId = Guid.NewGuid() };
            await _jiten._web.PostOnlyAsync("srs/review", review).ConfigureAwait(false);
            await RefreshAsync().ConfigureAwait(false);
        }

        public override bool CanUndo => true;

        public override async Task UndoAsync()
        {
            await _jiten._web.PostOnlyAsync("srs/undo-review", new { wordId = _id.Word, readingIndex = _id.Reading }).ConfigureAwait(false);
            await RefreshAsync().ConfigureAwait(false);
        }

        public override Task<IReadOnlyList<Deck>> ListDecksAsync() => _jiten._decks.GetAsync();

        public override Task CheckDecksAsync(long? deckId) => RefreshAsync();

        public override async Task AddToDeckAsync(long deckId)
        {
            var word = new { wordId = _id.Word, readingIndex = _id.Reading, occurrences = 1 };
            await _jiten._web.PostOnlyAsync($"srs/study-decks/{deckId}/words", word).ConfigureAwait(false);
            DeckIds = DeckIds.Append(deckId).ToArray();
            await RefreshAsync().ConfigureAwait(false);
        }

        // Changes are already saved when this runs. If it fails, only what is shown is old.
        private async Task RefreshAsync()
        {
            int refresh = Interlocked.Increment(ref _refreshes);
            try
            {
                var wanted = new { words = new[] { new[] { _id.Word, _id.Reading } } };
                JsonElement answer = await _jiten._web.PostAsync("reader/lookup-vocabulary", wanted).ConfigureAwait(false);
                if (refresh != _refreshes) return; // something was changed in the meantime
                States = StatesOf(answer.Get("result").Items().Cast<JsonElement?>().FirstOrDefault(), "new");
                if (answer.Get("decks").Items().Cast<JsonElement?>().FirstOrDefault() is { } decks)
                    DeckIds = ((JsonElement?)decks).Items().Select(deck => deck.GetInt64()).ToArray();
            }
            catch (ServiceException) { }
        }
    }
}

using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using KotoPeek.Voice;

namespace KotoPeek.Services;

/// <summary>jpdb.io. Only works with an API key.</summary>
public sealed class Jpdb : IWordService
{
    private static readonly string[] Fields =
    {
        "vid", "sid", "spelling", "reading", "meanings_chunks", "card_state", "pitch_accent", "frequency_rank"
    };
    private static readonly string[] GradeNames = { "Nothing", "Something", "Hard", "Okay", "Easy" };
    private static readonly Dictionary<string, string[]> StateNames = new()
    {
        ["new"] = new[] { "new" },
        ["not-in-deck"] = new[] { "new" },
        ["learning"] = new[] { "young" },
        ["known"] = new[] { "mature" },
        ["never-forget"] = new[] { "mastered" },
        ["due"] = new[] { "due" },
        ["failed"] = new[] { "due", "failed" },
        ["blacklisted"] = new[] { "blacklisted" },
        ["suspended"] = new[] { "suspended" },
        ["locked"] = new[] { "suspended" },
        ["redundant"] = new[] { "redundant" }
    };

    private readonly WebClient _web;
    private readonly bool _hasKey;
    private readonly DeckList _decks;
    private readonly ConcurrentDictionary<long, DeckWords> _deckWords = new();
    private readonly ConcurrentDictionary<(long, long), JpdbCard> _cards = new();

    public Jpdb(string apiKey, HttpMessageHandler? handler = null)
    {
        _hasKey = apiKey != "";
        _web = new WebClient(Name, "https://jpdb.io/api/v1/", new AuthenticationHeaderValue("Bearer", apiKey), handler);
        _decks = new DeckList(LoadDecksAsync);
    }

    public string Name => "JPDB";
    public string Color => "#2b6ddf";
    public bool KnowsStates => _hasKey;
    public int MaxTexts => 20;
    public TimeSpan Interval => TimeSpan.FromSeconds(1);

    public async Task<IReadOnlyList<Token[]>> ParseAsync(IReadOnlyList<string> texts)
    {
        if (!_hasKey) throw new ServiceException("JPDB needs an API key, add it in this mod's settings (F8)");
        JsonElement answer = await _web.PostAsync("parse", new
        {
            text = texts,
            position_length_encoding = "utf16",
            token_fields = new[] { "vocabulary_index", "position", "length" },
            vocabulary_fields = Fields
        }).ConfigureAwait(false);

        Card[] cards = answer.GetProperty("vocabulary").EnumerateArray().Select(ReadCard).ToArray();
        return answer.GetProperty("tokens").EnumerateArray().Select(group => group.EnumerateArray().Select(token =>
        {
            int start = token[1].GetInt32();
            return new Token(start, start + token[2].GetInt32(), cards[token[0].GetInt32()]);
        }).ToArray()).ToArray();
    }

    private Card ReadCard(JsonElement v)
    {
        var id = (v[0].GetInt64(), v[1].GetInt64());
        string reading = v[3].GetString()!;
        JpdbCard card = _cards.GetOrAdd(id, _ => new JpdbCard(this, id));
        card.Word = new Word(v[2].GetString()!, reading, ((JsonElement?)v[4]).Items().Meanings(),
            ((JsonElement?)v[6]).Items().Select(letters => Pitch.FromLetters(reading, letters.GetString()!)).ToArray(),
            v[7].ValueKind == JsonValueKind.Number ? v[7].GetInt32() : 0);
        card.States = StatesOf(v[5]);
        return card;
    }

    private async Task<IReadOnlyList<Deck>> LoadDecksAsync()
    {
        JsonElement answer = await _web.PostAsync("list-user-decks", new { fields = new[] { "id", "name" } }).ConfigureAwait(false);
        // The built-in decks, such as the blacklist, have a name as their id
        return answer.GetProperty("decks").EnumerateArray().Where(deck => deck[0].ValueKind == JsonValueKind.Number)
            .Select(deck => new Deck(deck[0].GetInt64(), deck[1].GetString()!)).ToArray();
    }

    /// <summary>The words of a deck. They are asked for again after a minute, or when a word was added here.</summary>
    private DeckWords WordsOf(long deckId)
    {
        if (_deckWords.TryGetValue(deckId, out DeckWords? known) && !known.IsOld) return known;
        return _deckWords[deckId] = new DeckWords(LoadAsync());

        async Task<HashSet<(long, long)>> LoadAsync()
        {
            JsonElement answer = await _web.PostAsync("deck/list-vocabulary", new { id = deckId }).ConfigureAwait(false);
            return answer.GetProperty("vocabulary").EnumerateArray().Select(id => (id[0].GetInt64(), id[1].GetInt64())).ToHashSet();
        }
    }

    private sealed class DeckWords
    {
        private readonly DateTime _askedAt = DateTime.UtcNow;

        public DeckWords(Task<HashSet<(long, long)>> ids) => Ids = ids;

        public Task<HashSet<(long, long)>> Ids { get; }
        public bool IsOld => Ids.IsFaulted || DateTime.UtcNow - _askedAt > TimeSpan.FromMinutes(1);
    }

    private static string[] StatesOf(JsonElement? states)
    {
        string[] names = states
            .Items()
            .SelectMany(state => StateNames.GetValueOrDefault(state.GetString()!, Array.Empty<string>()))
            .ToArray();
        return states.Items().Any() ? names : new[] { "new" };
    }

    private sealed class JpdbCard : Card
    {
        private readonly Jpdb _jpdb;
        private readonly (long Vid, long Sid) _id;
        internal Word Word = null!;

        public JpdbCard(Jpdb jpdb, (long, long) id) => (_jpdb, _id) = (jpdb, id);

        public override IReadOnlyList<string> Grades => GradeNames;
        public override bool CanUseDecks => true;
        public override Task<Word> LoadWordAsync() => Task.FromResult(Word);

        public override async Task RateAsync(int grade)
        {
            var review = new { vid = _id.Vid, sid = _id.Sid, grade = GradeNames[grade].ToLowerInvariant() };
            await _jpdb._web.PostOnlyAsync("review", review).ConfigureAwait(false);
            await RefreshAsync().ConfigureAwait(false);
        }

        public override Task<IReadOnlyList<Deck>> ListDecksAsync() => _jpdb._decks.GetAsync();

        public override async Task CheckDecksAsync(long? deckId)
        {
            if (deckId is not { } id) return;
            DeckWords words = _jpdb.WordsOf(id);
            HashSet<(long, long)> ids = await words.Ids.ConfigureAwait(false);
            // A list from before the word was added here is no longer the known one
            if (!_jpdb._deckWords.TryGetValue(id, out DeckWords? known) || known != words) return;
            IEnumerable<long> others = DeckIds.Where(other => other != id);
            DeckIds = (ids.Contains(_id) ? others.Append(id) : others).ToArray();
        }

        public override async Task AddToDeckAsync(long deckId)
        {
            var word = new { id = deckId, vocabulary = new[] { new[] { _id.Vid, _id.Sid } } };
            await _jpdb._web.PostOnlyAsync("deck/add-vocabulary", word).ConfigureAwait(false);
            _jpdb._deckWords.TryRemove(deckId, out _);
            DeckIds = DeckIds.Append(deckId).Distinct().ToArray();
            await RefreshAsync().ConfigureAwait(false);
        }

        // The change is already saved when this runs. If it fails, only the color is old.
        private async Task RefreshAsync()
        {
            try
            {
                var wanted = new { list = new[] { new[] { _id.Vid, _id.Sid } }, fields = new[] { "card_state" } };
                JsonElement answer = await _jpdb._web.PostAsync("lookup-vocabulary", wanted).ConfigureAwait(false);
                JsonElement? info = answer.Get("vocabulary_info").Items().Cast<JsonElement?>().FirstOrDefault();
                if (info is { ValueKind: JsonValueKind.Array } known) States = StatesOf(known[0]);
            }
            catch (ServiceException) { }
        }
    }
}

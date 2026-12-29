namespace KotoPeek.Services;

/// <summary>Asks for the user's decks again after a minute, for when they have made a new one.</summary>
internal sealed class DeckList
{
    private readonly Func<Task<IReadOnlyList<Deck>>> _load;
    private Task<IReadOnlyList<Deck>>? _decks;
    private DateTime _loadedAt;

    public DeckList(Func<Task<IReadOnlyList<Deck>>> load) => _load = load;

    public Task<IReadOnlyList<Deck>> GetAsync()
    {
        if (_decks == null || _decks.IsFaulted || DateTime.UtcNow - _loadedAt > TimeSpan.FromMinutes(1))
        {
            _loadedAt = DateTime.UtcNow;
            _decks = _load();
        }
        return _decks;
    }
}

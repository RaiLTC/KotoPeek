using KotoPeek.Voice;

namespace KotoPeek.Services;

/// <summary>A word of the user. Every place it appears in shares the same card.</summary>
public abstract class Card
{
    /// <summary>How well the user knows the word, in Jiten Reader's names. Empty without an API key.</summary>
    public IReadOnlyList<string> States { get; internal set; } = Array.Empty<string>();

    /// <summary>The decks the word is known to be in, see <see cref="CheckDecksAsync"/>.</summary>
    public IReadOnlyList<long> DeckIds { get; internal set; } = Array.Empty<long>();

    /// <summary>Empty when the word can't be rated.</summary>
    public virtual IReadOnlyList<string> Grades => Array.Empty<string>();

    /// <summary>Also for a word that only mirrors another form, such as たべる for 食べる. Rating it makes a card of its own.</summary>
    public virtual IReadOnlyList<string> GradesWhenRedundant => Grades;

    public virtual bool CanUseDecks => false;

    public abstract Task<Word> LoadWordAsync();

    /// <summary>Whether the website has the word as sound.</summary>
    public virtual bool HasSound => false;

    public virtual Task<Sound> LoadSoundAsync(bool male) => throw new NotSupportedException();

    /// <summary>Saves a real review on the user's account and updates <see cref="States"/>.</summary>
    public virtual Task RateAsync(int grade) => throw new NotSupportedException();

    /// <summary>Whether the website lets other apps take back a review.</summary>
    public virtual bool CanUndo => false;

    /// <summary>
    /// Removes the word's latest review from the user's account and updates <see cref="States"/>. Only for one that was
    /// just made here.
    /// </summary>
    public virtual Task UndoAsync() => throw new NotSupportedException();

    public virtual Task<IReadOnlyList<Deck>> ListDecksAsync() => throw new NotSupportedException();

    /// <summary>Updates <see cref="DeckIds"/>, for when the user has changed their decks on the website.</summary>
    /// <param name="deckId">The deck that matters most. JPDB can only be asked about one deck at a time.</param>
    public virtual Task CheckDecksAsync(long? deckId) => Task.CompletedTask;

    /// <summary>Changes the user's deck.</summary>
    public virtual Task AddToDeckAsync(long deckId) => throw new NotSupportedException();
}

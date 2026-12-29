using KotoPeek.Services;

namespace KotoPeek.Tests.Fakes;

/// <summary>A word of a pretend account. Nothing is sent anywhere.</summary>
internal sealed class FakeCard : Card
{
    private readonly Word _word;

    public FakeCard(Word word, params string[] states) => (_word, States) = (word, states);

    public List<string> Done { get; } = new();
    public Deck[] Decks { get; init; } = Array.Empty<Deck>();

    /// <summary>The decks the website answers with. Until then, the word is in none.</summary>
    public long[] DecksOnWebsite { get; set; } = Array.Empty<long>();

    public override bool CanUseDecks => Decks.Length > 0;

    public override Task<IReadOnlyList<Deck>> ListDecksAsync() => Task.FromResult<IReadOnlyList<Deck>>(Decks);

    public override Task CheckDecksAsync(long? deckId)
    {
        Done.Add($"check {deckId}");
        DeckIds = DecksOnWebsite;
        return Task.CompletedTask;
    }

    public override Task AddToDeckAsync(long deckId)
    {
        Done.Add($"add {deckId}");
        DeckIds = DeckIds.Append(deckId).ToArray();
        return Task.CompletedTask;
    }

    public override bool CanUndo => true;
    public override bool HasSound => true;
    public override IReadOnlyList<string> Grades => States.Contains("redundant") ? Array.Empty<string>() : GradesWhenRedundant;
    public override IReadOnlyList<string> GradesWhenRedundant => new[] { "Again", "Hard", "Good", "Easy" };

    public override Task<Word> LoadWordAsync() => Task.FromResult(_word);

    public override Task RateAsync(int grade)
    {
        Done.Add($"rate {grade}");
        return Task.CompletedTask;
    }

    public override Task UndoAsync()
    {
        Done.Add("undo");
        return Task.CompletedTask;
    }
}

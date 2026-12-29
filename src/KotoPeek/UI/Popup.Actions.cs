using KotoPeek.Services;
using SkiaSharp;

namespace KotoPeek.UI;

// What changes the player's account: grades and decks
public sealed partial class Popup
{
    private void LayOutUndo(Page page)
    {
        page.Label(_note, 0, page.Y + 4, 13.5f, Theme.Muted);
        SKColor dimmed = Dimmed(Theme.Muted, true);
        var button = new RowButton("undo", "Undo", _rating ? new ButtonLook(dimmed, dimmed) : Plain, Undo);
        page.Button(button, SKRect.Create(page.Measure(_note, 13.5f) + 12, page.Y, page.WidthOf(button), 28));
        page.Y += 30;
    }

    private IEnumerable<RowButton> GradeButtons()
    {
        // JPDB has both Nothing and Again. With two buttons, only the first one is needed.
        bool hasNothing = Grades.Contains("Nothing");
        for (int i = 0; i < Grades.Count; i++)
        {
            string name = Grades[i];
            bool isSimple = SimpleGrades.Contains(name) && !(name == "Again" && hasNothing);
            if (Settings.TwoGrades && !isSimple) continue;
            int grade = i;
            SKColor color = Dimmed(Theme.Ink(GradeColors[name]), _rating);
            yield return new RowButton($"grade {i}", name, new ButtonLook(color, Theme.Box, Theme.Box), () => Rate(grade));
        }
    }

    private void PlayFromService(Action<string> onProblem) =>
        _speaker.Play(() => _card.LoadSoundAsync(Settings.VoiceIsMale), onProblem);

    private void Rate(int grade)
    {
        if (_rating) return; // a second click would count as another review
        _rating = true;
        _justRated = false;
        _note = "Saving…";
        Run(async () =>
        {
            try
            {
                string name = Grades.ElementAtOrDefault(grade) ?? "";
                await _card.RateAsync(grade).ConfigureAwait(false);
                Arrived.Enqueue(() => (_note, _justRated) = ($"Graded as {name}", true));
            }
            finally
            {
                await Task.Delay(RateAgainAfter).ConfigureAwait(false);
                Arrived.Enqueue(() => _rating = false);
            }
        }, error => _note = $"{error}. Your rating may not have been saved.");
    }

    /// <summary>Takes back the grade that was just given.</summary>
    private void Undo()
    {
        if (_rating || !_justRated) return; // a second click would remove an older review too
        _rating = true;
        _justRated = false;
        _note = "Undoing…";
        Run(async () =>
        {
            try
            {
                await _card.UndoAsync().ConfigureAwait(false);
                Arrived.Enqueue(() => _note = "Grade undone");
            }
            finally
            {
                await Task.Delay(RateAgainAfter).ConfigureAwait(false);
                Arrived.Enqueue(() => _rating = false);
            }
        }, error => _note = $"{error}. Your grade may still be there.");
    }

    private async Task CheckDecksAsync()
    {
        IReadOnlyList<Deck> decks = await _card.ListDecksAsync().ConfigureAwait(false);
        var usersDeck = new TaskCompletionSource<long?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Arrived.Enqueue(() =>
        {
            _decks = decks;
            usersDeck.SetResult(UsersDeck);
        });
        await _card.CheckDecksAsync(await usersDeck.Task.ConfigureAwait(false)).ConfigureAwait(false);
        Arrived.Enqueue(() => { }); // draws the window again
    }

    /// <summary>With one deck, the word goes right into it. With more, the user picks from a list.</summary>
    private void ToggleDecks()
    {
        _justRated = false;
        _note = "Loading your decks…";
        Run(async () =>
        {
            IReadOnlyList<Deck> decks = await _card.ListDecksAsync().ConfigureAwait(false);
            Arrived.Enqueue(() =>
            {
                _decks = decks;
                _note = decks.Count > 0 ? "" : "No decks yet. Create a word list on the website first.";
                if (decks.Count == 1) Pick(decks[0]);
                else if (decks.Count > 1) OpenList("decks");
            });
        }, error => _note = error);
    }

    /// <summary>Adds the word to this deck, which is the user's deck from now on.</summary>
    private void Pick(Deck deck)
    {
        if (Settings.Deck != deck.Id)
        {
            Settings.Deck = deck.Id;
            Settings.Save();
        }
        if (IsIn(deck)) _note = $"Already in {deck.Name}";
        if (_addingToDeck || IsIn(deck)) return;
        _addingToDeck = true;
        _note = "Adding…";
        Run(async () =>
        {
            try
            {
                await _card.AddToDeckAsync(deck.Id).ConfigureAwait(false);
                Arrived.Enqueue(() => _note = $"Added to {deck.Name}");
            }
            finally
            {
                Arrived.Enqueue(() => _addingToDeck = false);
            }
        }, error => _note = $"{error}. The word may not have been added.");
    }
}

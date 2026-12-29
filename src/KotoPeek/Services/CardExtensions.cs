using KotoPeek.Settings;
using KotoPeek.UI;

namespace KotoPeek.Services;

public static class CardExtensions
{
    /// <summary>Null for words that keep the game's own color.</summary>
    public static WordState? StateFor(this Card card, ModSettings settings)
    {
        if (!settings.ColorRedundant && card.States.Contains("redundant")) return null;
        if (card.States.Contains("due") || card.States.Contains("failed")) return WordState.Due;
        if (card.States.Contains("new")) return WordState.New;
        return card.States.Contains("young") ? WordState.Learning : null;
    }
}

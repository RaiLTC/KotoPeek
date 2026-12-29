using KotoPeek.Settings;
using KotoPeek.UI;

namespace KotoPeek.Services;

public static class CardExtensions
{
    /// <summary>Null for words that never get a color, such as blacklisted ones.</summary>
    public static WordState? StateFor(this Card card, ModSettings settings)
    {
        if (!settings.ColorRedundant && card.States.Contains("redundant")) return null;
        if (card.States.Contains("due") || card.States.Contains("failed")) return WordState.Due;
        if (card.States.Contains("new")) return WordState.New;
        if (card.States.Contains("young")) return WordState.Learning;
        if (card.States.Contains("mastered")) return WordState.Mastered;
        return card.States.Contains("mature") ? WordState.Mature : null;
    }
}

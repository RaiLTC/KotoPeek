using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Colors for words by how well the player knows them.</summary>
/// <param name="Mature">Null to keep the game's own color, like <paramref name="Mastered"/>.</param>
public sealed record WordColors(
    string Name,
    SKColor New,
    SKColor Learning,
    SKColor Due,
    SKColor? Mature = null,
    SKColor? Mastered = null)
{
    public WordColors(string name, string newWords, string learning, string due)
        : this(name, SKColor.Parse(newWords), SKColor.Parse(learning), SKColor.Parse(due)) { }

    /// <summary>Null when words keep the game's own color.</summary>
    public SKColor? Of(WordState state) => state switch
    {
        WordState.New => New,
        WordState.Learning => Learning,
        WordState.Due => Due,
        WordState.Mature => Mature,
        _ => Mastered
    };
}

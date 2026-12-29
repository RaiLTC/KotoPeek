using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Colors for words that are new, being learned, or due.</summary>
public sealed record WordColors(string Name, SKColor New, SKColor Learning, SKColor Due)
{
    public WordColors(string name, string newWords, string learning, string due)
        : this(name, SKColor.Parse(newWords), SKColor.Parse(learning), SKColor.Parse(due)) { }

    public SKColor Of(WordState state) => state switch
    {
        WordState.New => New,
        WordState.Learning => Learning,
        _ => Due
    };
}

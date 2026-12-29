using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>One text that can be seen in the game. All places are in pixels from the top left of the screen.</summary>
public interface IGameText
{
    /// <summary>What it says, without furigana.</summary>
    public string Text { get; }

    /// <summary>Whether the game still shows it, with the same words.</summary>
    public bool IsCurrent { get; }

    /// <summary>The color of its letters. Words are marked in it.</summary>
    public SKColor Color { get; }

    /// <summary>The character who says it, or "" when nobody does.</summary>
    public string Speaker { get; }

    /// <summary>The box around it when it is a dialogue, or null. The voice button is shown above it.</summary>
    public SKRect? DialogueBox { get; }

    /// <summary>Where its characters are. The index is the one in <see cref="Text"/>. Hidden characters are left out.</summary>
    public IEnumerable<CharacterPlace> GetCharacters();
}

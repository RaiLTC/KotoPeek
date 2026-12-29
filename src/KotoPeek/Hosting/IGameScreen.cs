using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>What the game shows at the moment.</summary>
public interface IGameScreen
{
    public SKSizeI Size { get; }

    /// <summary>The Japanese texts that can be seen. The one in front comes last.</summary>
    public IReadOnlyList<IGameText> Texts { get; }

    /// <summary>Gives words the color of how well the player knows them. Called every frame, after the game has drawn its texts.</summary>
    /// <param name="colorsOf">
    /// Gives a function for a text, or null while its words aren't known yet.
    /// That function gives the color of the character at an index, or null when it keeps the game's own color.
    /// </param>
    public void ColorWords(Func<string, Func<int, SKColor?>?> colorsOf);

    /// <summary>Gives all texts the game's own colors again.</summary>
    public void ResetColors();
}

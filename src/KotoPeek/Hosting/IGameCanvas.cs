using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>Draws over everything in the game.</summary>
public interface IGameCanvas
{
    /// <summary>Adds a picture that stays until it is disposed.</summary>
    public IGamePicture AddPicture();

    /// <summary>Fills a box behind all pictures. It is only there for one frame.</summary>
    public void FillBox(SKRect bounds, SKColor color);
}

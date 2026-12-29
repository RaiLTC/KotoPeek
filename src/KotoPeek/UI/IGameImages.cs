using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Images of the running game.</summary>
public interface IGameImages
{
    /// <summary>Null when the game hasn't loaded an image with this name. Then something similar is drawn.</summary>
    public SKBitmap? Find(string name);
}

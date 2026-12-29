using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>A picture that is drawn over the game.</summary>
public interface IGamePicture : IDisposable
{
    /// <summary>Replaces what the picture shows. The bitmap is disposed after this call, so its pixels have to be copied.</summary>
    public void SetImage(SKBitmap image);

    /// <summary>Shows the picture at a place, one pixel of the image on one pixel of the screen.</summary>
    public void ShowAt(SKPointI corner);

    public void Hide();
}

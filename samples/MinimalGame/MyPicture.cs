using KotoPeek.Hosting;
using SkiaSharp;

namespace MinimalGame;

public sealed class MyPicture : IGamePicture
{
    private SKBitmap? _image;
    private SKPointI? _corner;

    /// <summary>Whether it shows a window, and not only the small voice button.</summary>
    public bool IsWindow => _corner != null && _image?.Width > 100;

    public void SetImage(SKBitmap image)
    {
        _image?.Dispose();
        _image = image.Copy();
    }

    public void ShowAt(SKPointI corner) => _corner = corner;

    public void Hide() => _corner = null;

    public void Draw(SKCanvas canvas)
    {
        if (_image != null && _corner is { } corner) canvas.DrawBitmap(_image, corner);
    }

    public void Dispose()
    {
        _image?.Dispose();
        _image = null;
    }
}

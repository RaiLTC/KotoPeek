using KotoPeek.UI;
using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>Shows a <see cref="Window"/> in the game.</summary>
internal sealed class WindowView : IDisposable
{
    private readonly Window _window;
    private readonly IGamePicture _picture;
    private SKSize _size;
    private (float Scale, int MaxHeight)? _drawnFor;

    public WindowView(Window window, IGameCanvas canvas) => (_window, _picture) = (window, canvas.AddPicture());

    public SKRect Bounds { get; private set; }

    public bool Contains(SKPoint point) => Bounds.Contains(point);

    public void Click(SKPoint point) => _window.Click(point.X - Bounds.Left, point.Y - Bounds.Top);

    public void Type(char key) => _window.Type(key);

    public void Scroll(SKPoint point, float pixels) => _window.Scroll(point.X - Bounds.Left, point.Y - Bounds.Top, pixels);

    /// <param name="cornerFor">Gets the size and gives the top left corner.</param>
    public void Draw(SKPoint mouse, float scale, int maxHeight, Func<SKSize, SKPoint> cornerFor)
    {
        _window.Update();
        _window.Hover(mouse.X - Bounds.Left, mouse.Y - Bounds.Top);
        if (_window.Changed || _drawnFor != (scale, maxHeight))
        {
            _drawnFor = (scale, maxHeight);
            using SKBitmap image = _window.Render(scale, maxHeight);
            _picture.SetImage(image);
            _size = new SKSize(image.Width, image.Height);
        }
        SKPointI corner = SKPointI.Round(cornerFor(_size));
        Bounds = SKRect.Create(corner, _size);
        _picture.ShowAt(corner);
    }

    public void Dispose() => _picture.Dispose();
}

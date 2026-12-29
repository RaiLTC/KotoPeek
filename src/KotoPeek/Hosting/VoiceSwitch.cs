using KotoPeek.Settings;
using KotoPeek.UI;
using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>The button next to the game's text that switches between the male and the female voice.</summary>
internal sealed class VoiceSwitch : IDisposable
{
    private const float Margin = 10;

    private readonly ModSettings _settings;
    private readonly GameAdapter _game;
    private readonly IGamePicture _picture;
    private (bool, string, bool, bool, bool, float)? _drawnFor;
    private SKRect _bounds;
    private bool _isVisible;

    public VoiceSwitch(ModSettings settings, GameAdapter game)
    {
        (_settings, _game) = (settings, game);
        _picture = game.Canvas.AddPicture();
    }

    public bool Contains(SKPoint point) => _isVisible && _bounds.Contains(point);

    public void Click()
    {
        _settings.VoiceIsMale = !_settings.VoiceIsMale;
        _settings.Save();
    }

    public void Hide()
    {
        _picture.Hide();
        _isVisible = false;
    }

    /// <param name="dialogue">The button is above the left end of this box. Without one, it is in the corner of the screen.</param>
    public void Draw(SKPoint mouse, SKRect? dialogue)
    {
        SKSizeI screen = _game.Screen.Size;
        float scale = screen.Height / 1080f, size = MathF.Ceiling(VoiceButton.Size * scale);
        SKPointI corner = SKPointI.Round(CornerFor(dialogue, screen, size, Margin * scale));
        _bounds = SKRect.Create(corner, new SKSize(size, size));

        bool isHovered = _bounds.Contains(mouse);
        var wanted = (_settings.VoiceIsMale, _settings.Theme, _settings.Dark, _settings.SeeThrough, isHovered, scale);
        if (_drawnFor != wanted)
        {
            _drawnFor = wanted;
            using SKBitmap image = VoiceButton.Render(_settings, isHovered, scale);
            _picture.SetImage(image);
        }
        _picture.ShowAt(corner);
        _isVisible = true;
    }

    public void Dispose() => _picture.Dispose();

    private static SKPoint CornerFor(SKRect? dialogue, SKSizeI screen, float size, float margin)
    {
        if (dialogue is not { } box) return new SKPoint(margin * 2, screen.Height - size - margin * 2);
        return new SKPoint(
            Math.Max(margin, Math.Min(box.Left + size, screen.Width - size - margin)),
            Math.Max(margin, box.Top - size - margin));
    }
}

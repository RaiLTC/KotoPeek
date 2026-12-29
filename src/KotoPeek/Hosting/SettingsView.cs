using KotoPeek.UI;
using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>Shows the settings in the middle of the screen, over a darker game.</summary>
internal sealed class SettingsView : IDisposable
{
    private const int Margin = 48;
    private static readonly SKColor Shade = SKColors.Black.WithAlpha(115);

    private readonly GameAdapter _game;
    private readonly SettingsWindow _window;
    private readonly WindowView _view;
    private bool _isClosing;

    public SettingsView(SettingsWindow window, GameAdapter game)
    {
        (_game, _window) = (game, window);
        _view = new WindowView(window, game.Canvas);
    }

    /// <summary>
    /// Whether it should be disposed now. That waits for the end of the frame, because its own button may have been
    /// clicked.
    /// </summary>
    public bool IsClosed { get; private set; }

    public void Close() => _isClosing = true;

    public void Update(SKPoint mouse, InputTracker input, float wheel, float scale)
    {
        if (_window.IsPickingKey)
        {
            string? key = _game.Input.FindPressedKey();
            if (key != null || input.JustPressed(InputKey.Escape)) _window.PickKey(key);
        }
        else if (input.JustPressed(InputKey.Escape))
        {
            Close();
        }
        if (input.JustPressed(InputKey.LeftButton) && _view.Contains(mouse)) _view.Click(mouse);

        foreach (char key in _game.Input.GetTyped()) _view.Type(key);
        if (wheel != 0) _view.Scroll(mouse, wheel);
        if (_isClosing)
        {
            IsClosed = true;
            return;
        }

        SKSizeI screen = _game.Screen.Size;
        _game.Canvas.FillBox(new SKRect(0, 0, screen.Width, screen.Height), Shade);
        _view.Draw(mouse, scale, screen.Height - Margin, size => new SKPoint(
            (screen.Width - size.Width) / 2,
            (screen.Height - size.Height) / 2));
    }

    public void Dispose() => _view.Dispose();
}

using KotoPeek.Settings;
using KotoPeek.UI;
using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>A short note in the corner, such as that VOICEVOX isn't open.</summary>
internal sealed class ProblemNote : IDisposable
{
    private const float SecondsShown = 3;
    private const float Margin = 24;

    private readonly GameAdapter _game;
    private readonly ModSettings _settings;
    private readonly Fonts _fonts;
    private volatile string? _next;
    private WindowView? _view;
    private float _shown;

    public ProblemNote(GameAdapter game, ModSettings settings, Fonts fonts) => (_game, _settings, _fonts) = (game, settings, fonts);

    /// <summary>Can be called on any thread.</summary>
    public void Show(string problem) => _next = problem;

    public void Update(SKPoint mouse, float seconds)
    {
        if (_next is { } problem)
        {
            Dispose();
            _view = new WindowView(new NoteWindow(_settings, _fonts, problem), _game.Canvas);
            (_next, _shown) = (null, 0);
        }
        if (_view == null) return;

        SKSizeI screen = _game.Screen.Size;
        _view.Draw(mouse, screen.Height / 1080f, screen.Height, size => new SKPoint(screen.Width - size.Width - Margin, Margin));
        _shown += seconds;
        if (_shown >= SecondsShown) Dispose();
    }

    public void Dispose()
    {
        _view?.Dispose();
        _view = null;
    }
}

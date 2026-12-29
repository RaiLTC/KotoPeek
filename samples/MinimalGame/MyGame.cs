using KotoPeek.Hosting;
using KotoPeek.Voice;
using SkiaSharp;

namespace MinimalGame;

/// <summary>Everything a game has to add. In a real one, each of these talks to the game's engine.</summary>
public sealed class MyGame : GameAdapter, IGameScreen, IGameCanvas, IGameSound
{
    private readonly MyText _text;
    private readonly List<MyPicture> _pictures = new();
    private readonly List<(SKRect Bounds, SKColor Color)> _boxes = new();

    public MyGame(string text) => _text = new MyText(text, new SKPoint(120, 200));

    public MyPlayer Player { get; } = new();

    public override IGameScreen Screen => this;
    public override IGameCanvas Canvas => this;
    public override IGameInput Input => Player;
    public override IGameSound Sound => this;

    public SKSizeI Size => new(1280, 1080);

    public IReadOnlyList<IGameText> Texts => new[] { _text };

    public bool IsPaused { get; private set; }

    public IEnumerable<SKRect> Boxes => _boxes.Select(box => box.Bounds);

    public bool ShowsWindow => _pictures.Any(picture => picture.IsWindow);

    public bool IsPlaying => false;

    public void StartFrame() => _boxes.Clear();

    public SKPoint CenterOf(string word)
    {
        SKRect bounds = _text.GetCharacters().ElementAt(_text.Text.IndexOf(word, StringComparison.Ordinal)).Bounds;
        return new SKPoint(bounds.MidX, bounds.MidY);
    }

    public override void SetPaused(bool isPaused) => IsPaused = isPaused;

    public override string ReadClipboard() => "";

    public void ColorWords(Func<string, Func<int, SKColor?>?> colorsOf) => _text.Colors = colorsOf(_text.Text);

    public void ResetColors() => _text.Colors = null;

    public IGamePicture AddPicture()
    {
        var picture = new MyPicture();
        _pictures.Add(picture);
        return picture;
    }

    public void FillBox(SKRect bounds, SKColor color) => _boxes.Add((bounds, color));

    public void Play(Sound sound, float volume) { }

    public void Stop() { }

    public void SavePicture(string path)
    {
        using var screen = new SKBitmap(Size.Width, Size.Height);
        using var canvas = new SKCanvas(screen);
        canvas.Clear(SKColor.Parse("#16324a"));
        _text.Draw(canvas);
        foreach (var (bounds, color) in _boxes)
        {
            using var paint = new SKPaint { Color = color };
            canvas.DrawRect(bounds, paint);
        }
        _pictures.ForEach(picture => picture.Draw(canvas));
        using SKData png = SKImage.FromBitmap(screen).Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, png.ToArray());
    }
}

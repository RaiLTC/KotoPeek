using System.Text;
using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Measures and draws text, with another font for characters the main one doesn't have.</summary>
public sealed class Fonts
{
    private const string FontFile = "NotoSansJP-Regular.ttf"; // inside the dll

    private readonly SKTypeface _main;
    private readonly Dictionary<int, SKTypeface> _others = new();
    private readonly SKPaint _paint = new() { IsAntialias = true, SubpixelText = true };

    public Fonts()
    {
        using Stream? file = typeof(Fonts).Assembly.GetManifestResourceStream(FontFile);
        _main = SKTypeface.FromStream(file) ?? throw new InvalidOperationException($"{FontFile} is missing");
    }

    public float Measure(string text, float size, bool bold = false) =>
        RunsOf(text).Sum(run => Prepare(run.Font, size, bold).MeasureText(run.Text));

    /// <param name="top">The top of a line that is 1.5 times as high as the text.</param>
    public void Draw(SKCanvas canvas, string text, float x, float top, float size, SKColor color, bool bold = false)
    {
        SKFontMetrics metrics = Prepare(_main, size, bold).FontMetrics;
        float baseline = top + (size * 1.5f - (metrics.Descent - metrics.Ascent)) / 2 - metrics.Ascent;
        foreach ((string run, SKTypeface font) in RunsOf(text))
        {
            Prepare(font, size, bold).Color = color;
            canvas.DrawText(run, x, baseline, _paint);
            x += _paint.MeasureText(run);
        }
    }

    private SKPaint Prepare(SKTypeface font, float size, bool bold)
    {
        _paint.Typeface = font;
        _paint.TextSize = size;
        _paint.FakeBoldText = bold;
        return _paint;
    }

    private IEnumerable<(string Text, SKTypeface Font)> RunsOf(string text)
    {
        var run = new StringBuilder();
        SKTypeface font = _main;
        foreach (Rune character in text.EnumerateRunes())
        {
            SKTypeface needed = FontFor(character.Value);
            if (needed != font && run.Length > 0)
            {
                yield return (run.ToString(), font);
                run.Clear();
            }
            font = needed;
            run.Append(character.ToString());
        }
        if (run.Length > 0) yield return (run.ToString(), font);
    }

    private SKTypeface FontFor(int character)
    {
        if (_others.TryGetValue(character, out SKTypeface? font)) return font;
        return _others[character] = _main.ContainsGlyph(character) ? _main : SKFontManager.Default.MatchCharacter(character) ?? _main;
    }
}

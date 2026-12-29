using KotoPeek.Hosting;
using KotoPeek.UI;
using SkiaSharp;

namespace MinimalGame;

public sealed class MyText : IGameText
{
    private const float FontSize = 40;

    private readonly Fonts _fonts = new();
    private readonly SKPoint _corner;

    public MyText(string text, SKPoint corner) => (Text, _corner) = (text, corner);

    public string Text { get; }
    public bool IsCurrent => true;
    public SKColor Color => SKColors.White;
    public string Speaker => "";
    public SKRect? DialogueBox => null;
    public Func<int, SKColor?>? Colors { get; set; }

    public IEnumerable<CharacterPlace> GetCharacters()
    {
        float x = _corner.X;
        for (int i = 0; i < Text.Length; i++)
        {
            float width = _fonts.Measure(Text[i].ToString(), FontSize);
            yield return new CharacterPlace(i, SKRect.Create(x, _corner.Y, width, FontSize * 1.5f));
            x += width;
        }
    }

    public void Draw(SKCanvas canvas)
    {
        foreach (CharacterPlace place in GetCharacters())
        {
            SKColor color = Colors?.Invoke(place.Index) ?? Color;
            _fonts.Draw(canvas, Text[place.Index].ToString(), place.Bounds.Left, place.Bounds.Top, FontSize, color);
        }
    }
}

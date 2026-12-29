using SkiaSharp;

namespace KotoPeek.Hosting;

internal static class GameTextExtensions
{
    /// <summary>The character at a place in the front text, also when the mouse is on its furigana.</summary>
    public static TextPlace? Find(this IGameScreen screen, SKPoint mouse)
    {
        IReadOnlyList<IGameText> texts = screen.Texts;
        for (int i = texts.Count - 1; i >= 0; i--)
        {
            foreach (CharacterPlace character in texts[i].GetCharacters())
            {
                SKRect area = character.Bounds;
                area.Inflate(1, 0);
                area.Top -= character.SpaceAbove;
                if (area.Contains(mouse)) return new TextPlace(texts[i], character.Index, character.Bounds);
            }
        }
        return null;
    }

    /// <summary>Some characters of a text as one box for each line.</summary>
    public static List<SKRect> LinesOf(this IGameText text, Func<int, bool> belongs)
    {
        var lines = new List<SKRect>();
        foreach (CharacterPlace character in text.GetCharacters())
        {
            if (!belongs(character.Index)) continue;
            if (lines.Count > 0 && IsSameLine(lines[^1], character.Bounds)) lines[^1] = SKRect.Union(lines[^1], character.Bounds);
            else lines.Add(character.Bounds);
        }
        return lines;
    }

    private static bool IsSameLine(SKRect line, SKRect next) =>
        next.Left >= line.Left && Math.Abs(next.MidY - line.MidY) < Math.Max(next.Height, line.Height) / 2;
}

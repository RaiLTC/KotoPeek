using SkiaSharp;
using TMPro;
using UnityEngine;

namespace KotoPeek.Unity;

/// <summary>Colors words in texts of TextMesh Pro, by changing the corners of the drawn characters.</summary>
internal sealed class TmpWordColors
{
    private const int CornersPerCharacter = 4;
    private const float DarkestInk = 0.4f; // the colors are for light text on dark boxes, so dark text stays as it is
    private const int MostTint = 16; // more than this isn't gray
    private const int MostRemembered = 200;

    /// <summary>The color that each character got, by its position in what the game draws.</summary>
    private readonly Dictionary<TMP_Text, Dictionary<int, Color32>> _colored = new();

    public void Draw(IEnumerable<TmpText> texts, Func<string, Func<int, SKColor?>?> colorsOf)
    {
        if (_colored.Count > MostRemembered)
            foreach (TMP_Text gone in _colored.Keys.Where(text => !text).ToArray()) _colored.Remove(gone);

        foreach (TmpText text in texts)
        {
            if (!text.IsCurrent || text.Source.color.grayscale < DarkestInk || colorsOf(text.Text) is not { } colorOf) continue;
            if (HasOutdatedColor(text, colorOf)) Reset(text.Source);
            Color(text, colorOf);
        }
    }

    /// <summary>Gives all texts the game's own colors again.</summary>
    public void Clear()
    {
        foreach (TMP_Text text in _colored.Keys)
            if (text) text.ForceMeshUpdate();
        _colored.Clear();
    }

    /// <summary>Whether a word is mastered now. It gets the game's own color back, which only the game knows.</summary>
    private bool HasOutdatedColor(TmpText text, Func<int, SKColor?> colorOf)
    {
        if (!_colored.TryGetValue(text.Source, out var given)) return false;
        for (int i = 0; i < text.Places.Count; i++)
        {
            int place = text.Places[i];
            if (!given.TryGetValue(place, out Color32 old) || colorOf(i) != null) continue;
            if (ColorAt(text.Source, place) is { } now && IsSame(now, old)) return true;
        }
        return false;
    }

    private void Reset(TMP_Text source)
    {
        source.ForceMeshUpdate();
        _colored.Remove(source);
    }

    private void Color(TmpText text, Func<int, SKColor?> colorOf)
    {
        bool hasChanged = false;
        for (int i = 0; i < text.Places.Count; i++)
        {
            int place = text.Places[i];
            if (colorOf(i) is not { } wanted || ColorAt(text.Source, place) is not { } now) continue;
            TMP_CharacterInfo character = text.Source.textInfo.characterInfo[place];
            Color32 color = AsBrightAs(character.color, wanted);
            if (IsSame(now, color)) continue;

            SetColor(text.Source, character, color);
            if (!_colored.TryGetValue(text.Source, out var given)) _colored[text.Source] = given = new Dictionary<int, Color32>();
            given[place] = color;
            hasChanged = true;
        }
        if (hasChanged) text.Source.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }

    private static void SetColor(TMP_Text source, TMP_CharacterInfo character, Color32 color)
    {
        Color32[] corners = source.textInfo.meshInfo[character.materialReferenceIndex].colors32;
        for (int i = character.vertexIndex; i < character.vertexIndex + CornersPerCharacter; i++)
            corners[i] = new Color32(color.r, color.g, color.b, corners[i].a); // the game may be fading it in
    }

    /// <summary>Games write some lines in gray, such as muttered ones. Their words get darker by as much.</summary>
    private static Color32 AsBrightAs(Color32 game, SKColor color)
    {
        int brightest = Math.Max(game.r, Math.Max(game.g, game.b)), darkest = Math.Min(game.r, Math.Min(game.g, game.b));
        if (brightest - darkest > MostTint) brightest = byte.MaxValue; // the game's own color for a name or the like
        return new Color32(Dim(color.Red), Dim(color.Green), Dim(color.Blue), byte.MaxValue);

        byte Dim(byte part) => (byte)(part * brightest / byte.MaxValue);
    }

    private static bool IsSame(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

    /// <summary>Null for characters that aren't drawn.</summary>
    private static Color32? ColorAt(TMP_Text text, int place)
    {
        TMP_TextInfo info = text.textInfo;
        if (place >= info.characterCount) return null;
        TMP_CharacterInfo character = info.characterInfo[place];
        if (!character.isVisible) return null;
        Color32[] colors = info.meshInfo[character.materialReferenceIndex].colors32;
        return colors != null && character.vertexIndex + CornersPerCharacter <= colors.Length ? colors[character.vertexIndex] : null;
    }
}

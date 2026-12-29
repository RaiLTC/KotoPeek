using System.Text;
using KotoPeek.Hosting;
using KotoPeek.Services;
using SkiaSharp;
using TMPro;
using UnityEngine;

namespace KotoPeek.Unity;

/// <summary>One text of TextMesh Pro. Furigana that the game writes into the text itself are left out.</summary>
public sealed class TmpText : IGameText
{
    // Furigana are small, and raised above the line
    private const float LargestFurigana = 0.62f;
    private const float SmallestRise = 0.05f;
    private const float FuriganaHeight = 0.3f;

    private readonly Func<TMP_Text, string> _speakerOf;
    private readonly Func<TMP_Text, RectTransform?> _dialogueBoxOf;
    private readonly int _count;

    private TmpText(
        TMP_Text source,
        string text,
        int[] places,
        int count,
        Func<TMP_Text, string> speakerOf,
        Func<TMP_Text, RectTransform?> dialogueBoxOf)
    {
        Source = source;
        Text = text;
        Places = places;
        _count = count;
        _speakerOf = speakerOf;
        _dialogueBoxOf = dialogueBoxOf;
    }

    public TMP_Text Source { get; }

    public string Text { get; }

    /// <summary>The position of each character in what the game draws, where furigana count too.</summary>
    public IReadOnlyList<int> Places { get; }

    public SKColor Color
    {
        get
        {
            Color32 color = Source ? Source.color : UnityEngine.Color.white;
            return new SKColor(color.r, color.g, color.b, color.a);
        }
    }

    public string Speaker => Source ? _speakerOf(Source) : "";

    public SKRect? DialogueBox => Source && _dialogueBoxOf(Source) is { } box ? BoundsOf(box) : null;

    public bool IsCurrent
    {
        get
        {
            if (!Source || Source.textInfo is not { } info || info.characterCount != _count) return false;
            for (int i = 0; i < Places.Count; i++)
                if (info.characterInfo[Places[i]].character != Text[i]) return false;
            return true;
        }
    }

    /// <summary>Null for texts that aren't Japanese.</summary>
    public static TmpText? Read(TMP_Text source, Func<TMP_Text, string> speakerOf, Func<TMP_Text, RectTransform?> dialogueBoxOf)
    {
        TMP_TextInfo info = source.textInfo;
        if (info?.characterInfo == null) return null;
        int count = Math.Min(info.characterCount, info.characterInfo.Length);
        float normalSize = 0;
        for (int i = 0; i < count; i++) normalSize = Math.Max(normalSize, info.characterInfo[i].pointSize);

        var text = new StringBuilder();
        var places = new List<int>();
        for (int i = 0; i < count; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];
            if (character.character == '\0' || IsFurigana(info, character, normalSize)) continue;
            text.Append(character.character);
            places.Add(i);
        }
        string found = text.ToString();
        if (!ParsedTexts.IsJapanese(found)) return null;
        return new TmpText(source, found, places.ToArray(), info.characterCount, speakerOf, dialogueBoxOf);
    }

    public IEnumerable<CharacterPlace> GetCharacters()
    {
        if (!Source) yield break;
        TMP_TextInfo info = Source.textInfo;
        Camera? camera = CameraOf(Source);
        Transform transform = Source.transform;
        bool hasFurigana = Places.Count < _count;
        for (int i = 0; i < Places.Count; i++)
        {
            int place = Places[i];
            if (place >= info.characterCount || place >= Source.maxVisibleCharacters) continue;
            TMP_CharacterInfo character = info.characterInfo[place];
            if (!character.isVisible) continue;
            Vector3 bottomLeft = transform.TransformPoint(new Vector3(character.origin, character.descender));
            Vector3 topRight = transform.TransformPoint(new Vector3(character.xAdvance, character.ascender));
            SKRect bounds = ToScreen(camera, bottomLeft, topRight);
            yield return new CharacterPlace(i, bounds, hasFurigana ? bounds.Height * FuriganaHeight : 0);
        }
    }

    private static bool IsFurigana(TMP_TextInfo info, TMP_CharacterInfo character, float normalSize)
    {
        float line = info.lineInfo[character.lineNumber].baseline;
        return character.pointSize <= normalSize * LargestFurigana && character.baseLine > line + normalSize * SmallestRise;
    }

    private SKRect BoundsOf(RectTransform box)
    {
        var corners = new Vector3[4]; // clockwise from the bottom left
        box.GetWorldCorners(corners);
        return ToScreen(CameraOf(Source), corners[0], corners[2]);
    }

    /// <summary>Unity counts from the bottom of the screen, KotoPeek from the top.</summary>
    private static SKRect ToScreen(Camera? camera, Vector3 corner, Vector3 opposite)
    {
        Vector2 a = RectTransformUtility.WorldToScreenPoint(camera, corner);
        Vector2 b = RectTransformUtility.WorldToScreenPoint(camera, opposite);
        return new SKRect(Math.Min(a.x, b.x), Screen.height - Math.Max(a.y, b.y), Math.Max(a.x, b.x), Screen.height - Math.Min(a.y, b.y));
    }

    private static Camera? CameraOf(TMP_Text text)
    {
        if (!text.canvas) return Camera.main;
        Canvas root = text.canvas.rootCanvas;
        if (root.renderMode == RenderMode.ScreenSpaceOverlay) return null;
        if (root.worldCamera) return root.worldCamera;
        return root.renderMode == RenderMode.ScreenSpaceCamera ? null : Camera.main;
    }
}

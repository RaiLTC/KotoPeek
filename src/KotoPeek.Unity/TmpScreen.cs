using KotoPeek.Hosting;
using SkiaSharp;
using TMPro;
using UnityEngine;

namespace KotoPeek.Unity;

/// <summary>Finds the Japanese texts of games that use TextMesh Pro.</summary>
public sealed class TmpScreen : IGameScreen
{
    private const float LookAgainAfter = 0.1f; // seconds
    private const float Invisible = 0.05f;

    private readonly Func<TMP_Text, string> _speakerOf;
    private readonly Func<TMP_Text, RectTransform?> _dialogueBoxOf;
    private readonly TmpWordColors _colors = new();
    private List<TmpText> _texts = new();
    private float _nextLook;

    public TmpScreen(Func<TMP_Text, string> speakerOf, Func<TMP_Text, RectTransform?> dialogueBoxOf) =>
        (_speakerOf, _dialogueBoxOf) = (speakerOf, dialogueBoxOf);

    public SKSizeI Size => new(Screen.width, Screen.height);

    public IReadOnlyList<IGameText> Texts
    {
        get
        {
            if (Time.unscaledTime >= _nextLook) Look();
            return _texts;
        }
    }

    /// <summary>The texts as the game knows them, without those that are gone.</summary>
    public IEnumerable<TMP_Text> Sources => _texts.Select(text => text.Source).Where(source => source);

    public void ColorWords(Func<string, Func<int, SKColor?>?> colorsOf)
    {
        if (Texts.Count > 0) _colors.Draw(_texts, colorsOf);
    }

    public void ResetColors() => _colors.Clear();

    private void Look()
    {
        _nextLook = Time.unscaledTime + LookAgainAfter;
        _texts = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None)
            .Where(IsVisible)
            .OrderBy(text => text.canvas ? text.canvas.rootCanvas.sortingOrder : int.MinValue)
            .ThenBy(text => text.canvas ? text.canvas.sortingOrder : 0)
            .ThenBy(text => text.depth)
            .Select(text => TmpText.Read(text, _speakerOf, _dialogueBoxOf))
            .OfType<TmpText>()
            .ToList();
    }

    private static bool IsVisible(TMP_Text text)
    {
        if (!text.isActiveAndEnabled || string.IsNullOrEmpty(text.text)) return false;
        if (text is not TextMeshProUGUI flat)
            return text.color.a > Invisible && text.TryGetComponent(out Renderer mesh) && mesh.isVisible;

        CanvasRenderer renderer = flat.canvasRenderer;
        if (!flat.canvas || !flat.canvas.enabled || renderer.cull) return false;
        return text.color.a * renderer.GetInheritedAlpha() * renderer.GetAlpha() > Invisible;
    }
}

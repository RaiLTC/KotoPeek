using KotoPeek.Hosting;
using SkiaSharp;
using UnityEngine;
using UnityEngine.UI;

namespace KotoPeek.Unity;

/// <summary>Draws pictures and boxes over everything in the game.</summary>
public sealed class UnityCanvas : IGameCanvas
{
    private readonly RectTransform _root;
    private readonly List<RawImage> _boxes = new();
    private int _boxesUsed;

    public UnityCanvas(GameObject parent)
    {
        var canvas = parent.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        _root = (RectTransform)canvas.transform;
    }

    public IGamePicture AddPicture() => new UnityPicture(AddImage("Picture"));

    public void FillBox(SKRect bounds, SKColor color)
    {
        if (_boxesUsed == _boxes.Count)
        {
            _boxes.Add(AddImage("Box"));
            _boxes[^1].transform.SetAsFirstSibling();
        }
        RawImage box = _boxes[_boxesUsed++];
        box.color = new Color32(color.Red, color.Green, color.Blue, color.Alpha);
        Place(box, bounds);
        box.enabled = true;
    }

    /// <summary>Removes the boxes of the last frame.</summary>
    public void StartFrame()
    {
        foreach (RawImage box in _boxes) box.enabled = false;
        _boxesUsed = 0;
    }

    /// <param name="bounds">In pixels from the top left of the screen.</param>
    internal static void Place(RawImage image, SKRect bounds)
    {
        image.rectTransform.anchoredPosition = new Vector2(bounds.Left, -bounds.Top);
        image.rectTransform.sizeDelta = new Vector2(bounds.Width, bounds.Height);
    }

    private RawImage AddImage(string name)
    {
        var parent = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
        parent.transform.SetParent(_root, false);
        var image = parent.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.enabled = false;
        var topLeft = new Vector2(0, 1);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = topLeft;
        return image;
    }
}

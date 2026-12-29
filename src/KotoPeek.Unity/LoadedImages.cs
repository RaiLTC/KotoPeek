using KotoPeek.UI;
using SkiaSharp;
using UnityEngine;

namespace KotoPeek.Unity;

/// <summary>Copies images out of the running game, so none of them have to come with the mod.</summary>
public sealed class LoadedImages : IGameImages, IDisposable
{
    private const float SearchAgainAfter = 5; // seconds, games load more images with other places

    private readonly Dictionary<string, SKBitmap?> _images = new();
    private readonly Action<string> _log;
    private float _nextSearch;

    public LoadedImages(Action<string> log) => _log = log;

    public SKBitmap? Find(string name)
    {
        if (_images.TryGetValue(name, out SKBitmap? image) && image != null) return image;
        bool isNew = _images.TryAdd(name, null);
        if (!isNew && Time.unscaledTime < _nextSearch) return null;
        _nextSearch = Time.unscaledTime + SearchAgainAfter;
        Sprite? sprite = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == name && s.texture);
        if (!sprite) return null;
        try
        {
            return _images[name] = Copy(sprite!);
        }
        catch (Exception error) // an update of the game may have changed it
        {
            _log($"Can't use the game's {name}: {error.Message}");
            return null;
        }
    }

    public void Dispose()
    {
        foreach (SKBitmap? image in _images.Values) image?.Dispose();
        _images.Clear();
    }

    // Games keep their images where only the graphics card can read them
    private static SKBitmap Copy(Sprite sprite)
    {
        Texture2D atlas = sprite.texture;
        Rect place = sprite.textureRect;
        int width = (int)place.width, height = (int)place.height;
        RenderTexture before = RenderTexture.active;
        RenderTexture target = RenderTexture.GetTemporary(
            atlas.width,
            atlas.height,
            0,
            RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.sRGB);
        var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(atlas, target);
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(place.x, place.y, width, height), 0, 0);
            return ToBitmap(copy.GetPixels32(), width, height);
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(copy);
        }
    }

    private static SKBitmap ToBitmap(Color32[] pixels, int width, int height)
    {
        var colors = new SKColor[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 pixel = pixels[(height - 1 - i / width) * width + i % width]; // Unity's images start at the bottom
            colors[i] = new SKColor(pixel.r, pixel.g, pixel.b, pixel.a);
        }
        return new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul)) { Pixels = colors };
    }
}

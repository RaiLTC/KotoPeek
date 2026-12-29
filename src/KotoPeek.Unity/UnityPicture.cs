using KotoPeek.Hosting;
using SkiaSharp;
using UnityEngine;
using UnityEngine.UI;

namespace KotoPeek.Unity;

/// <summary>Shows a picture as a texture of the game.</summary>
internal sealed class UnityPicture : IGamePicture
{
    private readonly RawImage _image;
    private Texture2D? _texture;

    public UnityPicture(RawImage image)
    {
        _image = image;
        _image.uvRect = new Rect(0, 1, 1, -1); // pictures start at the top, Unity's textures at the bottom
    }

    public void SetImage(SKBitmap image)
    {
        Texture2D texture = PrepareTexture(image.Width, image.Height);
        // Unity mixes colors with their see-through part itself
        using var plain = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using (SKPixmap pixels = image.PeekPixels()) pixels.ReadPixels(plain.Info, plain.GetPixels(), plain.RowBytes, 0, 0);
        texture.LoadRawTextureData(plain.GetPixels(), plain.ByteCount);
        texture.Apply(false);
        _image.texture = texture;
    }

    public void ShowAt(SKPointI corner)
    {
        if (!_texture) return;
        UnityCanvas.Place(_image, SKRect.Create(corner, new SKSize(_texture!.width, _texture.height)));
        _image.enabled = true;
    }

    public void Hide() => _image.enabled = false;

    public void Dispose()
    {
        if (_image) UnityEngine.Object.Destroy(_image.gameObject);
        if (_texture) UnityEngine.Object.Destroy(_texture);
    }

    private Texture2D PrepareTexture(int width, int height)
    {
        if (_texture && _texture!.width == width && _texture.height == height) return _texture;
        if (_texture) UnityEngine.Object.Destroy(_texture);
        return _texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
    }
}

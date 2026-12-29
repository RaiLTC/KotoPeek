using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Draws the frames of windows and buttons. Each game can have its own.</summary>
public abstract class Skin
{
    protected const float FrameWidth = 4;

    /// <param name="headHeight">Where the body starts, or 0 for a window without a head.</param>
    public abstract void DrawWindow(SKCanvas canvas, Theme theme, SKSize size, float headHeight);

    /// <summary>A small box, such as the voice button.</summary>
    /// <param name="isLight">Whether it is a bit brighter, because the mouse is on it.</param>
    public abstract void DrawBox(SKCanvas canvas, Theme theme, SKSize size, bool isLight);

    /// <summary>A pressed button. Returns false to have it drawn in the plain way.</summary>
    public virtual bool DrawPressedButton(SKCanvas canvas, SKRect bounds, ButtonLook look, bool isHovered) => false;

    /// <summary>The darker band behind the explanations, over a window that was already drawn.</summary>
    public virtual void DrawBand(SKCanvas canvas, SKRect bounds, SKColor color)
    {
        // SrcATop keeps it as see-through as the window under it
        using var paint = new SKPaint { Color = color, BlendMode = SKBlendMode.SrcATop };
        canvas.DrawRect(bounds, paint);
    }
}

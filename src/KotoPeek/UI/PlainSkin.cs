using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>KotoPeek's own look: round corners and one thin line around the window.</summary>
public sealed class PlainSkin : Skin
{
    private const float LineInset = 2;
    private const float WindowCorner = 8.8f;
    private const float BoxCorner = 6.4f;

    public override void DrawWindow(SKCanvas canvas, Theme theme, SKSize size, float headHeight)
    {
        SKRect inside = Inset(size, FrameWidth);
        Fill(canvas, Inset(size, LineInset), WindowCorner, theme.Line);
        Fill(canvas, inside, WindowCorner - 1, theme.Background);
        if (headHeight == 0) return;

        canvas.Save();
        canvas.ClipRect(new SKRect(inside.Left, inside.Top, inside.Right, headHeight));
        Fill(canvas, inside, WindowCorner - 1, theme.Head);
        canvas.Restore();
    }

    public override void DrawBox(SKCanvas canvas, Theme theme, SKSize size, bool isLight)
    {
        Fill(canvas, Inset(size, 0), BoxCorner, theme.Line);
        Fill(canvas, Inset(size, FrameWidth), BoxCorner / 2, isLight ? theme.Rule : theme.Background);
    }

    private static SKRect Inset(SKSize size, float by) => new(by, by, size.Width - by, size.Height - by);

    private static void Fill(SKCanvas canvas, SKRect bounds, float corner, SKColor color)
    {
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        canvas.DrawRoundRect(bounds, corner, corner, paint);
    }
}

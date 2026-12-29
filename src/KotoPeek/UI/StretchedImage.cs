using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Draws an image of the game so that its corners keep their size while the middle is stretched.</summary>
public static class StretchedImage
{
    /// <param name="columns">Where the parts begin and end in the image, from left to right.</param>
    /// <param name="x">Where the same parts begin and end on the canvas.</param>
    /// <param name="rows">Like <paramref name="columns"/>, from top to bottom.</param>
    /// <param name="y">Like <paramref name="x"/>, from top to bottom.</param>
    public static void Draw(SKCanvas canvas, SKBitmap image, float[] columns, float[] x, float[] rows, float[] y, SKPaint paint)
    {
        for (int row = 0; row + 1 < rows.Length; row++)
        {
            for (int column = 0; column + 1 < columns.Length; column++)
            {
                var from = new SKRect(columns[column], rows[row], columns[column + 1], rows[row + 1]);
                var to = new SKRect(x[column], y[row], x[column + 1], y[row + 1]);
                canvas.DrawBitmap(image, from, to, paint);
            }
        }
    }

    /// <summary>Paint that multiplies the colors of an image.</summary>
    /// <param name="opacity">More than 1 makes a see-through image solid.</param>
    public static SKPaint CreatePaint(float red, float green, float blue, float opacity = 1) => new()
    {
        FilterQuality = SKFilterQuality.Low,
        ColorFilter = SKColorFilter.CreateColorMatrix(new[]
        {
            red, 0, 0, 0, 0,
            0, green, 0, 0, 0,
            0, 0, blue, 0, 0,
            0, 0, 0, opacity, 0
        })
    };
}

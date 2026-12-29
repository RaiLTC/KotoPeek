using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>The colors and shape of all windows.</summary>
public sealed class Theme
{
    /// <summary>Draws the frames.</summary>
    public Skin Skin { get; init; } = new PlainSkin();

    public float ButtonRadius { get; init; } = 3;

    /// <summary>How much of bright text colors is left, so that they can be read on the background.</summary>
    public float InkLeft { get; init; } = 1;

    public SKColor Line { get; init; }

    /// <summary>The outermost edge, around the line.</summary>
    public SKColor Outside { get; init; }

    public SKColor Head { get; init; }
    public SKColor Background { get; init; }

    /// <summary>Boxes and bands inside the window.</summary>
    public SKColor Box { get; init; }

    public SKColor Text { get; init; }

    /// <summary>Less important text, and buttons that aren't pressed.</summary>
    public SKColor Muted { get; init; }

    public SKColor Title { get; init; }

    /// <summary>The thin lines between parts.</summary>
    public SKColor Rule { get; init; }

    /// <summary>A pressed button, its lower edge, and its text.</summary>
    public SKColor Button { get; init; }
    public SKColor ButtonLow { get; init; }
    public SKColor ButtonText { get; init; }

    /// <summary>A bright color, made darker as far as this theme needs it.</summary>
    public SKColor Ink(SKColor color) =>
        new((byte)(color.Red * InkLeft), (byte)(color.Green * InkLeft), (byte)(color.Blue * InkLeft));
}

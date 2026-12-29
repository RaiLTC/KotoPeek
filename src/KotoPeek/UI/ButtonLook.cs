using SkiaSharp;

namespace KotoPeek.UI;

/// <param name="Fill">The background, or null for none.</param>
/// <param name="Low">The darker edge at the bottom of a pressed button.</param>
/// <param name="IsAccent">Whether a pressed button has the theme's own color, and not one that means something.</param>
public sealed record ButtonLook(SKColor Text, SKColor Border, SKColor? Fill = null, SKColor? Low = null, bool IsAccent = false)
{
    public bool IsPressed => Fill != null && Low != null;
}

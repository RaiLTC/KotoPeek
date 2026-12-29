using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>A button in a row.</summary>
/// <param name="Dots">Colors to show after the text. The first one is behind the others.</param>
public sealed record RowButton(
    string Name,
    string Label,
    ButtonLook Look,
    Action OnClick,
    float Size = 13,
    IReadOnlyList<SKColor>? Dots = null);

using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Something to click on. The name tells which button it is after the page was laid out again.</summary>
public sealed record ClickArea(string Name, SKRect Bounds, Action OnClick);

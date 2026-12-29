using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>A character in one of the game's texts.</summary>
internal sealed record TextPlace(IGameText Text, int Index, SKRect Bounds);

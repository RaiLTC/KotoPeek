using SkiaSharp;

namespace KotoPeek.Hosting;

/// <param name="Index">Which character of the text it is.</param>
/// <param name="Bounds">Where it is on the screen.</param>
/// <param name="SpaceAbove">How far its furigana go above it, or 0 without any. Pointing at them counts too.</param>
public readonly record struct CharacterPlace(int Index, SKRect Bounds, float SpaceAbove = 0);

namespace KotoPeek.Services;

/// <summary>Where a word is in a text.</summary>
public sealed record Token(int Start, int End, Card Card);

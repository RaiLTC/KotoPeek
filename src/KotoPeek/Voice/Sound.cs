namespace KotoPeek.Voice;

/// <summary>Sound of 16 bits.</summary>
public sealed record Sound(byte[] Samples, int Rate, int Channels);

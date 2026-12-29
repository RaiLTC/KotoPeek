namespace KotoPeek.Lookup;

/// <param name="Score">How common it is, from 0 to 100.</param>
public readonly record struct KnownWord(string Spelling, string Reading, int Score, Kind Kind);

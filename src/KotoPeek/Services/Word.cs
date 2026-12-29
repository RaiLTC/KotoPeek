namespace KotoPeek.Services;

/// <param name="Frequency">Its place in the website's list of the most common words, or 0 when it isn't in there.</param>
public sealed record Word(
    string Spelling,
    string Reading,
    IReadOnlyList<string> Meanings,
    IReadOnlyList<bool[]> Pitches,
    int Frequency = 0);

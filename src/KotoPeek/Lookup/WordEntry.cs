namespace KotoPeek.Lookup;

/// <summary>An explanation. Furigana are written as {漢字|かんじ}.</summary>
/// <param name="Head">The leading spelling.</param>
/// <param name="Main">Whether it is stored under its leading reading.</param>
/// <param name="Words">The score of each spelling.</param>
public sealed record WordEntry(string Head, bool Main, Dictionary<string, int> Words, string Text, string Facts);

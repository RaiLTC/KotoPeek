namespace KotoPeek.Lookup;

public sealed record WordResult(DictionaryInfo Dictionary, IReadOnlyList<WordEntry> Entries, bool ByReading);

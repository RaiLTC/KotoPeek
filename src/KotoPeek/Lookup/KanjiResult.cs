namespace KotoPeek.Lookup;

public sealed record KanjiResult(DictionaryInfo Dictionary, IReadOnlyList<KanjiEntry> Characters);

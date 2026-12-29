namespace KotoPeek.Lookup;

public sealed record LookupResult(IReadOnlyList<WordResult> Words, IReadOnlyList<KanjiResult> Kanji);

namespace KotoPeek.Lookup;

/// <param name="Id">Stays the same in new versions.</param>
/// <param name="Label">The text on its button.</param>
public sealed record DictionaryInfo(string Id, bool IsKanji, string Name, string Label)
{
    public bool IsKotonohate => Name == Dictionaries.Kotonohate;
}

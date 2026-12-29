namespace KotoPeek.Lookup;

/// <param name="IndexUrl">Where to look for a new version, or null when the dictionary doesn't offer that.</param>
public sealed record InstalledDictionary(DictionaryInfo Info, string Revision, string ZipPath, string? IndexUrl);

namespace KotoPeek.UI;

/// <summary>A theme that can be picked in the settings.</summary>
/// <param name="WordColors">The sets of word colors that go with it.</param>
/// <param name="DefaultWordColors">The position of the set that is used until the user picks one.</param>
public sealed record ThemeChoice(
    string Name,
    Theme Light,
    Theme Dark,
    IReadOnlyList<WordColors> WordColors,
    int DefaultWordColors = 0);

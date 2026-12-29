namespace KotoPeek.Lookup;

/// <summary>How a word changes its ending, as marked in dictionaries for Yomitan.</summary>
[Flags]
public enum Kind : byte
{
    None = 0, Ichidan = 1, Godan = 2, Suru = 4, Kuru = 8, Zuru = 16, Adjective = 32
}

namespace KotoPeek.Voice;

/// <summary>Pitch accents: whether each mora of a word is high, and the particle after it.</summary>
public static class Pitch
{
    private const string SmallKana = "ぁぃぅぇぉゃゅょゎァィゥェォャュョヮ";

    /// <summary>しゃしん -> しゃ, し, ん</summary>
    public static List<string> MoraeOf(string reading)
    {
        var morae = new List<string>();
        foreach (char kana in reading)
        {
            if (morae.Count > 0 && SmallKana.Contains(kana)) morae[^1] += kana;
            else morae.Add(kana.ToString());
        }
        return morae;
    }

    /// <summary>From Jiten's number: the mora after which the pitch drops, 0 for no drop.</summary>
    public static bool[] FromDrop(string reading, int drop) =>
        Enumerable.Range(0, MoraeOf(reading).Count + 1).Select(i => i == 0 ? drop == 1 : drop == 0 || i < drop).ToArray();

    /// <summary>From JPDB's letters: L or H for each kana, and for the particle.</summary>
    public static bool[] FromLetters(string reading, string letters) =>
        letters.Where((_, i) => i == 0 || i >= reading.Length || !SmallKana.Contains(reading[i])).Select(letter => letter == 'H').ToArray();
}

namespace KotoPeek.Lookup;

/// <summary>Finds what a word looks like in a dictionary: 食べたくなかった -> 食べる.</summary>
public static class Deinflector
{
    private const int MostSteps = 7;

    /// <summary>What a form can be, while its endings are taken off one by one.</summary>
    [Flags]
    private enum Form
    {
        Ichidan = 1, Godan = 2, Suru = 4, Kuru = 8, Zuru = 16, Adjective = 32,
        Te = 64, Ta = 128, Masu = 256, End = 512, Stem = 1024
    }

    private sealed record Rule(string Ending, string Before, Form Is, Form Was);

    /// <param name="IsStem">Only the first part of a verb, such as 食べ. Often that is really another word.</param>
    public readonly record struct Result(string Word, Kind Kind, int Steps, bool IsStem);

    // The endings of godan verbs: dictionary form, then the sounds before ない, ます, ば and う, and the て form
    private static readonly string[] GodanRows =
    {
        "うわいえおって", "くかきけこいて", "ぐがぎげごいで", "すさしせそして", "つたちてとって", "ぬなにねのんで", "ぶばびべぼんで", "むまみめもんで", "るらりれろって"
    };

    private static readonly Dictionary<char, Rule[]> Rules = MakeRules().Distinct()
        .GroupBy(rule => rule.Ending.Length == 0 ? '\0' : rule.Ending[^1])
        .ToDictionary(g => g.Key, g => g.ToArray());

    private static IEnumerable<Rule> MakeRules()
    {
        // What can follow the た form's place, for た itself and its relatives
        IEnumerable<Rule> Past(string te, string dictionary, Form was)
        {
            string stem = te[..^1], t = te[^1] == 'で' ? "だ" : "た";
            yield return new(te, dictionary, Form.Te, was);
            yield return new(stem + t, dictionary, Form.Ta, was);
            yield return new(stem + t + "ら", dictionary, Form.End, was);
            yield return new(stem + t + "り", dictionary, Form.End, was);
        }
        // After the sound that comes before ない
        IEnumerable<Rule> Negative(string stem, string dictionary, Form was)
        {
            yield return new(stem + "ない", dictionary, Form.Adjective, was);
            foreach (string ending in new[] { "ず", "ぬ", "ん", "ざる", "なきゃ", "なくちゃ", "ねえ", "ねぇ", "ねば", "んで" })
                yield return new(stem + ending, dictionary, Form.End, was);
        }
        // After the sound that comes before ます
        IEnumerable<Rule> Polite(string stem, string dictionary, Form was)
        {
            yield return new(stem + "ます", dictionary, Form.Masu, was);
            foreach (string ending in new[] { "たい", "やすい", "にくい", "づらい" }) yield return new(stem + ending, dictionary, Form.Adjective, was);
            foreach (string ending in new[] { "ながら", "そう", "なさい", "つつ", "な" }) yield return new(stem + ending, dictionary, Form.End, was);
            yield return new(stem + "たがる", dictionary, Form.Godan, was);
            yield return new(stem + "すぎる", dictionary, Form.Ichidan, was);
            yield return new(stem + "過ぎる", dictionary, Form.Ichidan, was);
        }

        foreach (string row in GodanRows)
        {
            string u = row[..1], a = row[1..2], i = row[2..3], e = row[3..4], o = row[4..5], te = row[5..];
            var rules = Past(te, u, Form.Godan).Concat(Negative(a, u, Form.Godan)).Concat(Polite(i, u, Form.Godan));
            foreach (Rule rule in rules) yield return rule;
            yield return new(i, u, Form.Stem, Form.Godan);
            yield return new(e + "る", u, Form.Ichidan, Form.Godan);
            yield return new(a + "れる", u, Form.Ichidan, Form.Godan);
            yield return new(a + "せる", u, Form.Ichidan, Form.Godan);
            yield return new(e + "ば", u, Form.End, Form.Godan);
            yield return new(e, u, Form.End, Form.Godan);
            yield return new(o + "う", u, Form.End, Form.Godan);
        }
        foreach (string go in new[] { "行", "い", "ゆ", "逝" })
            foreach (Rule rule in Past(go + "って", go + "く", Form.Godan)) yield return rule;
        foreach (string polite in new[] { "ください", "なさい", "いらっしゃい", "おっしゃい", "ござい" })
        {
            yield return new(polite, polite[..^1] + "る", Form.End, Form.Godan);
            yield return new(polite + "ます", polite[..^1] + "る", Form.Masu, Form.Godan);
        }

        foreach (Rule rule in Past("て", "る", Form.Ichidan)) yield return rule;
        foreach (Rule rule in Negative("", "る", Form.Ichidan)) yield return rule;
        foreach (Rule rule in Polite("", "る", Form.Ichidan)) yield return rule;
        yield return new("", "る", Form.Stem, Form.Ichidan);
        foreach (string longer in new[] { "られる", "れる", "させる" }) yield return new(longer, "る", Form.Ichidan, Form.Ichidan);
        foreach (string end in new[] { "れば", "ろ", "よ", "よう" }) yield return new(end, "る", Form.End, Form.Ichidan);

        foreach (Rule rule in Past("して", "する", Form.Suru)) yield return rule;
        foreach (Rule rule in Negative("し", "する", Form.Suru)) yield return rule;
        foreach (Rule rule in Polite("し", "する", Form.Suru)) yield return rule;
        foreach (string longer in new[] { "される", "させる" }) yield return new(longer, "する", Form.Ichidan, Form.Suru);
        foreach (string end in new[] { "すれば", "しろ", "せよ", "しよう", "せず", "せぬ", "せん" }) yield return new(end, "する", Form.End, Form.Suru);

        foreach (var (ki, ko, ku) in new[] { ("き", "こ", "くる"), ("来", "来", "来る") })
        {
            foreach (Rule rule in Past(ki + "て", ku, Form.Kuru)) yield return rule;
            foreach (Rule rule in Negative(ko, ku, Form.Kuru)) yield return rule;
            foreach (Rule rule in Polite(ki, ku, Form.Kuru)) yield return rule;
            foreach (string longer in new[] { "られる", "れる", "させる" }) yield return new(ko + longer, ku, Form.Ichidan, Form.Kuru);
            foreach (string end in new[] { "い", "よう" }) yield return new(ko + end, ku, Form.End, Form.Kuru);
            yield return new(ku[..^1] + "れば", ku, Form.End, Form.Kuru);
        }

        yield return new("ました", "ます", Form.End, Form.Masu);
        yield return new("ません", "ます", Form.End, Form.Masu);
        yield return new("ませんでした", "ます", Form.End, Form.Masu);
        yield return new("ましょう", "ます", Form.End, Form.Masu);
        yield return new("ましたら", "ます", Form.End, Form.Masu);
        yield return new("まして", "ます", Form.End, Form.Masu);

        // 食べている, 食べてる, 食べちゃう, 食べとく belong together. 食べてくれる is two words.
        foreach (string t in new[] { "て", "で" })
        {
            yield return new(t + "いる", t, Form.Ichidan, Form.Te);
            yield return new(t + "る", t, Form.Ichidan, Form.Te);
            yield return new(t + "しまう", t, Form.Godan, Form.Te);
            yield return new(t + "おく", t, Form.Godan, Form.Te);
            yield return new(t + "は", t, Form.End, Form.Te);
            yield return new(t + "も", t, Form.End, Form.Te);
        }
        yield return new("ちゃう", "て", Form.Godan, Form.Te);
        yield return new("ちまう", "て", Form.Godan, Form.Te);
        yield return new("じゃう", "で", Form.Godan, Form.Te);
        yield return new("じまう", "で", Form.Godan, Form.Te);
        yield return new("とく", "て", Form.Godan, Form.Te);
        yield return new("どく", "で", Form.Godan, Form.Te);
        yield return new("ちゃ", "て", Form.End, Form.Te);
        yield return new("じゃ", "で", Form.End, Form.Te);

        yield return new("かった", "い", Form.Ta, Form.Adjective);
        yield return new("かったら", "い", Form.End, Form.Adjective);
        yield return new("かったり", "い", Form.End, Form.Adjective);
        yield return new("くない", "い", Form.Adjective, Form.Adjective);
        yield return new("くて", "い", Form.Te, Form.Adjective);
        yield return new("すぎる", "い", Form.Ichidan, Form.Adjective);
        foreach (string end in new[] { "く", "ければ", "きゃ", "さ", "そう", "かろう", "くも", "くは" })
            yield return new(end, "い", Form.End, Form.Adjective);
    }

    /// <summary>All forms that this could be made of. Whether they are real words is not checked.</summary>
    public static IEnumerable<Result> Find(string text)
    {
        var results = new HashSet<(string, Form)>();
        var open = new Queue<(string Word, Form Form, int Steps, bool Stem)>();
        open.Enqueue((text, 0, 0, false));
        while (open.Count > 0)
        {
            var (word, form, steps, stem) = open.Dequeue();
            if (steps == MostSteps) continue;
            foreach (Rule rule in RulesFor(word))
            {
                // Forms that nothing follows can only be at the very end
                bool isOtherForm = form != 0 && (rule.Is & form) == 0;
                bool leavesNothing = word.Length <= rule.Ending.Length && rule.Before.Length < 2;
                if (isOtherForm || leavesNothing || !word.EndsWith(rule.Ending, StringComparison.Ordinal)) continue;
                string before = word[..^rule.Ending.Length] + rule.Before;
                if (!results.Add((before, rule.Was))) continue;
                bool isStem = stem || rule.Is == Form.Stem;
                open.Enqueue((before, rule.Was, steps + 1, isStem));
                if (((int)rule.Was & 63) != 0) yield return new Result(before, (Kind)((int)rule.Was & 63), steps + 1, isStem);
            }
        }
    }

    private static IEnumerable<Rule> RulesFor(string word)
    {
        if (word.Length > 0 && Rules.TryGetValue(word[^1], out Rule[]? rules))
            foreach (Rule rule in rules) yield return rule;
        foreach (Rule rule in Rules['\0']) yield return rule;
    }
}

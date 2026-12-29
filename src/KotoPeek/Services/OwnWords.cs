using System.Collections.Concurrent;
using KotoPeek.Lookup;

namespace KotoPeek.Services;

/// <summary>Splits texts with the installed dictionaries, without a website. Everything stays on this computer.</summary>
public sealed class OwnWords : IWordService
{
    private const int LongestWord = 18;
    private const float Unknown = 17;
    private const float HalfName = 7;
    private const string Small = "ぁぃぅぇぉゃゅょゎァィゥェォャュョヮー";
    private const string Particles = "はがをにのへとでもやかねよなさわぞぜだて";

    // Words whose changes follow no rule
    private static readonly Dictionary<string, string> Changed = new()
    {
        ["でした"] = "です",
        ["でしたら"] = "です",
        ["だった"] = "だ",
        ["だったら"] = "だ",
        ["だったり"] = "だ",
        ["じゃなかった"] = "じゃない",
        ["じゃなくて"] = "じゃない",
        ["ではなかった"] = "ではない"
    };

    private readonly Func<WordList?> _list;
    private readonly ConcurrentDictionary<(string, string), OwnCard> _cards = new();

    /// <param name="list">Gets the words, or null while they are still being read.</param>
    public OwnWords(Func<WordList?> list) => _list = list;

    /// <summary>Empty, because there is no website.</summary>
    public string Name => "";
    public string Color => "#000000";
    public bool KnowsStates => false;
    public int MaxTexts => 8;
    public TimeSpan Interval => TimeSpan.Zero;

    public async Task<IReadOnlyList<Token[]>> ParseAsync(IReadOnlyList<string> texts)
    {
        WordList? list;
        while ((list = _list()) == null) await Task.Delay(200).ConfigureAwait(false);
        if (list.Count == 0) return texts.Select(_ => Array.Empty<Token>()).ToArray();
        return texts.Select(text => Split(text, list).ToArray()).ToArray();
    }

    private readonly record struct Step(float Cost, int From, KnownWord? Word);

    /// <summary>The cheapest way through the text, where common and long words cost less.</summary>
    public IEnumerable<Token> Split(string text, WordList list)
    {
        var best = new Step[text.Length + 1];
        for (int i = 1; i < best.Length; i++) best[i] = new Step(float.MaxValue, 0, null);
        for (int start = 0; start < text.Length; start++)
        {
            float before = best[start].Cost;
            if (!IsWordCharacter(text[start]))
            {
                Offer(start + 1, before, null);
                continue;
            }
            int end = start;
            while (end < text.Length && end - start < LongestWord && IsWordCharacter(text[end])) end++;
            // Unknown words are usually names. Katakana belongs together, everything else is taken one by one.
            int run = start + 1;
            if (IsKatakana(text[start])) while (run < text.Length && IsKatakana(text[run])) run++;
            Offer(run, before + Unknown + (run - start) * 0.5f, null);
            bool cutsBefore = IsSmall(text[start]) || start > 0 && IsKatakana(text[start]) && IsKatakana(text[start - 1]);
            for (int to = end; to > start; to--)
            {
                // Words don't begin with ゃ, and names such as デイヴ are not デ and イヴ
                if (to < text.Length && IsSmall(text[to])) continue;
                bool cutsAfter = to < text.Length && IsKatakana(text[to]) && IsKatakana(text[to - 1]);
                float cuts = (cutsBefore ? HalfName : 0) + (cutsAfter ? HalfName : 0);
                string surface = text[start..to];
                if (Match(surface, list) is var (word, cost)) Offer(to, before + cost + cuts, word);
            }

            void Offer(int to, float cost, KnownWord? word)
            {
                if (cost < best[to].Cost) best[to] = new Step(cost, start, word);
            }
        }

        var tokens = new List<Token>();
        for (int end = text.Length; end > 0; end = best[end].From)
        {
            Step step = best[end];
            string surface = text[step.From..end];
            if (step.Word is { } word) tokens.Add(new Token(step.From, end, CardOf(word.Spelling, word.Reading)));
            else if (surface.Length > 1 && surface.All(IsKatakana)) tokens.Add(new Token(step.From, end, CardOf(surface, surface)));
        }
        tokens.Reverse();
        return tokens;
    }

    private static (KnownWord Word, float Cost)? Match(string surface, WordList list)
    {
        (KnownWord Word, float Cost)? cheapest = null;
        void Offer(KnownWord word, float cost)
        {
            if (cheapest == null || cost < cheapest.Value.Cost) cheapest = (word, cost);
        }
        foreach (KnownWord word in list.Find(surface)) Offer(word, CostOf(surface, word, 0, false));
        if (Changed.TryGetValue(surface, out string? original))
            foreach (KnownWord word in list.Find(original)) Offer(word, CostOf(surface, word, 1, false));
        if (surface.Any(IsHiragana))
            foreach (Deinflector.Result form in Deinflector.Find(surface))
                foreach (KnownWord word in list.Find(form.Word))
                    if ((word.Kind & form.Kind) != 0) Offer(word, CostOf(surface, word, form.Steps, form.IsStem));
        return cheapest;
    }

    private static float CostOf(string surface, KnownWord word, int steps, bool stem)
    {
        float cost = 11 - word.Score / 14f + Math.Min(steps, 3) * 0.4f;
        bool kana = surface.All(IsHiragana);
        if (kana)
        {
            // Short pieces of kana are found everywhere by accident
            if (surface.Length == 1) cost = Particles.Contains(surface) ? 7 : 16;
            else if (surface.Length == 2) cost += word.Score < 55 ? 6 : 1.5f;
            else if (surface.Length == 3) cost += word.Score < 35 ? 5 : 0.5f;
            if (stem) cost += 5;
        }
        else if (stem) cost += 1.5f;
        return cost;
    }

    private OwnCard CardOf(string spelling, string reading) => _cards.GetOrAdd((spelling, reading), _ =>
    {
        string known = reading == "" ? spelling : reading;
        return new OwnCard(new Word(spelling, known, Array.Empty<string>(), Array.Empty<bool[]>()));
    });

    private static bool IsSmall(char c) => Small.Contains(c);
    private static bool IsHiragana(char c) => c is >= 'ぁ' and <= 'ゖ' or 'ー';
    private static bool IsKatakana(char c) => c is >= 'ァ' and <= 'ヺ' or 'ー' or 'ヽ' or 'ヾ';
    private static bool IsWordCharacter(char c) =>
        IsHiragana(c) || IsKatakana(c) || c is >= '\u3400' and <= '\u9fff' or '々' or '〆' or >= '0' and <= '9' or >= '０' and <= '９';

    private sealed class OwnCard : Card
    {
        private readonly Word _word;
        public OwnCard(Word word) => _word = word;
        public override Task<Word> LoadWordAsync() => Task.FromResult(_word);
    }
}

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KotoPeek.Services;

namespace KotoPeek.Lookup;

/// <summary>
/// Reads a Yomitan dictionary (format 3):
/// https://github.com/yomidevs/yomitan/blob/master/docs/making-yomitan-dictionaries.md
/// </summary>
public sealed class YomitanZip : IDisposable
{
    // Tags that start a new line
    private static readonly HashSet<string> Blocks = new()
    {
        "div", "p", "ol", "ul", "li", "table", "thead", "tbody", "tfoot", "tr", "details", "summary"
    };

    /// <summary>[2025-11-23], (November 2025), or 2025-11 without brackets.</summary>
    private static readonly Regex VersionDate = new(
        @"\s*([\[(（【][^\])）】]*\d{4}[^\])）】]*[\])）】]|\d{4}[-./]\d{1,2}([-./]\d{1,2})?)");

    private readonly ZipArchive _zip;
    private readonly JsonElement _index;

    public YomitanZip(string path)
    {
        _zip = ZipFile.OpenRead(path);
        try
        {
            _index = ReadJson(_zip.GetEntry("index.json") ?? throw new InvalidDataException("this is not a Yomitan dictionary"));
            if ((_index.Get("format") ?? _index.Get("version"))?.ToString() != "3")
                throw new InvalidDataException("its format is too old, look for a newer version");
            // A zip can have words and kanji
            Contents = new[] { false, true }.Where(kanji => Has(kanji ? "kanji_bank_" : "term_bank_")).Select(Describe).ToArray();
            if (Contents.Count == 0)
                throw new InvalidDataException("it has no words or kanji. Frequencies and pitch accents come from the website instead");
        }
        catch
        {
            _zip.Dispose();
            throw;
        }
    }

    public IReadOnlyList<DictionaryInfo> Contents { get; }

    public string Revision => Text("revision") ?? "?";

    /// <summary>Where to look for a new version, or null when the dictionary doesn't offer that.</summary>
    public string? IndexUrl =>
        _index.Get("isUpdatable")?.ValueKind == JsonValueKind.True && Text("downloadUrl") != null ? Text("indexUrl") : null;

    public void Dispose() => _zip.Dispose();

    /// <summary>All entries by what they are looked up with: a reading in hiragana, or a character.</summary>
    public IEnumerable<KeyValuePair<string, object>> Read(DictionaryInfo info) =>
        info.IsKanji ? ReadKanji() : info.IsKotonohate ? ReadKotonohate() : ReadWords();

    private DictionaryInfo Describe(bool isKanji)
    {
        if (Text("author") == Dictionaries.Kotonohate && Text("targetLanguage") is "en" or "ja")
        {
            string language = Text("targetLanguage")!;
            string label = $"{Dictionaries.Kotonohate} {(language == "ja" ? "JP" : "EN")}";
            return new DictionaryInfo(isKanji ? $"kanji-{language}" : language, isKanji, Dictionaries.Kotonohate, label);
        }
        // Many titles have the date of the version, which must not make it another dictionary
        string title = Text("title") ?? "Dictionary";
        string name = VersionDate.Replace(title, "").Trim();
        if (name == "") name = title;
        string id = "x" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{isKanji}|{name}")))[..12];
        return new DictionaryInfo(id, isKanji, name, name.Length > 20 ? name[..19] + "…" : name);
    }

    private string? Text(string name) => _index.Get(name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    private bool Has(string bank) => _zip.Entries.Any(e => e.Name.StartsWith(bank));

    private static JsonElement ReadJson(ZipArchiveEntry entry)
    {
        using Stream stream = entry.Open();
        return JsonSerializer.Deserialize<JsonElement>(stream);
    }

    private IEnumerable<JsonElement> RowsOf(string bank) =>
        _zip.Entries.Where(e => e.Name.StartsWith(bank)).SelectMany(e => ReadJson(e).EnumerateArray());

    private IEnumerable<KeyValuePair<string, object>> ReadKanji()
    {
        var known = new HashSet<string>();
        foreach (JsonElement row in RowsOf("kanji_bank_"))
        {
            string character = row[0].GetString()!;
            if (!known.Add(character)) continue;
            string? Stat(string name) => row[5].Get(name)?.ToString() is { Length: > 0 } value ? value : null;
            string readings = string.Join(
                "、",
                $"{row[1].GetString()} {row[2].GetString()}".Split(' ', StringSplitOptions.RemoveEmptyEntries));
            string details = string.Join(" · ", new[]
            {
                Stat("strokes") is { } n ? $"{n} strokes" : null,
                Stat("level"),
                Stat("grade") is { } grade ? $"grade {grade}" : null,
                Stat("similar") is { } similar ? $"looks like {similar}" : null
            }.Where(d => d != null));
            string text = string.Join("; ", row[4].EnumerateArray().Select(meaning => meaning.GetString()));
            yield return new(character, new KanjiEntry(character, readings, text, details));
        }
    }

    private static string KeyOf(JsonElement row)
    {
        string reading = row[1].GetString()!;
        return Dictionaries.ToHiragana(reading == "" ? row[0].GetString()! : reading);
    }

    // Every spelling of an entry is a row of its own that has the entry's number. The leading spelling comes first.
    private IEnumerable<KeyValuePair<string, object>> ReadKotonohate()
    {
        var leading = new Dictionary<long, (string Head, string Kana, string Text, string Facts)>();
        var byReading = new Dictionary<string, Dictionary<long, WordEntry>>();
        foreach (JsonElement row in RowsOf("term_bank_"))
        {
            string word = row[0].GetString()!;
            string kana = KeyOf(row);
            long number = row[6].GetInt64();
            if (!leading.TryGetValue(number, out var lead))
            {
                JsonElement[] blocks = row[5].EnumerateArray().SelectMany(item => ListOf(item.Get("content"))).ToArray();
                leading[number] = lead = (word, kana, PartOf(blocks, "text"), PartOf(blocks, "facts"));
            }
            if (!byReading.TryGetValue(kana, out var entries)) byReading[kana] = entries = new Dictionary<long, WordEntry>();
            if (!entries.TryGetValue(number, out WordEntry? entry))
                entries[number] = entry = new WordEntry(lead.Head, kana == lead.Kana, new Dictionary<string, int>(), lead.Text, lead.Facts);
            entry.Words[word] = ScoreOf(row);
        }
        return byReading.Select(pair => new KeyValuePair<string, object>(pair.Key, pair.Value.Values.ToArray()));
    }

    private static string PartOf(JsonElement[] blocks, string part)
    {
        foreach (JsonElement block in blocks)
            if (block.Get("data")?.Get("part")?.GetString() == part) return ToText(block);
        return "";
    }

    // Other dictionaries: some have a row for each meaning of a word, some one for each spelling, and many don't number their entries.
    // So rows of the same word are put together first, and then spellings with the same explanation.
    private IEnumerable<KeyValuePair<string, object>> ReadWords()
    {
        var byReading = new Dictionary<string, List<Row>>();
        foreach (JsonElement row in RowsOf("term_bank_"))
        {
            string text = ExplanationOf(row[5]);
            if (text == "") continue;
            string[] allTags = (row[2].ValueKind == JsonValueKind.String ? row[2].GetString()! : "")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string tags = string.Join(", ", allTags.Where(tag => !tag.All(char.IsDigit)));
            string kana = KeyOf(row);
            if (!byReading.TryGetValue(kana, out var rows)) byReading[kana] = rows = new List<Row>();
            long number = row[6].ValueKind == JsonValueKind.Number ? row[6].GetInt64() : 0;
            rows.Add(new Row(row[0].GetString()!, number, ScoreOf(row), text, tags));
        }
        foreach (var (kana, rows) in byReading)
        {
            var entries = rows.GroupBy(row => (row.Word, row.Number)).Select(all =>
            {
                // JMdict has a row with all spellings
                var same = all.Any(row => row.Tags != "forms") ? all.Where(row => row.Tags != "forms").ToArray() : all.ToArray();
                string[] texts = same.Select(row => row.Text).Distinct().ToArray();
                string text = texts.Length == 1 ? texts[0] : string.Join("\n", texts.Select((t, i) => $"{i + 1}. {t}"));
                IEnumerable<string> tags = same.SelectMany(row => row.Tags.Split(", ")).Where(tag => tag != "").Distinct();
                return (all.Key.Word, all.Key.Number, Score: same.Max(row => row.Score), Text: text, Tags: string.Join(", ", tags));
            }).GroupBy(entry => (entry.Number, entry.Text)).Select(same =>
            {
                var words = new Dictionary<string, int>();
                foreach (var entry in same) words[entry.Word] = entry.Score;
                return new WordEntry(same.First().Word, true, words, same.Key.Text, same.First().Tags);
            });
            yield return new(kana, entries.ToArray());
        }
    }

    private sealed record Row(string Word, long Number, int Score, string Text, string Tags);

    private static int ScoreOf(JsonElement row) =>
        row[4].ValueKind == JsonValueKind.Number ? (int)Math.Clamp(row[4].GetDouble(), int.MinValue, int.MaxValue) : 0;

    /// <summary>The explanations of one row as plain text, with furigana as {漢字|かんじ}.</summary>
    public static string ExplanationOf(JsonElement items)
    {
        var texts = new List<string>();
        bool onlyWords = true;
        foreach (JsonElement item in items.EnumerateArray())
        {
            // Arrays are rules for conjugations, and images can't be shown
            string text = item.ValueKind == JsonValueKind.String ? item.GetString()! : item.Get("type")?.GetString() switch
            {
                "text" => item.Get("text")?.GetString() ?? "",
                "structured-content" => ToText(item.Get("content")),
                _ => ""
            };
            if (item.ValueKind != JsonValueKind.String) onlyWords = false;
            text = text.Trim();
            if (text != "") texts.Add(text);
        }
        return string.Join(onlyWords && texts.All(t => !t.Contains('\n')) ? "; " : "\n", texts);
    }

    private static IEnumerable<JsonElement> ListOf(JsonElement? content) =>
        content is not { } json
            ? Array.Empty<JsonElement>()
            : json.ValueKind == JsonValueKind.Array
            ? json.EnumerateArray()
            : new[] { json };

    private static string ToText(JsonElement? content)
    {
        var text = new StringBuilder();
        foreach (JsonElement piece in ListOf(content)) Write(piece, text);
        return Regex.Replace(text.ToString(), @"[ \t]*\n\s*", "\n").Trim();
    }

    private static void Write(JsonElement json, StringBuilder text)
    {
        if (json.ValueKind == JsonValueKind.String)
        {
            text.Append(json.GetString());
            return;
        }
        if (json.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement piece in json.EnumerateArray()) Write(piece, text);
            return;
        }
        if (json.ValueKind != JsonValueKind.Object) return;

        string tag = json.Get("tag")?.GetString() ?? "";
        JsonElement? inner = json.Get("content");
        string part = json.Get("data")?.Get("content")?.ToString() ?? "";
        if (part is "forms" or "formsTable") return; // tables of all spellings
        switch (tag)
        {
            case "br":
                text.Append('\n');
                return;
            case "img" or "rp":
                return;
            case "ruby":
                JsonElement[] pieces = ListOf(inner).ToArray();
                string reading = string.Concat(pieces.Where(p => TagOf(p) == "rt").Select(p => ToText(p.Get("content"))));
                string word = string.Concat(pieces.Where(p => TagOf(p) is not ("rt" or "rp")).Select(p => ToText(p)));
                text.Append(reading == "" ? word : $"{{{word}|{reading}}}");
                return;
            case "ul" when part == "glossary":
                StartLine(text);
                text.Append(string.Join("; ", ListOf(inner).Select(item => ToText(item)).Where(t => t != "")));
                StartLine(text);
                return;
            case "ol" or "ul":
                WriteList(json, inner, tag == "ol", text);
                return;
        }

        bool block = Blocks.Contains(tag);
        if (block) StartLine(text);
        if (inner is { } content) Write(content, text);
        if (block) StartLine(text);
        // Cells, and labels such as "noun", are only kept apart by their looks
        else if (tag is "td" or "th" || (tag == "span" && IsLabel(json, part))) text.Append(' ');
    }

    private static string TagOf(JsonElement json) => json.ValueKind == JsonValueKind.Object ? json.Get("tag")?.GetString() ?? "" : "";

    private static void WriteList(JsonElement list, JsonElement? items, bool numbered, StringBuilder text)
    {
        int number = 0;
        foreach (JsonElement item in ListOf(items))
        {
            number++;
            string content = ToText(item);
            if (content == "") continue;
            string style = (Style(item) ?? Style(list) ?? "").Trim();
            bool holdsLists = ListOf(item.Get("content")).Any(piece => TagOf(piece) is "ol" or "ul" or "div");
            if (style == "" && !numbered && holdsLists) style = "none";
            string mark = style.StartsWith('"') ? style.Trim('"').Trim() : style == "none" ? "" : numbered ? $"{number}." : "•";
            StartLine(text);
            text.Append(mark == "" ? "" : mark + " ").Append(content);
            StartLine(text);
        }
        static string? Style(JsonElement json) =>
            json.ValueKind == JsonValueKind.Object ? json.Get("style")?.Get("listStyleType")?.GetString() : null;
    }

    private static void StartLine(StringBuilder text)
    {
        if (text.Length > 0 && text[^1] != '\n') text.Append('\n');
    }

    /// <summary>Whether a part is a small label, such as "noun".</summary>
    private static bool IsLabel(JsonElement json, string part) =>
        json.Get("title") != null
        || json.Get("data")?.Get("class")?.ToString() == "tag"
        || part.EndsWith("label", StringComparison.Ordinal);
}

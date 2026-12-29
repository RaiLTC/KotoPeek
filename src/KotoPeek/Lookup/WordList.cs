using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace KotoPeek.Lookup;

/// <summary>
/// All words of the installed dictionaries, to split texts without a website. There are hundreds of thousands,
/// so they are kept as one long sorted text instead of an object each.
/// </summary>
public sealed class WordList
{
    private const int Version = 1;
    private const int LongestWord = 40;
    private const int ScoreOfOthers = 12;      // for dictionaries that count in another way
    private const int LowestForKana = 10;      // rare words written in kana are nearly always something else
    private const int LostInKana = 22;

    private char[] _text = Array.Empty<char>();
    private int[] _starts = Array.Empty<int>(); // where each word begins: spelling, then reading
    private byte[] _spellingLengths = Array.Empty<byte>();
    private byte[] _readingLengths = Array.Empty<byte>();
    private byte[] _scores = Array.Empty<byte>();
    private byte[] _kinds = Array.Empty<byte>();

    public int Count => _starts.Length;

    /// <summary>The words with this spelling.</summary>
    public IEnumerable<KnownWord> Find(string spelling)
    {
        for (int i = FirstOf(spelling); i < Count && Compare(i, spelling) == 0; i++)
            yield return new KnownWord(spelling, new string(
                _text,
                _starts[i] + _spellingLengths[i],
                _readingLengths[i]), _scores[i], (Kind)_kinds[i]);
    }

    private int FirstOf(string spelling)
    {
        int low = 0, high = Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (Compare(middle, spelling) < 0) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    private int Compare(int word, string spelling)
    {
        int start = _starts[word], length = _spellingLengths[word];
        for (int i = 0; i < length && i < spelling.Length; i++)
            if (_text[start + i] != spelling[i]) return _text[start + i] - spelling[i];
        return length - spelling.Length;
    }

    /// <summary>Reads the words from the zips once, and from a small file of its own after that.</summary>
    public static WordList Load(IEnumerable<InstalledDictionary> dictionaries, string cache)
    {
        InstalledDictionary[] sources = dictionaries
            .Where(d => !d.Info.IsKanji)
            .GroupBy(d => d.ZipPath)
            .Select(g => g.First())
            .OrderBy(d => d.ZipPath, StringComparer.Ordinal)
            .ToArray();
        IEnumerable<string> files = sources
            .Select(d => new FileInfo(d.ZipPath))
            .Select(f => $"{f.Name}|{f.Length}|{f.LastWriteTimeUtc.Ticks}");
        string source = $"{Version}|" + string.Join("|", files);
        if (Read(cache, source) is { } known) return known;
        WordList list = Collect(sources);
        list.Write(cache, source);
        return list;
    }

    private static WordList Collect(IEnumerable<InstalledDictionary> sources)
    {
        var words = new Dictionary<(string Spelling, string Reading), (int Score, Kind Kind)>();
        void Add(string spelling, string reading, int score, Kind kind)
        {
            words.TryGetValue((spelling, reading), out var old);
            words[(spelling, reading)] = (Math.Max(old.Score, score), old.Kind | kind);
        }
        foreach (InstalledDictionary dictionary in sources)
        {
            using ZipArchive zip = ZipFile.OpenRead(dictionary.ZipPath);
            foreach (ZipArchiveEntry bank in zip.Entries.Where(e => e.Name.StartsWith("term_bank_", StringComparison.Ordinal)))
            {
                using var memory = new MemoryStream();
                using (Stream stream = bank.Open()) stream.CopyTo(memory);
                foreach (var (spelling, reading, kind, score) in RowsOf(memory.ToArray()))
                {
                    if (spelling.Length is 0 or > LongestWord || reading.Length > LongestWord) continue;
                    int points = dictionary.Info.IsKotonohate ? Math.Clamp(score, 0, 100) : ScoreOfOthers;
                    Add(spelling, reading, points, kind);
                    // はやい is also found when a text doesn't use the kanji of 早い
                    if (reading != "" && reading != spelling && points >= LowestForKana)
                        Add(reading, "", Math.Max(0, points - LostInKana), kind);
                }
            }
        }
        var sorted = words.OrderBy(w => w.Key.Spelling, StringComparer.Ordinal).ThenByDescending(w => w.Value.Score).ToArray();
        var text = new StringBuilder();
        var list = new WordList
        {
            _starts = new int[sorted.Length],
            _spellingLengths = new byte[sorted.Length],
            _readingLengths = new byte[sorted.Length],
            _scores = new byte[sorted.Length],
            _kinds = new byte[sorted.Length]
        };
        for (int i = 0; i < sorted.Length; i++)
        {
            var ((spelling, reading), (score, kind)) = sorted[i];
            list._starts[i] = text.Length;
            list._spellingLengths[i] = (byte)spelling.Length;
            list._readingLengths[i] = (byte)reading.Length;
            list._scores[i] = (byte)score;
            list._kinds[i] = (byte)kind;
            text.Append(spelling).Append(reading);
        }
        list._text = text.ToString().ToCharArray();
        return list;
    }

    // Only the first five parts of a row are needed. The explanations are skipped, which saves most of the time.
    private static List<(string, string, Kind, int)> RowsOf(byte[] json)
    {
        var rows = new List<(string, string, Kind, int)>();
        var reader = new Utf8JsonReader(json);
        reader.Read();
        while (reader.Read() && reader.TokenType == JsonTokenType.StartArray)
        {
            reader.Read();
            string spelling = reader.GetString() ?? "";
            reader.Read();
            string reading = reader.GetString() ?? "";
            reader.Read(); // tags
            reader.Read();
            Kind kind = KindOf(reader.TokenType == JsonTokenType.String ? reader.GetString()! : "");
            reader.Read();
            int score = reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out double number)
                ? (int)Math.Clamp(number, -1000, 1000)
                : 0;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) reader.Skip();
            rows.Add((spelling, reading, kind, score));
        }
        return rows;
    }

    private static Kind KindOf(string rules)
    {
        Kind kind = Kind.None;
        foreach (string rule in rules.Split(' '))
            kind |= rule switch
            {
                "v1" => Kind.Ichidan,
                "vs" => Kind.Suru,
                "vk" => Kind.Kuru,
                "vz" => Kind.Zuru,
                "adj-i" => Kind.Adjective,
                _ => rule.StartsWith("v5", StringComparison.Ordinal) ? Kind.Godan : Kind.None
            };
        return kind;
    }

    private void Write(string path, string source)
    {
        using var writer = new BinaryWriter(File.Create(path), Encoding.UTF8);
        writer.Write(source);
        writer.Write(Count);
        byte[] text = Encoding.Unicode.GetBytes(_text);
        writer.Write(text.Length);
        writer.Write(text);
        foreach (byte[] part in new[] { _spellingLengths, _readingLengths, _scores, _kinds }) writer.Write(part);
        writer.Write(Version);
    }

    private static WordList? Read(string path, string source)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var reader = new BinaryReader(new MemoryStream(File.ReadAllBytes(path)), Encoding.UTF8);
            if (reader.ReadString() != source) return null;
            int count = reader.ReadInt32();
            var list = new WordList { _text = Encoding.Unicode.GetChars(reader.ReadBytes(reader.ReadInt32())), _starts = new int[count] };
            list._spellingLengths = reader.ReadBytes(count);
            list._readingLengths = reader.ReadBytes(count);
            list._scores = reader.ReadBytes(count);
            list._kinds = reader.ReadBytes(count);
            for (int i = 1; i < count; i++)
                list._starts[i] = list._starts[i - 1] + list._spellingLengths[i - 1] + list._readingLengths[i - 1];
            return reader.ReadInt32() == Version ? list : null;
        }
        catch (Exception error) when (error is IOException or ArgumentException) { return null; } // broken, so it is made again
    }
}

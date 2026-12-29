using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace KotoPeek.Lookup;

/// <summary>Yomitan dictionaries, read from the zips in a folder.</summary>
public sealed class Dictionaries
{
    /// <summary>The name that this dictionary's buttons must have, which its license asks for.</summary>
    public const string Kotonohate = "言ノ果テ";

    private const int MaxByReading = 4;
    private readonly object _use = new(); // held while files are read or replaced
    private IReadOnlyList<(InstalledDictionary Dictionary, IndexFile File)> _loaded = Array.Empty<(InstalledDictionary, IndexFile)>();
    private Action _load = () => { };

    /// <summary>False while the zips are still being read.</summary>
    public bool IsReady { get; private set; }

    public int Count => _loaded.Count;

    public IReadOnlyList<InstalledDictionary> Installed => _loaded.Select(d => d.Dictionary).ToArray();

    /// <summary>Tells by its id whether the user switched a dictionary off. It stays installed and can still be updated.</summary>
    public Func<string, bool> IsOff { get; set; } = _ => false;

    /// <summary>The installed dictionaries that are switched on.</summary>
    public IReadOnlyList<InstalledDictionary> InUse => _loaded.Select(d => d.Dictionary).Where(d => !IsOff(d.Info.Id)).ToArray();

    /// <summary>The zips that could not be used, and why.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = Array.Empty<string>();

    /// <summary>Reads the folder again. Until that is done, the old dictionaries stay in use.</summary>
    public void Reload() => _load();

    /// <summary>Reads each zip once and keeps an index file of it, so later starts are quick.</summary>
    public void Load(string zipFolder, string indexFolder, Action<string> log)
    {
        _load = () => Load(zipFolder, indexFolder, log);
        Directory.CreateDirectory(zipFolder);
        Directory.CreateDirectory(indexFolder);
        var found = new Dictionary<DictionaryInfo, string>();
        var usable = new List<(string Path, DictionaryInfo[] Contents)>();
        var loaded = new List<(InstalledDictionary Dictionary, IndexFile File)>();
        var problems = new List<string>();
        void Try(string path, Action work)
        {
            try
            {
                work();
            }
            catch (Exception error)
            {
                string problem = $"Can't use {Path.GetFileName(path)}: {error.Message}";
                lock (problems) problems.Add(problem);
                log(problem);
            }
        }

        // When a dictionary is there twice, the newest file is used
        foreach (string path in Directory.GetFiles(zipFolder, "*.zip").OrderByDescending(File.GetLastWriteTimeUtc))
        {
            Try(path, () =>
            {
                using var zip = new YomitanZip(path);
                DictionaryInfo[] contents = zip.Contents.Where(info => found.TryAdd(info, Path.GetFileName(path))).ToArray();
                if (contents.Length > 0) usable.Add((path, contents));
                if (contents.Length == zip.Contents.Count) return;
                string newer = found[zip.Contents.Except(contents).First()];
                throw new InvalidDataException($"{newer} is a newer file of the same dictionary");
            });
        }
        Parallel.ForEach(usable, new ParallelOptions { MaxDegreeOfParallelism = 4 }, item => Try(item.Path, () =>
        {
            string name = Path.GetFileName(item.Path);
            using var zip = new YomitanZip(item.Path);
            var zipFile = new FileInfo(item.Path);
            string source = $"{IndexFile.Version}|{name}|{zipFile.Length}|{zipFile.LastWriteTimeUtc.Ticks}";
            foreach (DictionaryInfo info in item.Contents)
            {
                IndexFile? file = Directory.GetFiles(indexFolder, info.Id + "*.bin")
                    .Select(index => IndexFile.Open(index, source))
                    .FirstOrDefault(f => f != null);
                if (file == null)
                {
                    log($"Reading {name}, this is only needed once...");
                    string index = Path.Combine(indexFolder, $"{info.Id}-{DateTime.UtcNow.Ticks}.bin"); // the old one may still be in use
                    IndexFile.Write(index, source, zip.Read(info));
                    file = IndexFile.Open(index, source)!;
                }
                lock (loaded) loaded.Add((new InstalledDictionary(info, zip.Revision, item.Path, zip.IndexUrl), file));
            }
        }));
        Problems = problems;
        lock (_use)
        {
            foreach (var (_, file) in _loaded) file.Dispose();
            _loaded = loaded
                .OrderBy(d => !d.Dictionary.Info.IsKotonohate)
                .ThenBy(d => d.Dictionary.Info.Label, StringComparer.Ordinal)
                .ThenBy(d => d.Dictionary.Info.IsKanji)
                .ToArray();
        }
        foreach (string old in Directory.GetFiles(indexFolder, "*.bin").Except(
            loaded.Select(d => d.File.Path),
            StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                File.Delete(old);
            }
            catch (IOException) { } // the next start tries again
        }
        IsReady = true;
    }

    /// <summary>What each dictionary says about a word and its kanji.</summary>
    public LookupResult LookUp(string spelling, string reading)
    {
        string kana = ToHiragana(reading == "" ? spelling : reading);
        var words = new List<WordResult>();
        var kanji = new List<KanjiResult>();
        lock (_use)
        {
            foreach (var ((info, _, _, _), file) in _loaded)
            {
                if (IsOff(info.Id)) continue;
                if (info.IsKanji)
                {
                    KanjiEntry[] characters = spelling
                        .EnumerateRunes()
                        .Distinct()
                        .Select(c => file.Read<KanjiEntry>(c.ToString()))
                        .OfType<KanjiEntry>()
                        .ToArray();
                    if (characters.Length > 0) kanji.Add(new KanjiResult(info, characters));
                }
                else
                {
                    WordEntry[] entries = file.Read<WordEntry[]>(kana) ?? Array.Empty<WordEntry>();
                    if (FindWord(entries, spelling, kana) is var (matching, byReading))
                        words.Add(new WordResult(info, matching, byReading));
                }
            }
        }
        return new LookupResult(words, kanji);
    }

    /// <summary>The entries for this spelling, best score first.</summary>
    public static (IReadOnlyList<WordEntry> Entries, bool ByReading)? FindWord(
        IReadOnlyList<WordEntry> entries,
        string spelling,
        string kana)
    {
        WordEntry[] exact = entries.Where(e => e.Words.ContainsKey(spelling)).OrderByDescending(e => e.Words[spelling]).ToArray();
        if (exact.Length > 0) return (exact, false);

        // Words written in kana are often filed under their kanji (たぶん -> 多分). For a kanji
        // spelling this would only find unrelated words that sound the same.
        if (ToHiragana(spelling) != kana) return null;
        WordEntry[] sameReading = entries
            .Where(e => e.Main)
            .OrderByDescending(e => e.Words.GetValueOrDefault(e.Head))
            .Take(MaxByReading)
            .ToArray();
        return sameReading.Length > 0 ? (sameReading, true) : null;
    }

    /// <summary>Katakana -> hiragana, so readings in either script find the same entries.</summary>
    public static string ToHiragana(string text) =>
        string.Concat(text.Select(c => c is >= '\u30a1' and <= '\u30f6' ? (char)(c - 0x60) : c));

    /// <summary>One file for each dictionary. Only the list of terms is kept in memory, the explanations are read when needed.</summary>
    private sealed class IndexFile : IDisposable
    {
        /// <summary>Raise this when the content changes, so the zips are read again.</summary>
        public const int Version = 2;

        // Without this, every Japanese character is written as \uXXXX, which takes twice the space
        private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private readonly FileStream _stream;
        private readonly Dictionary<string, (long Start, int Length)> _terms = new();

        private IndexFile(FileStream stream) => _stream = stream;

        public string Path => _stream.Name;

        public void Dispose() => _stream.Dispose();

        public static IndexFile? Open(string path, string source)
        {
            if (!File.Exists(path)) return null;
            FileStream stream = File.OpenRead(path);
            try
            {
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                if (reader.ReadString() == source)
                {
                    var file = new IndexFile(stream);
                    stream.Position = reader.ReadInt64();
                    for (int left = reader.ReadInt32(); left > 0; left--)
                    {
                        string term = reader.ReadString();
                        file._terms[term] = (reader.ReadInt64(), reader.ReadInt32());
                    }
                    return file;
                }
            }
            catch (IOException) { } // broken, so it is made again
            stream.Dispose();
            return null;
        }

        public static void Write(string path, string source, IEnumerable<KeyValuePair<string, object>> terms)
        {
            // Under another name first, so a cancelled import leaves no broken file
            string unfinished = path + ".new";
            using (var writer = new BinaryWriter(File.Create(unfinished), Encoding.UTF8))
            {
                writer.Write(source);
                long listPosition = writer.BaseStream.Position;
                writer.Write(0L);
                var places = new Dictionary<string, (long Start, int Length)>();
                foreach (var (term, value) in terms)
                {
                    byte[] json = JsonSerializer.SerializeToUtf8Bytes(value, value.GetType(), Json);
                    places[term] = (writer.BaseStream.Position, json.Length);
                    writer.Write(json);
                }
                long list = writer.BaseStream.Position;
                writer.Write(places.Count);
                foreach (var (term, place) in places)
                {
                    writer.Write(term);
                    writer.Write(place.Start);
                    writer.Write(place.Length);
                }
                writer.BaseStream.Position = listPosition;
                writer.Write(list);
            }
            File.Move(unfinished, path, overwrite: true);
        }

        public T? Read<T>(string term) where T : class
        {
            if (!_terms.TryGetValue(term, out var place)) return null;
            byte[] json = new byte[place.Length];
            lock (_stream)
            {
                _stream.Position = place.Start;
                int read = 0;
                while (read < json.Length)
                {
                    int count = _stream.Read(json, read, json.Length - read);
                    if (count == 0) throw new EndOfStreamException();
                    read += count;
                }
            }
            return JsonSerializer.Deserialize<T>(json);
        }
    }
}

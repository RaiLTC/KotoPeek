using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using KotoPeek.Services;

namespace KotoPeek.Voice;

/// <summary>Reads text aloud with the VOICEVOX app, which has to be open. Everything stays on this computer.</summary>
public sealed class Voicevox
{
    public const string DefaultMale = "青山龍星";
    public const string DefaultFemale = "四国めたん";
    private const int LongestCache = 60;

    // VOICEVOX doesn't say who is male or female, so this is by how the normal voice sounds. From Kotoba.
    private static readonly HashSet<string> Male = new()
    {
        "玄野武宏", "白上虎太郎", "青山龍星", "剣崎雌雄", "ちび式じい", "†聖騎士 紅桜†", "雀松朱司", "麒ヶ島宗麟", "栗田まろん", "離途", "黒沢冴白"
    };
    private static readonly HashSet<string> Female = new()
    {
        "四国めたん", "ずんだもん", "春日部つむぎ", "雨晴はう", "波音リツ", "冥鳴ひまり", "九州そら", "もち子さん", "WhiteCUL", "後鬼", "No.7", "櫻歌ミコ", "小夜/SAYO",
        "ナースロボ＿タイプＴ", "春歌ナナ", "猫使アル", "猫使ビィ", "中国うさぎ", "あいえるたん", "満別花丸", "琴詠ニア", "Voidoll", "ぞん子", "中部つるぎ", "ユーレイちゃん",
        "東北ずん子", "東北きりたん", "東北イタコ", "あんこもん", "夜語トバリ", "暁記ミタマ", "里石ユカ", "ブイブイ・コバコ"
    };

    private readonly HttpClient _http;
    private readonly Dictionary<(string Text, int Style), Sound> _cache = new();
    private Dictionary<string, int> _styles = new();
    private int _failures;

    public Voicevox(HttpMessageHandler? handler = null)
    {
        _http = new HttpClient(handler ?? new SocketsHttpHandler { UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(1) })
        {
            BaseAddress = new Uri("http://127.0.0.1:50021"),
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    /// <summary>Whether VOICEVOX is there, as of the last <see cref="CheckAsync"/>.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Looks whether VOICEVOX is open. While it is busy, it can be late to answer, so it only counts as closed after two tries.</summary>
    public async Task CheckAsync()
    {
        try
        {
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await _http.GetStringAsync("/version", cancel.Token).ConfigureAwait(false);
            (IsOpen, _failures) = (true, 0);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            if (++_failures >= 2) IsOpen = false;
        }
    }

    /// <summary>The characters that VOICEVOX has. Ones that are too new to be in the lists above are offered as both.</summary>
    public async Task<IReadOnlyList<string>> CharactersAsync(bool male, CancellationToken cancel = default)
    {
        await LoadStylesAsync(cancel).ConfigureAwait(false);
        return _styles.Keys.Where(name => !(male ? Female : Male).Contains(name)).ToArray();
    }

    /// <summary>Text on screen as sentences to read. They are made one by one, so the first can be heard early.</summary>
    public static IReadOnlyList<string> SentencesOf(string text)
    {
        // Line breaks in the middle of a sentence are only there to make it fit
        string flat = Regex.Replace(Regex.Replace(text, @"(?<=[。．！？!?…」』♪])\s*\n\s*", "\u0001"), @"\s*\n\s*", "");
        flat = Regex.Replace(flat, @"[\^<>@`|_{}\\#$]", " ");
        return Regex.Matches(flat, "[^\u0001。．！？!?]+[。．！？!?…」』♪]*")
            .Select(m => m.Value.Trim())
            .Where(s => s.Any(char.IsLetterOrDigit))
            .ToArray();
    }

    /// <summary>VOICEVOX guesses the reading and pitch accent of a word, so it gets the ones that are known.</summary>
    public Task<Sound> SpeakAsync(Word word, string character, CancellationToken cancel = default)
    {
        string text = word.Reading == "" ? word.Spelling : word.Reading;
        string? accent = word.Pitches.Count > 0 ? AccentOf(word.Reading, word.Pitches[0]) : null;
        return SpeakAsync(text, character, cancel, accent);
    }

    /// <summary>しゅうかく -> シュウカク'. The mark is after the last high part. Without a drop, that is the end.</summary>
    public static string? AccentOf(string reading, bool[] pitch)
    {
        List<string> morae = Pitch.MoraeOf(reading);
        if (morae.Count == 0 || pitch.Length != morae.Count + 1) return null;
        int accent = Array.FindIndex(pitch, 1, high => !high);
        if (!pitch[0] && accent >= 0) accent = Array.FindIndex(pitch, Math.Max(0, Array.IndexOf(pitch, true)), high => !high);
        if (accent <= 0) accent = morae.Count;
        var result = new StringBuilder();
        for (int i = 0; i < morae.Count; i++)
        {
            string mora = string.Concat(morae[i].Select(c => c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 0x60) : c));
            // This notation doesn't have ー, so コーヒー is コオヒイ
            if (mora == "ー") mora = i == 0 ? "" : VowelOf(result.ToString().TrimEnd('\'')[^1]);
            result.Append(mora);
            if (i == accent - 1) result.Append('\'');
        }
        return result.ToString();
    }

    /// <summary>
    /// How VOICEVOX would say a word: for each mora whether it is high. It works this out itself, so it can be wrong.
    /// Null when it reads the word in another way than the given reading.
    /// </summary>
    public async Task<bool[]?> PitchAsync(Word word, string character, CancellationToken cancel = default)
    {
        if (!_styles.ContainsKey(character)) await LoadStylesAsync(cancel).ConfigureAwait(false);
        if (!_styles.TryGetValue(character, out int style)) return null;
        string path = $"/accent_phrases?text={Uri.EscapeDataString(word.Spelling)}&speaker={style}";
        string answer = await PostAsync(path, "", content => content.ReadAsStringAsync(cancel), cancel).ConfigureAwait(false);
        var said = new List<string>();
        var pitch = new List<bool>();
        foreach (JsonElement phrase in JsonSerializer.Deserialize<JsonElement>(answer).EnumerateArray())
        {
            int accent = phrase.GetProperty("accent").GetInt32(), i = 0;
            foreach (JsonElement mora in phrase.GetProperty("moras").EnumerateArray())
            {
                said.Add(mora.GetProperty("text").GetString()!);
                pitch.Add(i == 0 ? accent == 1 : i < accent);
                i++;
            }
        }
        return SoundsLike(Pitch.MoraeOf(word.Reading == "" ? word.Spelling : word.Reading), said) ? pitch.ToArray() : null;
    }

    /// <summary>Whether two readings are the same when spoken: がっこう and ガッコオ, きもを and キモオ.</summary>
    public static bool SoundsLike(IReadOnlyList<string> written, IReadOnlyList<string> said)
    {
        string[] a = Spoken(written), b = Spoken(said);
        return a.Length == b.Length && a.Zip(b, (x, y) => x == y || (x, y) is ("ハ", "ワ") or ("ヘ", "エ")).All(same => same);
    }

    private static string[] Spoken(IReadOnlyList<string> morae)
    {
        var result = new string[morae.Count];
        for (int i = 0; i < result.Length; i++)
        {
            string mora = string.Concat(morae[i].Select(c => c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 0x60) : c));
            string before = i > 0 && result[i - 1] != "" ? VowelOf(result[i - 1][^1]) : "";
            result[i] = mora switch
            {
                "ー" => before,
                "ウ" when before == "オ" => "オ",
                "イ" when before == "エ" => "エ",
                "ヲ" => "オ",
                _ => mora.Replace('ヂ', 'ジ').Replace('ヅ', 'ズ')
            };
        }
        return result;
    }

    private static string VowelOf(char katakana)
    {
        string[] rows = { "アカサタナハマヤラワガザダバパァャヮヴ", "イキシチニヒミリギジヂビピィ", "ウクスツヌフムユルグズヅブプゥュ", "エケセテネヘメレゲゼデベペェ", "オコソトノホモヨロヲゴゾドボポォョ" };
        int row = Array.FindIndex(rows, r => r.Contains(katakana));
        return row < 0 ? "" : "アイウエオ"[row].ToString();
    }

    public async Task<Sound> SpeakAsync(string text, string character, CancellationToken cancel = default, string? accent = null)
    {
        if (!_styles.ContainsKey(character)) await LoadStylesAsync(cancel).ConfigureAwait(false);
        if (!_styles.TryGetValue(character, out int style)) throw new InvalidDataException($"VOICEVOX has no {character}");
        lock (_cache)
        {
            if (_cache.TryGetValue((accent ?? text, style), out Sound? known)) return known;
        }
        string path = $"/audio_query?text={Uri.EscapeDataString(text)}&speaker={style}";
        string query = await PostAsync(path, "", content => content.ReadAsStringAsync(cancel), cancel).ConfigureAwait(false);
        if (accent != null && await AccentPhrasesAsync(accent, style, cancel).ConfigureAwait(false) is { } phrases)
        {
            JsonNode changed = JsonNode.Parse(query)!;
            changed["accent_phrases"] = JsonNode.Parse(phrases);
            query = changed.ToJsonString();
        }
        Sound sound = ReadWav(await PostAsync(
            $"/synthesis?speaker={style}",
            query,
            c => c.ReadAsByteArrayAsync(cancel),
            cancel).ConfigureAwait(false));
        lock (_cache)
        {
            if (_cache.Count >= LongestCache) _cache.Clear();
            _cache[(accent ?? text, style)] = sound;
        }
        return sound;
    }

    /// <summary>Null when VOICEVOX can't read it this way. Then its own guess is used.</summary>
    private async Task<string?> AccentPhrasesAsync(string accent, int style, CancellationToken cancel)
    {
        try
        {
            string path = $"/accent_phrases?text={Uri.EscapeDataString(accent)}&speaker={style}&is_kana=true";
            return await PostAsync(path, "", content => content.ReadAsStringAsync(cancel), cancel).ConfigureAwait(false);
        }
        catch (HttpRequestException error) when (error.StatusCode != null)
        {
            return null;
        }
    }

    private async Task<T> PostAsync<T>(string path, string json, Func<HttpContent, Task<T>> read, CancellationToken cancel)
    {
        using HttpResponseMessage response = await _http.PostAsync(
            path,
            new StringContent(json, Encoding.UTF8, "application/json"),
            cancel).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await read(response.Content).ConfigureAwait(false);
    }

    private async Task LoadStylesAsync(CancellationToken cancel)
    {
        var styles = new Dictionary<string, int>();
        string answer = await _http.GetStringAsync("/speakers", cancel).ConfigureAwait(false);
        foreach (JsonElement speaker in JsonSerializer.Deserialize<JsonElement>(answer).EnumerateArray())
        {
            // Leaves out those that sing. The type for talking is "streaming_talk" since 0.27.
            JsonElement[] all = speaker.GetProperty("styles").EnumerateArray().Where(CanTalk).ToArray();
            if (all.Length == 0) continue; // only sings
            JsonElement normal = all.FirstOrDefault(style => style.GetProperty("name").GetString() == "ノーマル", all[0]);
            styles[speaker.GetProperty("name").GetString()!] = normal.GetProperty("id").GetInt32();
        }
        _styles = styles;
    }

    public static Sound ReadWav(byte[] wav)
    {
        int rate = 0, channels = 0;
        for (int at = 12; at + 8 <= wav.Length;)
        {
            string name = Encoding.ASCII.GetString(wav, at, 4);
            int size = BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(at + 4));
            at += 8;
            if (name == "fmt ")
            {
                channels = BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(at + 2));
                rate = BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(at + 4));
                if (BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(at + 14)) != 16) break;
            }
            else if (name == "data" && rate > 0) return new Sound(wav[at..Math.Min(wav.Length, at + size)], rate, channels);
            at += size + size % 2;
        }
        throw new InvalidDataException("VOICEVOX answered with an unknown sound format");
    }

    private static bool CanTalk(JsonElement style) => (style.Get("type")?.GetString() ?? "talk").EndsWith("talk", StringComparison.Ordinal);
}

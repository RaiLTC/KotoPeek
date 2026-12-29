using System.IO.Compression;

namespace KotoPeek.Tests;

/// <summary>Makes small dictionaries for Yomitan with made-up entries.</summary>
internal static class TestDictionary
{
    public const string IndexUrl = "https://dictionary.example/index.json";
    public const string DownloadUrl = "https://dictionary.example/new.zip";

    public const string Fish = """["魚","さかな","n","",50,["fish"],1,""]""";

    public static string Index(string title, string revision = "1", bool canUpdate = false)
    {
        string update = canUpdate ? $",\"isUpdatable\":true,\"indexUrl\":\"{IndexUrl}\",\"downloadUrl\":\"{DownloadUrl}\"" : "";
        return $"{{\"title\":\"{title}\",\"format\":3,\"revision\":\"{revision}\"{update}}}";
    }

    public static string Write(string path, string index, params (string Name, string Json)[] banks)
    {
        File.Delete(path);
        using ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, json) in banks.Prepend(("index.json", index)))
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(json);
        }
        return path;
    }

    /// <summary>A dictionary with a few words. Each row is like <see cref="Fish"/>.</summary>
    public static string WriteWords(string path, string index, params string[] rows) =>
        Write(path, index, ("term_bank_1.json", $"[{string.Join(",", rows)}]"));
}

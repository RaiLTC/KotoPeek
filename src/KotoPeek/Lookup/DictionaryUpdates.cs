using System.Collections.Concurrent;
using System.Text.Json;

namespace KotoPeek.Lookup;

/// <summary>
/// Finds and downloads new versions of the installed dictionaries, from the address each one gives. Only does something
/// when the user asks for it.
/// </summary>
public sealed class DictionaryUpdates
{
    private static readonly TimeSpan LongestSilence = TimeSpan.FromSeconds(30);

    private readonly Dictionaries _dictionaries;
    private readonly HttpClient _http;
    private IReadOnlyList<Update> _outdated = Array.Empty<Update>();
    private string _status = "";

    // What is known about each zip since the last check
    private readonly ConcurrentDictionary<string, string> _states = new();

    private sealed record Update(InstalledDictionary Dictionary, string Revision, string ZipUrl);

    /// <param name="Details">What is in it, its version and how its update is going.</param>
    /// <param name="Ids">The dictionaries in the file, one for its words and one for its kanji.</param>
    public sealed record Line(string ZipPath, string Name, string Details, bool HasUpdate, IReadOnlyList<string> Ids, bool IsOn);

    public DictionaryUpdates(Dictionaries dictionaries, HttpMessageHandler? handler = null)
    {
        _dictionaries = dictionaries;
        _http = handler == null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = LongestSilence;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KotoPeek/1.0");
    }

    /// <summary>Called when something changed, possibly on another thread.</summary>
    public Action OnChange { get; set; } = () => { };

    /// <summary>True while checking or downloading.</summary>
    public bool IsBusy { get; private set; }

    public bool HasUpdate => _outdated.Count > 0;

    /// <summary>What to tell the user about all of them.</summary>
    public string Status => _status != "" ? _status : _dictionaries.IsReady ? Overview() : "Being read…";

    /// <summary>One line for each installed file.</summary>
    public IReadOnlyList<Line> Lines => Files().Select(file =>
    {
        InstalledDictionary first = file.First();
        string contents = file.Count() > 1 ? "Words and kanji" : first.Info.IsKanji ? "Kanji" : "Words";
        string state = _states.TryGetValue(file.Key, out string? known) ? $"\n{known}" : "";
        return new Line(
            file.Key,
            first.Info.IsKotonohate ? first.Info.Label : first.Info.Name,
            $"{contents}, version {first.Revision}{state}",
            _outdated.Any(update => update.Dictionary.ZipPath == file.Key),
            file.Select(d => d.Info.Id).ToArray(),
            IsOn: !file.All(d => _dictionaries.IsOff(d.Info.Id)));
    }).ToArray();

    // A zip with words and kanji is there twice
    private IEnumerable<IGrouping<string, InstalledDictionary>> Files() => _dictionaries.Installed.GroupBy(d => d.ZipPath);

    private string Overview()
    {
        string installed = _dictionaries.Count == 0
            ? "None yet. Put zips of dictionaries for Yomitan in the folder, then press \"Read again\"."
            : $"{Files().Count()} installed";
        return string.Join("\n", _dictionaries.Problems.Prepend(installed));
    }

    /// <summary>Reads the folder again, after the user changed something in it.</summary>
    public Task ReloadAsync() => RunAsync("Being read…", () =>
    {
        _dictionaries.Reload();
        _outdated = Array.Empty<Update>();
        _states.Clear();
        return Task.FromResult(Overview());
    });

    public Task CheckAsync() => RunAsync("Checking…", async () =>
    {
        _states.Clear();
        int failed = 0;
        Update?[] found = await Task.WhenAll(Files().Select(async file =>
        {
            InstalledDictionary dictionary = file.First();
            if (!IsSafe(dictionary.IndexUrl))
            {
                Tell(dictionary, "Doesn't offer an update check");
                return null;
            }
            try
            {
                Update? update = await FindUpdateAsync(dictionary).ConfigureAwait(false);
                long size = update == null ? 0 : await SizeAsync(update).ConfigureAwait(false);
                Tell(dictionary, update == null ? "Up to date" : $"New version {update.Revision}{Megabytes(size)}");
                return update;
            }
            catch (Exception) // the others may still work
            {
                Interlocked.Increment(ref failed);
                Tell(dictionary, "Can't be checked right now");
                return null;
            }
        })).ConfigureAwait(false);
        _outdated = found.OfType<Update>().ToArray();
        if (_outdated.Count > 0) return $"{Count(_outdated.Count)} can be updated";
        return failed > 0 ? $"{Count(failed)} can't be checked right now" : "No new versions";
    });

    /// <param name="zipPath">Which one to update, or null for all of them.</param>
    public Task UpdateAsync(string? zipPath = null) => RunAsync("Updating…", async () =>
    {
        Update[] wanted = _outdated.Where(u => zipPath == null || u.Dictionary.ZipPath == zipPath).ToArray();
        foreach (Update update in wanted) Tell(update.Dictionary, "Waiting");
        var done = new List<Update>();
        foreach (Update update in wanted)
        {
            try
            {
                await ReplaceAsync(update, percent => Tell(update.Dictionary, $"Downloading, {percent}%")).ConfigureAwait(false);
                done.Add(update);
                Tell(update.Dictionary, "Downloaded");
            }
            catch (Exception error) // the others may still work
            {
                string reason = IsConnectionProblem(error) ? "the download page can't be reached right now" : error.Message;
                Tell(update.Dictionary, $"Not updated: {reason}");
            }
        }
        if (done.Count > 0)
        {
            Tell("Reading the new versions…");
            _dictionaries.Reload();
            _outdated = _outdated.Except(done).ToArray();
            foreach (Update update in done) Tell(update.Dictionary, "Updated");
        }
        return done.Count == wanted.Length ? $"{Count(done.Count)} updated" : $"{done.Count} of {wanted.Length} updated";
    });

    private static string Count(int dictionaries) => dictionaries == 1 ? "1 dictionary" : $"{dictionaries} dictionaries";

    /// <param name="size">In bytes, or 0 when it is not known.</param>
    private static string Megabytes(long size) => size == 0 ? "" : $", {Math.Max(1, size / 1_000_000)} MB";

    private static bool IsConnectionProblem(Exception error) => error is HttpRequestException or OperationCanceledException;

    private static bool IsSafe(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps;

    private async Task RunAsync(string status, Func<Task<string>> work)
    {
        if (IsBusy) return;
        IsBusy = true;
        Tell(status);
        string result;
        try
        {
            result = await Task.Run(work).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            result = IsConnectionProblem(error)
                ? "The download page can't be reached right now, try again later"
                : $"That didn't work: {error.Message}";
        }
        IsBusy = false;
        Tell(result);
    }

    private void Tell(string status)
    {
        if (_status == status) return;
        _status = status;
        OnChange();
    }

    private void Tell(InstalledDictionary dictionary, string state)
    {
        if (_states.TryGetValue(dictionary.ZipPath, out string? old) && old == state) return;
        _states[dictionary.ZipPath] = state;
        OnChange();
    }

    private async Task<Update?> FindUpdateAsync(InstalledDictionary dictionary)
    {
        JsonElement latest = JsonSerializer.Deserialize<JsonElement>(await _http.GetStringAsync(dictionary.IndexUrl).ConfigureAwait(false));
        string revision = latest.GetProperty("revision").GetString()!, zip = latest.GetProperty("downloadUrl").GetString()!;
        if (!IsSafe(zip)) throw new InvalidDataException("the download is not on a secure address");
        return revision == dictionary.Revision ? null : new Update(dictionary, revision, zip);
    }

    /// <summary>0 when it is not known.</summary>
    private async Task<long> SizeAsync(Update update)
    {
        try
        {
            using HttpResponseMessage response = await _http.SendAsync(
                new HttpRequestMessage(HttpMethod.Head, update.ZipUrl)).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? response.Content.Headers.ContentLength ?? 0 : 0;
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            return 0;
        }
    }

    /// <summary>The old zip is only replaced when the new one is complete and really is this dictionary.</summary>
    private async Task ReplaceAsync(Update update, Action<long> report)
    {
        string path = update.Dictionary.ZipPath, unfinished = path + ".new";
        try
        {
            await DownloadAsync(update.ZipUrl, unfinished, report).ConfigureAwait(false);
            using (var zip = new YomitanZip(unfinished))
            {
                if (!zip.Contents.Contains(update.Dictionary.Info)) throw new InvalidDataException("the download is another dictionary");
            }
            File.Move(unfinished, path, overwrite: true);
        }
        finally
        {
            File.Delete(unfinished);
        }
    }

    private async Task DownloadAsync(string address, string path, Action<long> report)
    {
        using HttpResponseMessage response = await _http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using Stream from = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using FileStream to = File.Create(path);
        long size = response.Content.Headers.ContentLength ?? 0, received = 0;
        byte[] buffer = new byte[128 * 1024];
        while (true)
        {
            using var silence = new CancellationTokenSource(LongestSilence);
            int read = await from.ReadAsync(buffer, silence.Token).ConfigureAwait(false);
            if (read == 0) break;
            await to.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
            received += read;
            if (size > 0) report(received * 100 / size);
        }
        if (size > 0 && received != size) throw new InvalidDataException("the download stopped halfway");
    }
}

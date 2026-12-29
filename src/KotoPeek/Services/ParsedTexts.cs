using System.Collections.Concurrent;
using System.Text;

namespace KotoPeek.Services;

/// <summary>Splits texts into words in the background and remembers them.</summary>
public sealed class ParsedTexts
{
    private const int MostRemembered = 5000;

    private readonly IWordService _service;
    private readonly Action<string> _onError;
    private readonly ConcurrentDictionary<string, Token?[]> _known = new();
    private readonly List<string> _waiting = new();
    private bool _running;
    private string _lastError = "";

    public ParsedTexts(IWordService service, Action<string> onError) => (_service, _onError) = (service, onError);

    /// <summary>The word at each character, or null when the text wasn't split yet.</summary>
    public Token?[]? Get(string text) => _known.GetValueOrDefault(text);

    /// <summary>Like <see cref="Get"/>, but asks the website for texts that weren't split yet.</summary>
    /// <param name="urgent">Whether the user is waiting for this text.</param>
    public Token?[]? Request(string text, bool urgent)
    {
        if (_known.TryGetValue(text, out Token?[]? words)) return words;
        lock (_waiting)
        {
            if (urgent && _waiting.FirstOrDefault() != text)
            {
                _waiting.Remove(text);
                _waiting.Insert(0, text);
            }
            else if (!_waiting.Contains(text)) _waiting.Add(text);
            if (!_running)
            {
                _running = true;
                _ = Task.Run(RunAsync);
            }
        }
        return null;
    }

    public static bool IsJapanese(string text) => text.Any(c => c is >= '\u3040' and <= '\u30ff' or >= '\u3400' and <= '\u9fff');

    private async Task RunAsync()
    {
        while (true)
        {
            string[] batch;
            lock (_waiting)
            {
                batch = _waiting.Take(_service.MaxTexts).ToArray();
                if (batch.Length == 0)
                {
                    _running = false;
                    return;
                }
            }

            TimeSpan pause = _service.Interval;
            try
            {
                var joined = batch.Select(JoinLines).ToArray();
                IReadOnlyList<Token[]> results = await _service.ParseAsync(joined.Select(j => j.Text).ToArray()).ConfigureAwait(false);
                if (_known.Count > MostRemembered) _known.Clear();
                for (int i = 0; i < batch.Length; i++) _known[batch[i]] = ByCharacter(batch[i].Length, joined[i].Positions, results[i]);
                _lastError = "";
            }
            catch (Exception error)
            {
                if (error.Message != _lastError) _onError(error.Message);
                _lastError = error.Message;
                if ((error as ServiceException)?.RetryAfter is { } wait)
                {
                    await Task.Delay(wait).ConfigureAwait(false);
                    // Only the newest texts are still on screen
                    lock (_waiting) _waiting.RemoveRange(0, Math.Max(0, _waiting.Count - _service.MaxTexts));
                    continue;
                }
                foreach (string text in batch) _known[text] = new Token?[text.Length];
            }
            lock (_waiting) _waiting.RemoveAll(batch.Contains);
            await Task.Delay(pause).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Games cut long texts into lines, often in the middle of a word. This puts such lines together again.
    /// Also gives the position in the original text for each character.
    /// </summary>
    public static (string Text, int[] Positions) JoinLines(string text)
    {
        string[] lines = text.Split('\n', '^'); // ^ is a line break in Stardew Valley
        int longest = lines.Max(line => line.Length);
        var joined = new StringBuilder();
        var positions = new List<int>();
        int start = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            for (int j = 0; j < line.Length; j++)
            {
                joined.Append(line[j]);
                positions.Add(start + j);
            }
            start += line.Length + 1;
            if (i == lines.Length - 1) break;
            if (text[start - 1] == '\n' && IsCut(line, lines[i + 1], longest)) continue;
            joined.Append('\n');
            positions.Add(start - 1);
        }
        return (joined.ToString(), positions.ToArray());
    }

    /// <summary>Whether a line only ends because it is full, and not because its sentence or list item does.</summary>
    private static bool IsCut(string line, string next, int longest)
    {
        bool isFull = line.Length > 4 && line.Length >= longest * 0.75;
        return isFull && !"。！？!?…」".Contains(line[^1]) && next != "" && !char.IsWhiteSpace(next[0]);
    }

    private static Token?[] ByCharacter(int length, int[] positions, Token[] tokens)
    {
        var words = new Token?[length];
        foreach (Token token in tokens)
            for (int i = Math.Max(0, token.Start); i < Math.Min(token.End, positions.Length); i++) words[positions[i]] = token;
        return words;
    }
}

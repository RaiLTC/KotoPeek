using System.Net;

namespace KotoPeek.Tests.Fakes;

internal sealed class FakeVoicevox : HttpMessageHandler
{
    public bool IsClosed { get; set; }
    public List<string> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        if (IsClosed) throw new HttpRequestException("refused");
        string path = request.RequestUri!.ToString().Replace("http://127.0.0.1:50021", "");
        lock (Requests) Requests.Add(path);
        HttpContent content = new StringContent("{}");
        if (path == "/speakers") content = new StringContent("""
            [
              {"name":"四国めたん","styles":[{"name":"あまあま","id":0,"type":"talk"},{"name":"ノーマル","id":2,"type":"streaming_talk"}]},
              {"name":"青山龍星","styles":[{"name":"ノーマル","id":13}]},
              {"name":"新しい人","styles":[{"name":"ふつう","id":99,"type":"talk"}]},
              {"name":"歌う人","styles":[{"name":"ノーマル","id":3000,"type":"sing"}]}
            ]
            """);
        if (path.StartsWith("/synthesis", StringComparison.Ordinal))
            content = new ByteArrayContent(CreateSilence());
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }

    /// <summary>A WAV file with an extra part before the sound, like VOICEVOX can make.</summary>
    private static byte[] CreateSilence()
    {
        var wav = new MemoryStream();
        var writer = new BinaryWriter(wav);
        writer.Write("RIFF....WAVELIST"u8);
        writer.Write(2);
        writer.Write((short)0);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(24000);
        writer.Write(48000);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(8);
        writer.Write(new byte[8]);
        return wav.ToArray();
    }
}

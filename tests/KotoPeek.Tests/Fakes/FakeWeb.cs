using System.Net;

namespace KotoPeek.Tests.Fakes;

/// <summary>Gives made-up answers and remembers what was asked.</summary>
internal sealed class FakeWeb : HttpMessageHandler
{
    private readonly Dictionary<string, string> _answers = new();
    public Dictionary<string, HttpStatusCode> Status { get; } = new();
    public List<string> Requests { get; } = new();
    public List<string> Keys { get; } = new();

    public string this[string path]
    {
        set => _answers[path] = value;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        string path = request.RequestUri!.AbsolutePath.Replace("/api/v1/", "").Replace("/api/", "");
        string sent = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancel);
        lock (Requests)
        {
            Requests.Add($"{path} {sent}");
            Keys.Add(request.Headers.Authorization?.ToString() ?? "");
        }
        HttpStatusCode status = Status.GetValueOrDefault(path, HttpStatusCode.OK);
        return new HttpResponseMessage(status) { Content = new StringContent(_answers[path]) };
    }
}

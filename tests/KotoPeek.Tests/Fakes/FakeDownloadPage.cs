using System.Net;

namespace KotoPeek.Tests.Fakes;

/// <summary>Offers one new version of a dictionary.</summary>
internal sealed class FakeDownloadPage : HttpMessageHandler
{
    public string Revision { get; set; } = "";
    public string ZipUrl { get; set; } = TestDictionary.DownloadUrl;
    public byte[] Zip { get; set; } = Array.Empty<byte>();
    public bool Fails { get; set; }
    public List<string> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        lock (Requests) Requests.Add(request.RequestUri!.ToString());
        if (Fails) throw new HttpRequestException("offline");
        HttpContent content = request.RequestUri!.ToString().EndsWith(".json", StringComparison.Ordinal)
            ? new StringContent($"{{\"revision\":\"{Revision}\",\"downloadUrl\":\"{ZipUrl}\"}}")
            : new ByteArrayContent(Zip);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }
}

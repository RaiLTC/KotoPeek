using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace KotoPeek.Services;

/// <summary>Sends requests to one website. The address is fixed, so an API key only ever goes to the website it belongs to.</summary>
internal sealed class WebClient
{
    private static readonly TimeSpan RetrySoon = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RetryLater = TimeSpan.FromSeconds(30); // when the website asks for fewer requests
    private static readonly HttpMessageHandler SharedHandler = new SocketsHttpHandler { AllowAutoRedirect = false };

    private readonly string _name;
    private readonly HttpClient _http;

    public WebClient(string name, string address, AuthenticationHeaderValue? authorization, HttpMessageHandler? handler)
    {
        _name = name;
        _http = new HttpClient(handler ?? SharedHandler, disposeHandler: false)
        {
            BaseAddress = new Uri(address),
            Timeout = TimeSpan.FromSeconds(15)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KotoPeek/1.0");
        _http.DefaultRequestHeaders.Authorization = authorization;
    }

    public async Task<JsonElement> GetAsync(string path) =>
        ReadJson(await SendAsync(new HttpRequestMessage(HttpMethod.Get, path)).ConfigureAwait(false));

    public Task<byte[]> GetBytesAsync(string path) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, path), content => content.ReadAsByteArrayAsync());

    public async Task<JsonElement> PostAsync(string path, object? body) =>
        ReadJson(await SendAsync(PostRequest(path, body)).ConfigureAwait(false));

    /// <summary>For requests whose answer doesn't matter.</summary>
    public Task PostOnlyAsync(string path, object? body) => SendAsync(PostRequest(path, body));

    private static HttpRequestMessage PostRequest(string path, object? body) => new(HttpMethod.Post, path)
    {
        Content = new StringContent(body == null ? "" : JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
    };

    private Task<string> SendAsync(HttpRequestMessage request) => SendAsync(request, content => content.ReadAsStringAsync());

    private async Task<T> SendAsync<T>(HttpRequestMessage request, Func<HttpContent, Task<T>> read)
    {
        using (request)
        {
            try
            {
                using HttpResponseMessage response = await _http.SendAsync(request).ConfigureAwait(false);
                Check(response);
                return await read(response.Content).ConfigureAwait(false);
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
            {
                throw new ServiceException($"{_name} can't be reached right now", RetrySoon);
            }
        }
    }

    private void Check(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new ServiceException($"{_name} did not accept your API key");
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            TimeSpan wait = response.Headers.RetryAfter?.Delta ?? RetryLater;
            throw new ServiceException($"{_name} is getting too many requests, waiting a moment", wait);
        }
        if ((int)response.StatusCode >= 500) throw new ServiceException($"{_name} can't be reached right now", RetrySoon);
        throw new ServiceException($"{_name} could not do this (error {(int)response.StatusCode})");
    }

    private JsonElement ReadJson(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(text);
        }
        catch (JsonException)
        {
            throw new ServiceException($"{_name} sent an unreadable answer", RetrySoon);
        }
    }
}

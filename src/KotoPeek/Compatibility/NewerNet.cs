// The shared code is written for a newer .NET than the one inside the game. These are the few parts it is missing.
using System.Net;
using System.Security.Cryptography;

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}

namespace KotoPeek.Compatibility
{
    internal sealed class SocketsHttpHandler : HttpClientHandler
    {
        public TimeSpan ConnectTimeout { get; set; }
    }

    internal readonly struct Rune
    {
        public Rune(int value) => Value = value;
        public int Value { get; }
        public override string ToString() => Value is >= 0xD800 and <= 0xDFFF ? "\uFFFD" : char.ConvertFromUtf32(Value);
    }

    internal static class NewerNet
    {
        public static IEnumerable<Rune> EnumerateRunes(this string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (i + 1 < text.Length && char.IsSurrogatePair(text[i], text[i + 1]))
                    yield return new Rune(char.ConvertToUtf32(text[i], text[++i]));
                else yield return new Rune(text[i]);
            }
        }

        public static Task<string> ReadAsStringAsync(this HttpContent content, CancellationToken cancel) => content.ReadAsStringAsync();
        public static Task<byte[]> ReadAsByteArrayAsync(this HttpContent content, CancellationToken cancel) =>
            content.ReadAsByteArrayAsync();

        public static async Task<string> GetStringAsync(this HttpClient http, string address, CancellationToken cancel)
        {
            using HttpResponseMessage answer = await http.GetAsync(address, cancel).ConfigureAwait(false);
            answer.EnsureSuccessStatusCode();
            return await answer.Content.ReadAsStringAsync().ConfigureAwait(false);
        }

        public static T FirstOrDefault<T>(this IEnumerable<T> items, Func<T, bool> fits, T otherwise)
        {
            foreach (T item in items)
                if (fits(item)) return item;
            return otherwise;
        }

        extension(HttpRequestException error)
        {
            /// <summary>Only tells whether there was an answer at all: without one, there is an inner error.</summary>
            public HttpStatusCode? StatusCode => error.InnerException == null ? HttpStatusCode.InternalServerError : null;
        }

        extension(File)
        {
            public static void Move(string from, string to, bool overwrite)
            {
                if (overwrite && File.Exists(to)) File.Replace(from, to, null);
                else File.Move(from, to);
            }
        }

        extension(SHA256)
        {
            public static byte[] HashData(byte[] data)
            {
                using var sha = SHA256.Create();
                return sha.ComputeHash(data);
            }
        }

        extension(Convert)
        {
            public static string ToHexString(byte[] data) => BitConverter.ToString(data).Replace("-", "");
        }
    }
}

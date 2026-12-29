using System.Runtime.InteropServices;
using System.Text;

namespace KotoPeek.Settings;

/// <summary>
/// Encrypts text for a settings file with Windows' own data protection, so only this Windows account can read it.
/// The extra bytes make sure that a program which just tries to decrypt everything it finds gets nothing.
/// </summary>
public static class SecretText
{
    private const string Mark = "encrypted:";
    private const int NeverAskTheUser = 1;
    private static readonly byte[] Extra = Encoding.UTF8.GetBytes("JapaneseWordPopup API key");

    /// <summary>Gets what belongs in the file. It is empty when Windows can't encrypt, never the text itself.</summary>
    public static string ToFile(string text)
    {
        if (text == "" || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return text;
        byte[]? secret = Run(Encoding.UTF8.GetBytes(text), encrypt: true);
        return secret == null ? "" : Mark + Convert.ToBase64String(secret);
    }

    /// <summary>Gets the text back. Text that isn't encrypted yet stays as it is; what can't be decrypted becomes empty.</summary>
    public static string FromFile(string saved)
    {
        if (!saved.StartsWith(Mark, StringComparison.Ordinal)) return saved;
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "";
        try
        {
            byte[]? text = Run(Convert.FromBase64String(saved.Substring(Mark.Length)), encrypt: false);
            return text == null ? "" : Encoding.UTF8.GetString(text);
        }
        catch (FormatException)
        {
            return "";
        }
    }

    private static byte[]? Run(byte[] data, bool encrypt)
    {
        GCHandle dataPin = GCHandle.Alloc(data, GCHandleType.Pinned), extraPin = GCHandle.Alloc(Extra, GCHandleType.Pinned);
        Blob result = default;
        try
        {
            var input = new Blob { Size = data.Length, Data = dataPin.AddrOfPinnedObject() };
            var extra = new Blob { Size = Extra.Length, Data = extraPin.AddrOfPinnedObject() };
            bool done = encrypt
                ? CryptProtectData(ref input, null, ref extra, IntPtr.Zero, IntPtr.Zero, NeverAskTheUser, out result)
                : CryptUnprotectData(ref input, IntPtr.Zero, ref extra, IntPtr.Zero, IntPtr.Zero, NeverAskTheUser, out result);
            if (!done) return null;
            var bytes = new byte[result.Size];
            Marshal.Copy(result.Data, bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            dataPin.Free();
            extraPin.Free();
            if (result.Data != IntPtr.Zero) LocalFree(result.Data);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref Blob input,
        string? description,
        ref Blob extra,
        IntPtr reserved,
        IntPtr prompt,
        int flags,
        out Blob result);

    [DllImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref Blob input,
        IntPtr description,
        ref Blob extra,
        IntPtr reserved,
        IntPtr prompt,
        int flags,
        out Blob result);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}

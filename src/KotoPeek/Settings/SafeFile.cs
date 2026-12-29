namespace KotoPeek.Settings;

internal static class SafeFile
{
    /// <summary>Writes under another name first, so a crash can't leave half a file.</summary>
    public static void WriteAllText(string path, string text)
    {
        string unfinished = path + ".new";
        File.WriteAllText(unfinished, text);
        if (File.Exists(path)) File.Replace(unfinished, path, null);
        else File.Move(unfinished, path);
    }
}

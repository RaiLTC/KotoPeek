using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Word colors found in copied text. A state is null when the text has no color for it.</summary>
/// <remarks>
/// Understands the theme codes of Jiten Reader ("jtr:1…"), CSS for Jiten Reader and JPDB readers,
/// and three plain colors in the order new, learning, due.
/// </remarks>
public sealed record CopiedColors(SKColor? New, SKColor? Learning, SKColor? Due)
{
    private const string ThemeCode = "jtr:1";
    private const int LongestText = 200_000;

    // What a reader can color a word with, the most visible first
    private static readonly string[] Effects = { "text-colour", "underline", "background", "border", "shadow" };

    private static readonly Regex Comment = new(@"/\*.*?\*/", RegexOptions.Singleline);
    private static readonly Regex Rule = new(@"([^{}]+)\{([^{}]*)\}");
    private static readonly Regex StateSelector = new(@"^(?::where\()?\.(?:jiten|jpdb)-word(?:\[ajb\])?\.([a-z]+)\)?$");
    private static readonly Regex TextColor = new(@"(?:^|;)\s*color\s*:\s*([^;!]+)");
    private static readonly Regex Hex = new("#[0-9a-fA-F]+");
    private static readonly Regex Rgb = new(@"^rgba?\(\s*(\d{1,3})[\s,]+(\d{1,3})[\s,]+(\d{1,3})\b");

    /// <summary>Whether only some of the colors were found.</summary>
    public bool IsPartial => New == null || Learning == null || Due == null;

    /// <summary>Reads the colors, or returns null when there are none.</summary>
    public static CopiedColors? Read(string text)
    {
        text = text.Trim();
        if (text.Length > LongestText) return null;
        CopiedColors? found;
        if (text.StartsWith(ThemeCode, StringComparison.Ordinal)) found = ReadThemeCode(text[ThemeCode.Length..]);
        else found = text.Contains('{') ? ReadCss(text) : ReadList(text);
        return found is { New: null, Learning: null, Due: null } ? null : found;
    }

    /// <summary>Puts the colors that were found in place of those of another set.</summary>
    public WordColors Over(WordColors other, string name) =>
        other with { Name = name, New = New ?? other.New, Learning = Learning ?? other.Learning, Due = Due ?? other.Due };

    private static CopiedColors? ReadThemeCode(string code)
    {
        try
        {
            string padded = code.PadRight((code.Length + 3) / 4 * 4, '=');
            using JsonDocument json = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(padded)));
            JsonElement states = json.RootElement.GetProperty("states");
            return new CopiedColors(ColorOf(states, "new"), ColorOf(states, "young"), ColorOf(states, "due"));
        }
        catch (Exception error) when (error is FormatException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private static SKColor? ColorOf(JsonElement states, string state)
    {
        if (!states.TryGetProperty(state, out JsonElement style)) return null;
        JsonElement[] effects = style.GetProperty("effects").EnumerateArray().ToArray();
        return Effects
            .SelectMany(type => effects.Where(effect => effect.GetProperty("type").GetString() == type))
            .Select(effect => ReadColor(effect.GetProperty("colour").GetString() ?? ""))
            .FirstOrDefault(color => color != null);
    }

    private static CopiedColors ReadCss(string css)
    {
        var colors = new Dictionary<string, SKColor?>();
        foreach (Match rule in Rule.Matches(Comment.Replace(css, "")))
        {
            Match value = TextColor.Match(rule.Groups[2].Value);
            if (!value.Success || ReadColor(value.Groups[1].Value.Trim()) is not { } color) continue;
            foreach (string selector in rule.Groups[1].Value.Split(','))
            {
                Match state = StateSelector.Match(selector.Trim());
                if (state.Success) colors[state.Groups[1].Value] = color; // the last rule wins, as in a browser
            }
        }
        SKColor? Of(string state) => colors.GetValueOrDefault(state);
        return new CopiedColors(Of("new"), Of("young") ?? Of("learning"), Of("due"));
    }

    private static CopiedColors? ReadList(string text)
    {
        SKColor?[] colors = Hex.Matches(text).Select(match => ReadColor(match.Value)).ToArray();
        return colors.Length == 3 && colors.All(color => color != null)
            ? new CopiedColors(colors[0], colors[1], colors[2])
            : null;
    }

    /// <summary>Reads #rgb, #rrggbb and rgb(). How see-through a color is gets left out: it would make words hard to read.</summary>
    private static SKColor? ReadColor(string text)
    {
        Match rgb = Rgb.Match(text);
        if (rgb.Success)
        {
            byte Part(int i) => (byte)Math.Min(255, int.Parse(rgb.Groups[i].Value, CultureInfo.InvariantCulture));
            return new SKColor(Part(1), Part(2), Part(3));
        }

        if (!text.StartsWith('#')) return null;
        string digits = text[1..];
        if (digits.Length is 3 or 4) digits = string.Concat(digits.Select(digit => $"{digit}{digit}"));
        if (digits.Length is not (6 or 8)) return null;
        return uint.TryParse(digits[..6], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value)
            ? new SKColor(0xff000000 | value)
            : null;
    }
}

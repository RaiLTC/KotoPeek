using KotoPeek.Settings;
using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>The themes that can be picked. A game adds its own with <see cref="Add"/>.</summary>
public static class Themes
{
    public const string NormalName = "Normal";

    private static readonly List<ThemeChoice> Choices = new() { CreateNormal() };

    public static IReadOnlyList<ThemeChoice> All => Choices;

    /// <summary>Adds a theme, or replaces the one with the same name.</summary>
    public static void Add(ThemeChoice theme)
    {
        Choices.RemoveAll(choice => choice.Name == theme.Name);
        Choices.Add(theme);
    }

    public static bool Exists(string name) => Choices.Any(choice => choice.Name == name);

    /// <summary>The theme with this name, or the plain one when there is none.</summary>
    public static ThemeChoice Find(string name) => Choices.FirstOrDefault(choice => choice.Name == name) ?? Choices[0];

    public static Theme Get(string name, bool isDark) => isDark ? Find(name).Dark : Find(name).Light;

    /// <summary>The set of word colors that is picked in the settings.</summary>
    public static WordColors WordColorsOf(ModSettings settings)
    {
        if (settings.WordColors == ModSettings.ImportedPosition && settings.Imported is { } imported) return imported;
        IReadOnlyList<WordColors> sets = Find(settings.Theme).WordColors;
        return sets[Math.Clamp(settings.WordColors, 0, sets.Count - 1)];
    }

    private static ThemeChoice CreateNormal()
    {
        SKColor blue = SKColor.Parse("#2f6fd6"), darkBlue = SKColor.Parse("#2459b0");
        var light = new Theme
        {
            ButtonRadius = 5,
            InkLeft = 0.55f,
            Line = SKColor.Parse("#aeb6c1"),
            Outside = SKColor.Parse("#aeb6c1"),
            Head = SKColor.Parse("#e4e8ee"),
            Background = SKColor.Parse("#f6f7f9"),
            Box = SKColor.Parse("#e9ecf1"),
            Text = SKColor.Parse("#1d232b"),
            Muted = SKColor.Parse("#52606f"),
            Title = SKColor.Parse("#1f5fbf"),
            Rule = SKColor.Parse("#d3d8df"),
            Button = blue,
            ButtonLow = darkBlue,
            ButtonText = SKColors.White
        };
        var dark = new Theme
        {
            ButtonRadius = 5,
            Line = SKColor.Parse("#4a525d"),
            Outside = SKColor.Parse("#4a525d"),
            Head = SKColor.Parse("#2a2f36"),
            Background = SKColor.Parse("#1e2227"),
            Box = SKColor.Parse("#15181c"),
            Text = SKColor.Parse("#e6e9ed"),
            Muted = SKColor.Parse("#9aa6b4"),
            Title = SKColor.Parse("#8ab8ff"),
            Rule = SKColor.Parse("#363c45"),
            Button = blue,
            ButtonLow = darkBlue,
            ButtonText = SKColors.White
        };
        var wordColors = new[]
        {
            new WordColors("Classic", "#6cb6ff", "#7fe08f", "#ff7ba8"),
            new WordColors("Reef", "#35dcff", "#ffd92e", "#ff8468"),
            new WordColors("Deep sea", "#a9b4ff", "#4fe6b4", "#ffa63d")
        };
        return new ThemeChoice(NormalName, light, dark, wordColors, DefaultWordColors: 2);
    }
}

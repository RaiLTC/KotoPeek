using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>The box behind a word's frequency: green for common words, through yellow and red, to black for rare ones.</summary>
public static class FrequencyColors
{
    private static readonly SKColor DarkText = SKColor.Parse("#1a1a1e");

    /// <summary>The last place each color is for, most common words first.</summary>
    public static readonly IReadOnlyList<(int UpTo, SKColor Color)> Ranges = new[]
    {
        (5_000, SKColor.Parse("#2f7d3b")),
        (20_000, SKColor.Parse("#8cc152")),
        (40_000, SKColor.Parse("#f2d13d")),
        (80_000, SKColor.Parse("#ee8a33")),
        (100_000, SKColor.Parse("#a62f2b")),
        (int.MaxValue, SKColor.Parse("#0c0c0e"))
    };

    public static SKColor BoxOf(int frequency) => Ranges.First(range => frequency <= range.UpTo).Color;

    /// <summary>Dark or white, whichever is easier to read on this color.</summary>
    public static SKColor TextOn(SKColor box) => Contrast(DarkText, box) >= Contrast(SKColors.White, box) ? DarkText : SKColors.White;

    /// <summary>From 1 (the same color) to 21 (black on white). Text is readable from 4.5, as in the WCAG guidelines.</summary>
    public static double Contrast(SKColor a, SKColor b)
    {
        double x = Brightness(a), y = Brightness(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Brightness(SKColor color)
    {
        static double Linear(byte part) => part <= 10 ? part / 255.0 / 12.92 : Math.Pow((part / 255.0 + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(color.Red) + 0.7152 * Linear(color.Green) + 0.0722 * Linear(color.Blue);
    }
}

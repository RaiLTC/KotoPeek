using KotoPeek.Settings;
using SkiaSharp;

namespace KotoPeek.UI;

// Themes, colours, furigana and text size
public sealed partial class SettingsWindow
{
    private void LayOutAppearance(Page page)
    {
        Heading(page, "Appearance");
        Part(page, "Theme");
        page.Row(ThemeButtons());
        page.Y += 9;
        Part(page, "See-through");
        Switch(page, "see-through", Settings.SeeThrough, on => Settings.SeeThrough = on);
        if (HasService)
        {
            page.Y += 9;
            LayOutWordColors(page);
        }
        if (_actions.HasFurigana)
        {
            page.Y += 9;
            Part(page, "Furigana");
            Switch(page, "furigana", Settings.Furigana, on => Settings.Furigana = on);
        }
        page.Y += 9;
        Part(page, "Text size");
        LayOutTextSize(page);
    }

    private void LayOutWordColors(Page page)
    {
        Part(page, "Word colours");
        SKColor Ink(SKColor color) => Theme.Ink(color);
        RowButton SetButton(WordColors set, int position) =>
            Option($"colours {position}", set.Name, position == Settings.WordColors, () => Save(() => Settings.WordColors = position)) with
            {
                Dots = new[] { Theme.Background, Ink(set.New), Ink(set.Learning), Ink(set.Due) }
            };
        List<RowButton> sets = Themes.Find(Settings.Theme).WordColors.Select(SetButton).ToList();
        if (Settings.Imported is { } imported) sets.Add(SetButton(imported, ModSettings.ImportedPosition));
        page.Row(sets);

        page.Y += 6;
        WordColors picked = Themes.WordColorsOf(Settings);
        float x = 0;
        var sample = new[]
        {
            ("New", Ink(picked.New)),
            (" · ", Theme.Text),
            ("Learning", Ink(picked.Learning)),
            (" · ", Theme.Text),
            ("Due", Ink(picked.Due)),
            (" · Mastered", Theme.Text)
        };
        foreach (var (text, color) in sample)
        {
            page.Label(text, x, page.Y, 16, color);
            x += page.Measure(text, 16);
        }
        page.Y += 28;
        page.Row(new[] { new RowButton("import colours", "Import colours", Plain, ImportColors) });
        if (_colorNote == "") return;
        page.Y += 4;
        page.Text(_colorNote, Small, Theme.Muted);
    }

    private void ImportColors()
    {
        if (CopiedColors.Read(_actions.ReadClipboard()) is not { } copied)
        {
            _colorNote = "Copy a Jiten Reader theme code, reader CSS or three colours like #6cb6ff first, then press this button";
            return;
        }
        WordColors before = Themes.WordColorsOf(Settings);
        Save(() =>
        {
            Settings.Imported = copied.Over(before, "Imported");
            Settings.WordColors = ModSettings.ImportedPosition;
        });
        _colorNote = copied.IsPartial ? "Imported. Colours that weren't in there stayed the same" : "Colours imported";
    }

    /// <summary>The plain theme has a button for its light and its dark side. The others are switched with the button at the top.</summary>
    private IEnumerable<RowButton> ThemeButtons()
    {
        bool isPlain = Settings.Theme == Themes.NormalName;
        RowButton Pick(string label, string theme, bool dark, bool isPicked) =>
            Option($"theme {label}", label, isPicked, () => Save(() => (Settings.Theme, Settings.Dark) = (theme, dark)));

        yield return Pick(Themes.NormalName, Themes.NormalName, false, isPlain && !Settings.Dark);
        yield return Pick($"{Themes.NormalName} dark", Themes.NormalName, true, isPlain && Settings.Dark);
        foreach (string name in Themes.All.Select(theme => theme.Name).Where(name => name != Themes.NormalName))
            yield return Pick(name, name, !isPlain && Settings.Dark, Settings.Theme == name);
    }
}

namespace KotoPeek.UI;

// Themes, furigana and text size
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

using KotoPeek.Settings;

namespace KotoPeek.UI;

/// <summary>Opens instead of the pop-up while there is nothing to look words up in, such as right after installing.</summary>
public sealed class SetupWindow : Window
{
    private readonly string _missing;
    private readonly Action _openSettings;

    /// <param name="missing">What the player has to do.</param>
    public SetupWindow(ModSettings settings, Fonts fonts, string missing, Action openSettings) : base(settings, fonts) =>
        (_missing, _openSettings) = (missing, openSettings);

    protected override void LayOutHead(Page page, float height) =>
        page.Label("Almost ready", 0, height / 2 - 21 * 0.75f, 21, Theme.Text, bold: true);

    protected override void LayOut(Page page)
    {
        page.Text(_missing, 16, Theme.Text);
        page.Y += 9;
        page.Row(new[] { new RowButton("settings", "Open settings (F8)", Pressed, _openSettings) });
    }
}

using KotoPeek.Settings;

namespace KotoPeek.UI;

/// <summary>A short note without a heading.</summary>
public sealed class NoteWindow : Window
{
    private readonly string _text;

    public NoteWindow(ModSettings settings, Fonts fonts, string text) : base(settings, fonts) => _text = text;

    protected override bool HasHead => false;
    protected override void LayOutHead(Page page, float height) { }
    protected override void LayOut(Page page) => page.Text(_text, 16, Theme.Text);
}

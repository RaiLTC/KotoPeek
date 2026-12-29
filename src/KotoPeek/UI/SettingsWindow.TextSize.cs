using KotoPeek.Settings;
using SkiaSharp;

namespace KotoPeek.UI;

// The size, which can also be typed
public sealed partial class SettingsWindow
{
    private void LayOutTextSize(Page page)
    {
        var smaller = new RowButton("smaller", "−", Plain, () => Resize(Settings.TextSize - 1));
        float side = page.WidthOf(smaller), top = page.Y;
        page.Button(smaller, SKRect.Create(0, top, side, Page.ButtonHeight));
        var field = SKRect.Create(side + 7, top, 56, Page.ButtonHeight);
        bool typing = _typedSize != null;
        page.Button("size", field, new ButtonLook(Theme.Text, typing ? Theme.Title : Theme.Muted, Theme.Box), () => _typedSize ??= "");
        string shown = typing ? _typedSize + "|" : Settings.TextSize.ToString();
        page.Label(shown, field.MidX - page.Measure(shown, 16) / 2, field.MidY - 12, 16, Theme.Text);
        var larger = new RowButton("larger", "+", Plain, () => Resize(Settings.TextSize + 1));
        page.Button(larger, SKRect.Create(field.Right + 7, top, side, Page.ButtonHeight));
        string range = $"{ModSettings.SmallestText} to {ModSettings.LargestText}";
        page.Label(range, field.Right + 7 + side + 10, field.MidY - Small * 0.75f, Small, Theme.Muted);
        page.Y = top + Page.ButtonHeight;
    }

    public override void Type(char key)
    {
        if (_typedColor != null)
        {
            TypeColor(key);
            Changed = true;
        }
        if (_typedSize == null) return;
        if (key == '\b') _typedSize = _typedSize.Length > 0 ? _typedSize[..^1] : "";
        else if (key == '\r') FinishTyping();
        else if (char.IsDigit(key) && _typedSize.Length < 2) _typedSize += key;
        Changed = true;
    }

    public override void Click(float x, float y)
    {
        if (_typedSize != null && NameAt(x, y) != "size") FinishTyping();
        if (_typedColor != null && NameAt(x, y) != FieldName(_editedState)) FinishTypingColor();
        base.Click(x, y);
    }

    private void FinishTyping()
    {
        string? typed = _typedSize;
        _typedSize = null;
        Changed = true;
        if (int.TryParse(typed, out int size)) Resize(size);
    }

    private void Resize(int size) => Save(() => Settings.TextSize = Math.Clamp(size, ModSettings.SmallestText, ModSettings.LargestText));
}

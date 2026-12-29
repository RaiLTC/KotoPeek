using KotoPeek.Settings;
using SkiaSharp;

namespace KotoPeek.UI;

// The colors of words, and the set that the player makes
public sealed partial class SettingsWindow
{
    private const string CustomName = "Custom";
    private const int HexDigits = 6;

    private WordState _editedState = WordState.New;
    private string? _typedColor; // while the user types in the field of that state

    private void LayOutWordColors(Page page)
    {
        Part(page, "Word colours");
        RowButton SetButton(WordColors set, int position, Action pick) =>
            Option($"colours {position}", set.Name, position == Settings.WordColors, pick) with
            {
                Dots = new[] { Theme.Background, Theme.Ink(set.New), Theme.Ink(set.Learning), Theme.Ink(set.Due) }
            };
        IEnumerable<RowButton> sets = Themes.Find(Settings.Theme).WordColors.Select((set, i) =>
            SetButton(set, i, () => Save(() => Settings.WordColors = i)));
        WordColors custom = Settings.Custom ?? Themes.WordColorsOf(Settings) with { Name = CustomName };
        page.Row(sets.Append(SetButton(custom, ModSettings.CustomPosition, () => Use(custom))));

        page.Y += 6;
        if (Settings.WordColors == ModSettings.CustomPosition) LayOutCustomColors(page, custom);
        else LayOutSample(page, Themes.WordColorsOf(Settings));
    }

    private void LayOutSample(Page page, WordColors colors)
    {
        float x = 0;
        var sample = new[]
        {
            ("New", Theme.Ink(colors.New)),
            (" · ", Theme.Text),
            ("Learning", Theme.Ink(colors.Learning)),
            (" · ", Theme.Text),
            ("Due", Theme.Ink(colors.Due)),
            (" · Mastered", Theme.Text)
        };
        foreach (var (text, color) in sample)
        {
            page.Label(text, x, page.Y, 16, color);
            x += page.Measure(text, 16);
        }
        page.Y += 24;
    }

    /// <summary>A field for the color of each state, three in a row.</summary>
    private void LayOutCustomColors(Page page, WordColors colors)
    {
        const int columns = 3;
        const float gap = 7, labelHeight = 24, rowHeight = labelHeight + Page.ButtonHeight + gap;
        float width = (page.Width + gap) / columns - gap, top = page.Y;
        SKRect FieldAt(int i) =>
            SKRect.Create(i % columns * (width + gap), top + i / columns * rowHeight + labelHeight, width, Page.ButtonHeight);

        WordState[] states = { WordState.New, WordState.Learning, WordState.Due, WordState.Mature, WordState.Mastered };
        for (int i = 0; i < states.Length; i++)
        {
            SKRect field = FieldAt(i);
            SKColor? color = colors.Of(states[i]);
            page.Label(states[i].ToString(), field.Left, field.Top - labelHeight, 16, color is { } own ? Theme.Ink(own) : Theme.Text);
            LayOutColorField(page, states[i], color, field);
        }
        SKRect last = FieldAt(states.Length);
        page.Button(new RowButton("import colours", "Import colours", Plain, ImportColors), last);
        page.Y = last.Bottom;
        if (_colorNote == "") return;
        page.Y += 4;
        page.Text(_colorNote, Small, Theme.Muted);
    }

    private void LayOutColorField(Page page, WordState state, SKColor? color, SKRect field)
    {
        bool typing = _typedColor != null && state == _editedState;
        var look = new ButtonLook(Theme.Text, typing ? Theme.Title : Theme.Muted, Theme.Box);
        page.Button(FieldName(state), field, look, () =>
        {
            if (!typing) (_editedState, _typedColor) = (state, "");
        });
        string shown = typing ? $"#{_typedColor}|" : color is { } own ? $"#{Hex(own)}" : "None";
        SKColor ink = typing || color != null ? Theme.Text : Theme.Muted;
        page.Label(shown, field.MidX - page.Measure(shown, 16) / 2, field.MidY - 12, 16, ink);
    }

    private static string FieldName(WordState state) => $"colour {state}";

    private static string Hex(SKColor color) => color.ToString()[^HexDigits..];

    private void TypeColor(char key)
    {
        if (key == '\b') _typedColor = _typedColor!.Length > 0 ? _typedColor[..^1] : "";
        else if (key == '\r')
        {
            if (_typedColor == "") RemoveColor();
            FinishTypingColor();
        }
        else if (Uri.IsHexDigit(key) && _typedColor!.Length < HexDigits) _typedColor += key;
        if (_typedColor?.Length == HexDigits) FinishTypingColor();
    }

    private void FinishTypingColor()
    {
        string typed = _typedColor ?? "";
        _typedColor = null;
        Changed = true;
        if (typed.Length == HexDigits && SKColor.TryParse(typed, out SKColor color)) Paint(color);
    }

    /// <summary>Gives the state whose field was clicked this color.</summary>
    private void Paint(SKColor color)
    {
        WordColors colors = Themes.WordColorsOf(Settings);
        Use(_editedState switch
        {
            WordState.New => colors with { New = color },
            WordState.Learning => colors with { Learning = color },
            WordState.Due => colors with { Due = color },
            WordState.Mature => colors with { Mature = color },
            _ => colors with { Mastered = color }
        });
    }

    /// <summary>Mature and mastered words can go back to the game's own color.</summary>
    private void RemoveColor()
    {
        WordColors colors = Themes.WordColorsOf(Settings);
        if (_editedState == WordState.Mature) Use(colors with { Mature = null });
        if (_editedState == WordState.Mastered) Use(colors with { Mastered = null });
    }

    private void ImportColors()
    {
        if (CopiedColors.Read(_actions.ReadClipboard()) is not { } copied)
        {
            _colorNote = "Copy a Jiten Reader theme code, reader CSS or three colours like #6cb6ff first, then press this button";
            return;
        }
        Use(copied.Over(Themes.WordColorsOf(Settings), CustomName));
        _colorNote = copied.IsPartial ? "Imported. Colours that weren't in there stayed the same" : "Colours imported";
    }

    private void Use(WordColors custom)
    {
        _colorNote = "";
        Save(() => (Settings.Custom, Settings.WordColors) = (custom, ModSettings.CustomPosition));
    }
}

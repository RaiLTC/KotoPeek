using KotoPeek.Lookup;
using KotoPeek.Settings;
using KotoPeek.Voice;
using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>The window with the mod's settings.</summary>
public sealed partial class SettingsWindow : Window
{
    private const float Small = 13.5f;
    private static readonly string[] Services = { ModSettings.NoService, ModSettings.Jiten, ModSettings.Jpdb };

    // A cup with a handle and steam. The font has no emoji
    private static readonly SKPath Coffee = SKPath.ParseSvgPathData(
        "M1.5 6H12V7H13A2.5 2.5 0 0 1 13 12H11.6A4 4 0 0 1 8 14H5.5A4 4 0 0 1 1.5 10ZM12 8.4V10.6H13A1.1 1.1 0 0 0 13 8.4Z" +
        "M4 0.8H5.3V4.4H4ZM6.6 0.8H7.9V4.4H6.6ZM9.2 0.8H10.5V4.4H9.2ZM1 14.8H12.5V16H1Z");

    private readonly DictionaryUpdates _updates;
    private readonly Voicevox _voicevox;
    private readonly ISpeaker _speaker;
    private readonly SettingsActions _actions;
    private readonly HashSet<string> _openFolders = new();
    private readonly Dictionary<bool, IReadOnlyList<string>> _voices = new();
    private string _note = "", _voiceNote = "", _colorNote = "";
    private int _checks;
    private string? _typedSize; // while the user types in the field

    public SettingsWindow(
        ModSettings settings,
        Fonts fonts,
        DictionaryUpdates updates,
        Voicevox voicevox,
        ISpeaker speaker,
        SettingsActions actions)
        : base(settings, fonts)
    {
        (_updates, _voicevox, _speaker, _actions) = (updates, voicevox, speaker, actions);
        _updates.OnChange = () => Arrived.Enqueue(() => { }); // draws the window again
    }

    /// <summary>Whether the next key that is pressed becomes the pop-up key.</summary>
    public bool IsPickingKey { get; private set; }

    private bool UsesJpdb => Settings.Service == ModSettings.Jpdb;
    private bool HasService => Settings.Service != ModSettings.NoService;

    /// <param name="key">The name of the new pop-up key, or null to keep the old one.</param>
    public void PickKey(string? key) => Arrived.Enqueue(() =>
    {
        IsPickingKey = false;
        if (key != null) Save(() => Settings.PopupKey = key);
    });

    protected override void LayOutHead(Page page, float height)
    {
        page.Label("Settings", 0, height / 2 - 21 * 0.75f, 21, Theme.Text, bold: true);
        if (_actions.OpenSupport is not { } openSupport) return;
        const string label = "Buy me";
        const float size = 13, padding = 12, gap = 6;
        float labelWidth = page.Measure(label, size, bold: true), width = padding + labelWidth + gap + IconSize + padding;
        var bounds = SKRect.Create(LookButtonLeft(page) - 8 - width, (height - 32) / 2, width, 32);
        page.Button("support", bounds, Plain, openSupport);
        page.Label(label, bounds.Left + padding, bounds.MidY - size * 0.75f, size, Plain.Text, bold: true);
        DrawIcon(page, Coffee, bounds.Right - padding - IconSize, bounds.MidY - IconSize / 2 - 0.5f, Plain.Text);
    }

    protected override void LayOut(Page page)
    {
        LayOutAppearance(page);
        page.Separator(Theme.Rule);

        Heading(page, "Words");
        LayOutService(page);
        page.Y += 9;
        LayOutDictionaries(page);
        if (HasService)
        {
            page.Y += 9;
            LayOutKey(page);
            page.Y += 9;
            LayOutGrading(page);
        }
        page.Separator(Theme.Rule);
        LayOutVoice(page);
        page.Separator(Theme.Rule);

        Heading(page, "Pop-up key");
        string keyLabel = IsPickingKey ? "Press any key…" : Settings.PopupKey;
        page.Row(new[] { new RowButton("key", keyLabel, IsPickingKey ? Pressed : Plain, () => IsPickingKey = !IsPickingKey) });
        page.Separator(Theme.Rule);

        string popupKey = Settings.PopupKey.ToUpperInvariant();
        var hints = new[]
        {
            $"Holding {popupKey} over a word opens the mod's pop-up",
            $"{popupKey} + Click and hold over text to select words / sentences to play through VOICEVOX"
        };
        foreach (string hint in hints)
        {
            page.Label("•", 2, page.Y, Small, Theme.Muted);
            page.Text(hint, Small, Theme.Muted, indent: 16);
        }
        page.Y += 9;
        page.Row(new[] { new RowButton("close", "Close", Plain, _actions.Close) });
    }

    private void Heading(Page page, string text)
    {
        page.Text(text, 16, Theme.Title, bold: true);
        page.Y += 5;
    }

    /// <summary>The name of one setting under a heading.</summary>
    private void Part(Page page, string text)
    {
        page.Text(text, 16, Theme.Text);
        page.Y += 5;
    }

    private RowButton Option(string name, string label, bool picked, Action onClick) => new(name, label, picked ? Pressed : Plain, onClick);

    private RowButton[] OnAndOff(string name, bool on, Action<bool> set) => new[]
    {
        Option($"{name} on", "On", on, () => Save(() => set(true))),
        Option($"{name} off", "Off", !on, () => Save(() => set(false)))
    };

    private void Switch(Page page, string name, bool on, Action<bool> set) => page.Row(OnAndOff(name, on, set));

    /// <summary>A switch that belongs to the setting above it: its name and buttons are on one line, a bit to the right.</summary>
    private void SwitchLine(Page page, string label, string name, bool on, Action<bool> set)
    {
        const float indent = 14, gap = 7;
        float top = page.Y, x = page.Width;
        page.Add(canvas =>
        {
            using var paint = new SKPaint { Color = Theme.Rule };
            canvas.DrawRect(SKRect.Create(3, top, 2, Page.ButtonHeight), paint);
        });
        page.Label(label, indent, top + Page.ButtonHeight / 2 - 12, 16, Theme.Text);
        foreach (RowButton button in Enumerable.Reverse(OnAndOff(name, on, set)))
        {
            float width = page.WidthOf(button);
            page.Button(button, SKRect.Create(x - width, top, width, Page.ButtonHeight));
            x -= width + gap;
        }
        page.Y = top + Page.ButtonHeight;
    }

    /// <summary>JPDB gives such words no color, and rates them like any other.</summary>
    private bool HasRedundant => Settings.Service == ModSettings.Jiten;

    private void Save(Action change)
    {
        change();
        Settings.Save();
    }
}

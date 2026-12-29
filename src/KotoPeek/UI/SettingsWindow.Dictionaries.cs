using KotoPeek.Lookup;
using SkiaSharp;

namespace KotoPeek.UI;

// The player's dictionaries and their updates
public sealed partial class SettingsWindow
{
    private void LayOutDictionaries(Page page)
    {
        Part(page, "Dictionaries");
        bool hasNews = _updates.IsBusy || _updates.Lines.Count == 0 || !_updates.Status.EndsWith("installed", StringComparison.Ordinal);
        if (hasNews) page.Text(_updates.Status, Small, Theme.Muted);
        foreach (var kind in _updates.Lines.GroupBy(line => IsKotonohate(line) ? Dictionaries.Kotonohate : line.ZipPath))
        {
            DictionaryUpdates.Line[] lines = kind.ToArray();
            if (lines.Length == 1) LayOutDictionary(page, lines[0], lines[0].Name, 0);
            else LayOutFolder(page, kind.Key, lines);
        }
        if (_updates.Lines.Count > 0 && !_updates.Lines.Any(line => line.IsOn))
        {
            string effect = HasService ? "" : ", so there is nothing to look words up in";
            page.Text($"All dictionaries are off{effect}", Small, Theme.Muted);
        }
        page.Y += 9;
        if (_updates.IsBusy) return;
        var buttons = new List<RowButton>
        {
            new("folder", "Open folder", Plain, _actions.OpenFolder),
            new("reload", "Read again", Plain, () => _ = _updates.ReloadAsync())
        };
        if (_updates.Lines.Count > 0) buttons.Insert(0, UpdateButton());
        page.Row(buttons);
    }

    private RowButton UpdateButton()
    {
        int count = _updates.Lines.Count(line => line.HasUpdate);
        if (count == 0) return new RowButton("check", "Check for updates", Plain, () => _ = _updates.CheckAsync());
        return new RowButton("update", count > 1 ? "Update all" : "Update", Pressed, () => _ = _updates.UpdateAsync());
    }

    private static bool IsKotonohate(DictionaryUpdates.Line line) =>
        line.Name.StartsWith(Dictionaries.Kotonohate, StringComparison.Ordinal);

    /// <summary>Dictionaries of the same kind are one line, which opens when it is clicked.</summary>
    private void LayOutFolder(Page page, string name, DictionaryUpdates.Line[] lines)
    {
        bool open = _openFolders.Contains(name);
        float top = page.Y;
        string[] versions = lines.Select(VersionOf).Distinct().ToArray();
        int updates = lines.Count(line => line.HasUpdate), off = lines.Count(line => !line.IsOn);
        page.Label(open ? "▾" : "▸", 0, top + 1, 16, Theme.Muted);
        page.Label(name, 20, top, 16, Theme.Text);
        var facts = new List<string> { $"{lines.Length} dictionaries" };
        if (off > 0) facts.Add($"{off} off");
        if (versions.Length == 1) facts.Add($"version {versions[0]}");
        if (updates > 0) facts.Add($"{updates} can be updated");
        page.Label(string.Join(", ", facts), 20, top + 23, Small, Theme.Muted);
        page.Buttons.Add(new ClickArea($"fold {name}", SKRect.Create(0, top, page.Width, 46), () =>
        {
            if (!_openFolders.Remove(name)) _openFolders.Add(name);
        }));
        page.Y = top + 48;
        if (!open) return;
        float start = page.Y;
        foreach (DictionaryUpdates.Line line in lines)
        {
            string contents = line.Details.Split(',')[0];
            LayOutDictionary(page, line, $"{line.Name.Replace(name, "").Trim()} · {contents}", 24);
        }
        float end = page.Y;
        SKColor rule = Theme.Rule;
        page.Add(canvas =>
        {
            using var paint = new SKPaint { Color = rule };
            canvas.DrawRect(7, start, 2, end - start, paint);
        });
    }

    // "Words, version 2026.12.27", and after a check what was found on the next line
    private static string VersionOf(DictionaryUpdates.Line line) =>
        line.Details.Split('\n')[0].Split(new[] { "version " }, StringSplitOptions.None)[^1];

    private void LayOutDictionary(Page page, DictionaryUpdates.Line line, string name, float left)
    {
        float top = page.Y, space = page.Width - left;
        float switchWidth = page.WidthOf(new RowButton("", "Off", Plain, () => { })); // the wider one, so they line up
        RowButton onOff = Option($"use {line.ZipPath}", line.IsOn ? "On" : "Off", line.IsOn, () => Use(line, !line.IsOn));
        page.Button(onOff, SKRect.Create(page.Width - switchWidth, top + 6, switchWidth, 30));
        space -= switchWidth + 8;
        if (line.HasUpdate && !_updates.IsBusy)
        {
            var button = new RowButton($"update {line.ZipPath}", "Update", Plain, () => _ = _updates.UpdateAsync(line.ZipPath));
            float width = page.WidthOf(button);
            page.Button(button, SKRect.Create(left + space - width, top + 6, width, 30));
            space -= width + 8;
        }
        page.Label(page.Shorten(name, 16, space), left, top, 16, line.IsOn ? Theme.Text : Theme.Muted);
        page.Y = top + 23;
        string found = string.Join("\n", line.Details.Split('\n').Skip(1));
        page.Text($"Version {VersionOf(line)}{(found == "" ? "" : "\n" + found)}", Small, Theme.Muted, indent: left);
        page.Y += 4;
    }

    private void Use(DictionaryUpdates.Line line, bool on) =>
        Save(() =>
        {
            string[] off = Settings.DictionariesOff;
            Settings.DictionariesOff = (on ? off.Except(line.Ids) : off.Union(line.Ids)).ToArray();
        });
}

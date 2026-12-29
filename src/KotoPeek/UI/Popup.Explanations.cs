using KotoPeek.Lookup;
using SkiaSharp;

namespace KotoPeek.UI;

// What the dictionaries and the website say about the word and its kanji
public sealed partial class Popup
{
    private void LayOutWord(Page page)
    {
        WordResult? picked = null;
        if (_lookup is { Words.Count: > 0 })
        {
            bool isServicePicked = HasService && Settings.WordButton == ServiceButton;
            if (!isServicePicked) picked = _lookup.Words.FirstOrDefault(w => w.Dictionary.Id == Settings.WordButton) ?? _lookup.Words[0];
            List<RowButton> buttons = _lookup.Words
                .Select(w => WordChoice(w.Dictionary.Id, w.Dictionary.Label, ColorOf(w.Dictionary), w == picked))
                .ToList();
            if (HasService) buttons.Add(WordChoice(ServiceButton, _service.Name, SKColor.Parse(_service.Color), isServicePicked));
            page.Row(buttons);
            page.Y += 9;
        }

        if (picked == null)
        {
            for (int i = 0; i < _word!.Meanings.Count; i++)
            {
                page.Label($"{i + 1}.", 0, page.Y, 16, Theme.Text);
                page.Text(_word.Meanings[i], 16, Theme.Text, indent: _word.Meanings.Count > 9 ? 30 : 22);
            }
            if (_problem != "") page.Text(_problem, 13.5f, Theme.Muted);
            else if (_lookup is { Words.Count: 0 } && _dictionaries.InUse.Count > 0)
                page.Text("Not in your dictionaries", 13.5f, Theme.Muted);
            else if (_lookup == null && _word.Meanings.Count == 0) page.Text("Loading…", 13.5f, Theme.Muted);
            return;
        }
        for (int i = 0; i < picked.Entries.Count; i++)
        {
            WordEntry entry = picked.Entries[i];
            if (i > 0) page.Y += 6;
            // The word itself is only shown when it is not clear which one an explanation belongs to
            if (picked.ByReading || picked.Entries.Count > 1) page.Text(entry.Head, 16, Theme.Title, bold: true);
            page.Text(entry.Text, 16, Theme.Text);
            if (entry.Facts != "") page.Text(entry.Facts, 13.5f, Theme.Muted);
        }
    }

    private RowButton WordChoice(string id, string label, SKColor color, bool isPicked) =>
        Choice("word", id, label, color, isPicked, picked => Settings.WordButton = picked);

    private RowButton KanjiChoice(DictionaryInfo dictionary, bool isPicked) =>
        Choice("kanji", dictionary.Id, dictionary.Label, ColorOf(dictionary), isPicked, picked => Settings.KanjiButton = picked);

    private RowButton CharacterButton(string character, bool isOpen)
    {
        ButtonLook look = isOpen ? Pressed : new ButtonLook(Theme.Text, Theme.Muted);
        return new RowButton($"character {character}", character, look, () => _openKanji = isOpen ? null : character, 19);
    }

    private void LayOutKanji(Page page)
    {
        KanjiResult picked = _lookup!.Kanji.FirstOrDefault(k => k.Dictionary.Id == Settings.KanjiButton) ?? _lookup.Kanji[0];
        KanjiEntry? open = picked.Characters.FirstOrDefault(k => k.Char == _openKanji);
        IEnumerable<RowButton> dictionaries = _lookup.Kanji.Select(kanji => KanjiChoice(kanji.Dictionary, kanji == picked));
        page.Row(dictionaries.Concat(picked.Characters.Select(kanji => CharacterButton(kanji.Char, kanji == open))));
        if (open == null) return;
        page.Y += 9;
        page.Text(open.Readings, 16, Theme.Text);
        if (open.Details != "") page.Text(open.Details, 13.5f, Theme.Muted);
        page.Text(open.Text, 16, Theme.Text);
    }

    private RowButton Choice(string kind, string id, string label, SKColor color, bool pressed, Action<string> pick) =>
        new($"{kind} {id}", label, pressed ? new ButtonLook(SKColors.White, color, color, Low(color)) : Plain, () =>
        {
            pick(id);
            Settings.Save();
        });

    private static SKColor Low(SKColor color) => new((byte)(color.Red * 0.78f), (byte)(color.Green * 0.78f), (byte)(color.Blue * 0.78f));
}

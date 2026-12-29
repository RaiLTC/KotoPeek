using KotoPeek.Services;

namespace KotoPeek.UI;

// The website, its API key, and grading
public sealed partial class SettingsWindow
{
    private string Key
    {
        get => UsesJpdb ? Settings.JpdbApiKey : Settings.JitenApiKey;
        set
        {
            if (UsesJpdb) Settings.JpdbApiKey = value;
            else Settings.JitenApiKey = value;
        }
    }

    private void LayOutService(Page page)
    {
        Part(page, "Service");
        page.Row(Services.Select(name => Option(
            $"service {name}",
            name,
            Settings.Service == name,
            () => Change(() => Settings.Service = name))));
    }

    private void LayOutKey(Page page)
    {
        Part(page, $"{Settings.Service} API key");
        // The key itself is never shown, so it can't end up in a screenshot
        page.Text(_note != "" ? _note : KeyStatus(), Small, Theme.Muted);
        page.Y += 5;
        var buttons = new List<RowButton> { new("paste", "Paste key", Plain, Paste) };
        if (Key != "") buttons.Add(new("remove", "Remove key", Plain, () => Change(() => Key = "")));
        page.Row(buttons);
    }

    private void LayOutGrading(Page page)
    {
        Part(page, "Grading");
        page.Row(new[]
        {
            Option("grades 4", "4 buttons", !Settings.TwoGrades, () => Save(() => Settings.TwoGrades = false)),
            Option("grades 2", "2 buttons", Settings.TwoGrades, () => Save(() => Settings.TwoGrades = true))
        });
        if (!HasRedundant) return;
        page.Y += 7;
        SwitchLine(page, "Colour redundant words", "colour redundant", Settings.ColorRedundant, on => Settings.ColorRedundant = on);
        page.Y += 7;
        SwitchLine(page, "Grade redundant words", "grade redundant", Settings.GradeRedundant, on => Settings.GradeRedundant = on);
    }

    private string KeyStatus()
    {
        if (Key != "") return "API key saved";
        return UsesJpdb ? "JPDB doesn't work without a key" : "Without a key there are no word colours and ratings";
    }

    private void Paste()
    {
        string copied = _actions.ReadClipboard().Trim();
        // Keys are one short word. Anything else was copied by accident and shouldn't be saved or sent.
        bool isKey = copied.Length is >= 8 and <= 200 && copied.All(c => c is > ' ' and <= '~');
        if (!isKey) _note = "Copy your API key first, then press this button";
        else Change(() => Key = copied);
    }

    private void Change(Action change)
    {
        Save(change);
        IWordService service = _actions.Connect();
        int check = ++_checks;
        _note = "";
        if (!HasService || Key == "") return;

        _note = "Checking the key…";
        void Show(string note) // unless something else was changed in the meantime
        {
            if (check == _checks) _note = note;
        }
        Run(async () =>
        {
            await service.ParseAsync(new[] { "本" }).ConfigureAwait(false);
            Arrived.Enqueue(() => Show("API key saved"));
        }, Show);
    }
}

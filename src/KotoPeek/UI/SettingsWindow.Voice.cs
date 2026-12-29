using KotoPeek.Settings;
using SkiaSharp;

namespace KotoPeek.UI;

// VOICEVOX
public sealed partial class SettingsWindow
{
    private void LayOutVoice(Page page)
    {
        Heading(page, "Voice (VOICEVOX)");
        page.Text(_voiceNote != "" ? _voiceNote : "Only works while VOICEVOX is installed and open", Small, Theme.Muted);
        page.Y += 5;
        foreach (bool male in new[] { true, false })
        {
            string which = male ? "male" : "female", name = male ? Settings.MaleVoice : Settings.FemaleVoice;
            IReadOnlyList<SKRect> places = page.Row(new[]
            {
                Option($"voice {which}", male ? "♂ Male" : "♀ Female", Settings.VoiceIsMale == male, () =>
                {
                    Save(() => Settings.VoiceIsMale = male);
                    Listen();
                }),
                new RowButton($"voices {which}", $"{name}  ▾", Plain, () => ShowVoices(male))
            });
            if (_voices.TryGetValue(male, out IReadOnlyList<string>? all))
            {
                ShowList($"voices {which}", places[1], false, false, all.Select(voice =>
                    (voice, voice == name, (Action)(() => PickVoice(male, voice)))).ToArray());
            }
            page.Y += 9;
        }
        RowButton Random(string name, string label, RandomVoice kind) =>
            Option(name, label, Settings.Random == kind, () => Save(
                () => Settings.Random = Settings.Random == kind ? RandomVoice.Off : kind));
        page.Row(new[]
        {
            Random("random any", "Random", RandomVoice.Any),
            Random("random character", "Random per character", RandomVoice.PerCharacter)
        });
        page.Y += 9;
        page.Row(new RowButton[]
        {
            new("quieter", "−", Plain, () => ChangeVolume(-10)),
            new("volume", $"Volume {Settings.VoiceVolume}%", Plain, Listen),
            new("louder", "+", Plain, () => ChangeVolume(10))
        });
    }

    private void Listen()
    {
        _voiceNote = "";
        _speaker.Speak("こんにちは。よろしくお願いします。", problem => Arrived.Enqueue(() => _voiceNote = problem));
    }

    private void ShowVoices(bool male) => Run(async () =>
    {
        IReadOnlyList<string> all = await _voicevox.CharactersAsync(male).ConfigureAwait(false);
        Arrived.Enqueue(() =>
        {
            _voiceNote = "";
            _voices[male] = all;
            OpenList($"voices {(male ? "male" : "female")}");
        });
    }, _ => _voiceNote = "VOICEVOX has to be installed and open to choose a voice");

    private void PickVoice(bool male, string voice)
    {
        Save(() =>
        {
            if (male) Settings.MaleVoice = voice;
            else Settings.FemaleVoice = voice;
            Settings.VoiceIsMale = male;
        });
        Listen();
    }

    private void ChangeVolume(int by)
    {
        Save(() => Settings.VoiceVolume = Math.Clamp(Settings.VoiceVolume + by, 0, 100));
        Listen();
    }
}

using System.Collections.Concurrent;
using KotoPeek.Services;
using KotoPeek.Settings;
using KotoPeek.Voice;

namespace KotoPeek.Hosting;

/// <summary>Plays text with VOICEVOX. The next sentence is made while the current one is heard.</summary>
internal sealed class VoicePlayer : ISpeaker
{
    private readonly Voicevox _voicevox;
    private readonly ModSettings _settings;
    private readonly CharacterVoices _voices;
    private readonly IGameSound _sound;
    private ConcurrentQueue<Sound> _ready = new();
    private CancellationTokenSource _cancel = new();

    public VoicePlayer(Voicevox voicevox, ModSettings settings, CharacterVoices voices, IGameSound sound) =>
        (_voicevox, _settings, _voices, _sound) = (voicevox, settings, voices, sound);

    /// <summary>Who says the text that is on screen, or "" for texts that nobody says.</summary>
    public string Speaker { get; set; } = "";

    public bool CanSpeak => _voicevox.IsOpen;

    public void Speak(string text, Action<string> onProblem)
    {
        Task<string> voice = _voices.PickAsync(Speaker); // the same for all sentences
        Start(Voicevox.SentencesOf(text).Select(Prepare), onProblem);

        Func<CancellationToken, Task<Sound>> Prepare(string sentence) =>
            async cancel => await _voicevox.SpeakAsync(sentence, await voice.ConfigureAwait(false), cancel).ConfigureAwait(false);
    }

    public void Speak(Word word, Action<string> onProblem)
    {
        Task<string> voice = _voices.PickAsync(Speaker);
        Start(new[] { Prepare }, onProblem);

        async Task<Sound> Prepare(CancellationToken cancel) =>
            await _voicevox.SpeakAsync(word, await voice.ConfigureAwait(false), cancel).ConfigureAwait(false);
    }

    public void Play(Func<Task<Sound>> load, Action<string> onProblem) =>
        Start(new Func<CancellationToken, Task<Sound>>[] { _ => load() }, onProblem);

    /// <summary>Call it once per frame.</summary>
    public void Update()
    {
        if (_sound.IsPlaying || !_ready.TryDequeue(out Sound? next)) return;
        _sound.Play(next, Math.Clamp(_settings.VoiceVolume / 100f, 0, 1));
    }

    public void Stop()
    {
        _cancel.Cancel();
        _cancel = new CancellationTokenSource();
        _ready = new ConcurrentQueue<Sound>();
        _sound.Stop();
    }

    private void Start(IEnumerable<Func<CancellationToken, Task<Sound>>> parts, Action<string> onProblem)
    {
        Stop();
        CancellationToken cancel = _cancel.Token;
        ConcurrentQueue<Sound> ready = _ready;
        Task.Run(async () =>
        {
            try
            {
                foreach (var load in parts) ready.Enqueue(await load(cancel).ConfigureAwait(false));
            }
            catch (Exception) when (cancel.IsCancellationRequested) { }
            catch (Exception error)
            {
                bool isClosed = error is HttpRequestException { InnerException: not null } or OperationCanceledException;
                onProblem(isClosed ? "VOICEVOX has to be installed and open to hear this" : error.Message);
            }
        });
    }
}

using KotoPeek.Hosting;
using KotoPeek.Voice;
using UnityEngine;

namespace KotoPeek.Unity;

public sealed class UnitySound : IGameSound, IDisposable
{
    private readonly AudioSource _source;
    private AudioClip? _clip;

    public UnitySound(GameObject parent)
    {
        _source = parent.AddComponent<AudioSource>();
        _source.spatialBlend = 0;
        _source.playOnAwake = false;
        _source.ignoreListenerPause = true;
    }

    public bool IsPlaying => _source.isPlaying;

    public void Play(Sound sound, float volume)
    {
        Stop();
        var samples = new float[sound.Samples.Length / 2];
        if (samples.Length < sound.Channels) return;
        for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(sound.Samples, i * 2) / 32768f;

        _clip = AudioClip.Create("KotoPeek", samples.Length / sound.Channels, sound.Channels, sound.Rate, false);
        _clip.SetData(samples, 0);
        _source.clip = _clip;
        _source.volume = volume;
        _source.Play();
    }

    public void Stop()
    {
        if (_source) _source.Stop();
        Dispose();
    }

    public void Dispose()
    {
        if (_clip) UnityEngine.Object.Destroy(_clip);
        _clip = null;
    }
}

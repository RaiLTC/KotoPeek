using KotoPeek.Voice;

namespace KotoPeek.Hosting;

/// <summary>Plays one sound at a time.</summary>
public interface IGameSound
{
    public bool IsPlaying { get; }

    /// <param name="volume">From 0 to 1.</param>
    public void Play(Sound sound, float volume);

    public void Stop();
}

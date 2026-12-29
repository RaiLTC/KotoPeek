using KotoPeek.Services;

namespace KotoPeek.Voice;

/// <summary>Plays one thing at a time. A new one stops the last.</summary>
public interface ISpeaker
{
    /// <summary>Whether texts can be read right now. Buttons for it are only shown then.</summary>
    public bool CanSpeak { get; }

    /// <summary>Reads a text with the voice that is picked.</summary>
    /// <param name="onProblem">Gets the reason when it can't be heard. Can be called on another thread.</param>
    public void Speak(string text, Action<string> onProblem);

    /// <summary>Reads one word with its known reading and pitch accent.</summary>
    public void Speak(Word word, Action<string> onProblem);

    public void Play(Func<Task<Sound>> load, Action<string> onProblem);
}

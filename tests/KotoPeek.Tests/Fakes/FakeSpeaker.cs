using KotoPeek.Services;
using KotoPeek.Voice;

namespace KotoPeek.Tests.Fakes;

internal sealed class FakeSpeaker : ISpeaker
{
    public bool CanSpeak { get; set; } = true;
    public List<string> Heard { get; } = new();

    public void Speak(string text, Action<string> onProblem) => Heard.Add(text);

    public void Speak(Word word, Action<string> onProblem) => Heard.Add(word.Spelling);

    public void Play(Func<Task<Sound>> load, Action<string> onProblem) => Heard.Add("clip");
}

using KotoPeek.Services;

namespace KotoPeek.Tests.Fakes;

/// <summary>Takes each text as one word.</summary>
internal sealed class FakeService : IWordService
{
    public bool FailsFirst { get; init; }
    public List<string> Seen { get; } = new();

    public string Name => "Jiten";
    public string Color => "#9333ea";
    public bool KnowsStates => true;
    public int MaxTexts => 1;
    public TimeSpan Interval => TimeSpan.FromMilliseconds(1);

    public Task<IReadOnlyList<Token[]>> ParseAsync(IReadOnlyList<string> texts)
    {
        Seen.Add(texts[0]);
        if (FailsFirst && Seen.Count == 1) throw new ServiceException("too many", TimeSpan.FromMilliseconds(20));
        var word = new FakeCard(new Word(texts[0], "", Array.Empty<string>(), Array.Empty<bool[]>()));
        return Task.FromResult<IReadOnlyList<Token[]>>(new[] { new[] { new Token(0, texts[0].Length, word) } });
    }
}

using KotoPeek.Services;
using KotoPeek.Tests.Fakes;

namespace KotoPeek.Tests;

public class ParsedTextsTests
{
    [Fact]
    public void SendsNothingUnasked()
    {
        var service = new FakeService();

        Assert.Null(new ParsedTexts(service, _ => { }).Get("あ\nいう"));
        Assert.Empty(service.Seen);
    }

    [Fact]
    public async Task TriesAgainAfterARateLimitAndKeepsPositions()
    {
        var service = new FakeService { FailsFirst = true };
        var errors = new List<string>();
        var texts = new ParsedTexts(service, errors.Add);

        Token?[] words = await WaitForAsync(texts, "あ^いう");

        Assert.Equal(4, words.Length);
        Assert.All(words, Assert.NotNull);
        Assert.Equal(new[] { "あ\nいう", "あ\nいう" }, service.Seen);
        Assert.Single(errors);
    }

    [Fact]
    public async Task TakesTheTextUnderTheMouseFirst()
    {
        var service = new FakeService();
        var texts = new ParsedTexts(service, _ => { });
        string[] waiting = Enumerable.Range(0, 30).Select(i => $"文{i}").ToArray();

        foreach (string text in waiting) texts.Request(text, urgent: false);
        texts.Request("急", urgent: true);
        await WaitForAsync(texts, waiting[^1]);

        Assert.True(service.Seen.IndexOf("急") < 20);
        Assert.Equal(waiting.Length + 1, service.Seen.Count);
    }

    [Theory]
    [InlineData("畑で野菜を育てるのは大\n変です。\n春の種", "畑で野菜を育てるのは大変です。\n春の種")]
    [InlineData("体力\n防御力\n攻撃", "体力\n防御力\n攻撃")]
    [InlineData("今日はいい天気です^明日もいい天気です", "今日はいい天気です\n明日もいい天気です")]
    public void PutsWordsTogetherThatWereCutByALineBreak(string text, string expected) =>
        Assert.Equal(expected, ParsedTexts.JoinLines(text).Text);

    [Fact]
    public void KnowsWhereJoinedCharactersWere()
    {
        int[] positions = ParsedTexts.JoinLines("畑で野菜を育てるのは大\n変です。\n春の種").Positions;

        Assert.Equal(12, positions[11]);
        Assert.Equal(19, positions[^1]);
    }

    private static async Task<Token?[]> WaitForAsync(ParsedTexts texts, string text)
    {
        for (int i = 0; i < 500; i++)
        {
            if (texts.Request(text, urgent: false) is { } words) return words;
            await Task.Delay(10);
        }
        throw new TimeoutException();
    }
}

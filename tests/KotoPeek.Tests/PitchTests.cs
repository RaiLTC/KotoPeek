using KotoPeek.Voice;

namespace KotoPeek.Tests;

public class PitchTests
{
    [Fact]
    public void KeepsSmallKanaWithTheOneBefore() => Assert.Equal(new[] { "しゃ", "し", "ん" }, Pitch.MoraeOf("しゃしん"));

    [Fact]
    public void ReadsTheNumbersOfJiten() => Assert.Equal(new[] { false, true, false, false }, Pitch.FromDrop("こころ", 2));

    [Fact]
    public void ReadsTheLettersOfJpdb() => Assert.Equal(Pitch.FromDrop("しゃしん", 0), Pitch.FromLetters("しゃしん", "LLHHH"));

    [Theory]
    [InlineData("しゅうかく", 0, "シュウカク'")]
    [InlineData("はし", 1, "ハ'シ")]
    [InlineData("たべる", 2, "タベ'ル")]
    [InlineData("はな", 2, "ハナ'")]
    [InlineData("コーヒー", 3, "コオヒ'イ")]
    public void IsWrittenForVoicevox(string reading, int drop, string expected) =>
        Assert.Equal(expected, Voicevox.AccentOf(reading, Pitch.FromDrop(reading, drop)));
}

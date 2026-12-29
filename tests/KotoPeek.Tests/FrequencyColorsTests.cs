using KotoPeek.UI;

namespace KotoPeek.Tests;

public class FrequencyColorsTests
{
    [Fact]
    public void HaveReadableNumbers() => Assert.All(FrequencyColors.Ranges, range =>
        Assert.True(FrequencyColors.Contrast(FrequencyColors.TextOn(range.Color), range.Color) >= 4.5, $"Up to {range.UpTo}"));

    [Fact]
    public void ChangeAfterTwentyThousand() => Assert.NotEqual(FrequencyColors.BoxOf(20000), FrequencyColors.BoxOf(20001));

    [Fact]
    public void AreTheSameForAllRareWords() => Assert.Equal(FrequencyColors.Ranges[^1].Color, FrequencyColors.BoxOf(900000));
}

using KotoPeek.Settings;

namespace KotoPeek.Tests;

public class SecretTextTests
{
    private const string Key = "made-up-key-123 日本";

    [Fact]
    public void IsEncryptedAndReadBack()
    {
        string saved = SecretText.ToFile(Key);

        Assert.StartsWith("encrypted:", saved);
        Assert.DoesNotContain("made-up", saved);
        Assert.Equal(Key, SecretText.FromFile(saved));
    }

    [Fact]
    public void AcceptsKeysThatWereTypedIntoTheFile() => Assert.Equal("typed-in", SecretText.FromFile("typed-in"));

    [Fact]
    public void KeepsEmptyKeysEmpty() => Assert.Equal("", SecretText.ToFile(""));

    [Theory]
    [InlineData("encrypted:AAAA")]
    [InlineData("encrypted:?")]
    public void IgnoresDamagedKeys(string damaged) => Assert.Equal("", SecretText.FromFile(damaged));
}

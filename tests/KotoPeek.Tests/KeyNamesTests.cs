using KotoPeek.Hosting;

namespace KotoPeek.Tests;

public class KeyNamesTests
{
    [Theory]
    [InlineData("V", 0x56)]
    [InlineData("5", 0x35)]
    [InlineData("F12", 0x7B)]
    [InlineData("Mouse 4", 0x05)]
    [InlineData("Numpad 3", 0x63)]
    public void HaveTheCodesOfWindows(string name, int code) => Assert.Equal(code, KeyNames.CreateCodes()[name]);

    [Fact]
    public void LeaveOutTheKeysThatDoSomethingElse()
    {
        int[] taken = { 0x01, 0x02, 0x1B, 0x77 }; // left and right button, Escape, F8

        Assert.Empty(KeyNames.CreateCodes().Values.Intersect(taken));
    }

    [Fact]
    public void CanTypeAColor()
    {
        IEnumerable<char> typed = KeyNames.CreateTypedCodes().Values;

        Assert.Subset(typed.ToHashSet(), "0123456789abcdef\b\r".ToHashSet());
    }
}

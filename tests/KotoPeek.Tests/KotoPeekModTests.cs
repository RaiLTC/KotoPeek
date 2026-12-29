using KotoPeek.Hosting;
using KotoPeek.Settings;
using MinimalGame;
using SkiaSharp;

namespace KotoPeek.Tests;

/// <summary>Plays the example game with the whole mod in it.</summary>
public sealed class KotoPeekModTests : IDisposable
{
    private const float FrameTime = 1 / 60f;
    private const string PopupKey = "Left Alt";
    private static readonly SKPoint Nowhere = new(900, 40);

    private readonly TemporaryFolder _folder = new();
    private readonly MyGame _game = new("魚を食べる。");
    private readonly KotoPeekMod _mod;

    public KotoPeekModTests()
    {
        Directory.CreateDirectory(_folder.PathOf("dictionaries"));
        TestDictionary.WriteWords(
            _folder.PathOf(Path.Combine("dictionaries", "words.zip")),
            TestDictionary.Index("Words"),
            TestDictionary.Fish,
            """["食べる","たべる","","v1",50,["to eat"],3,""]""");
        _mod = new KotoPeekMod(_game, _folder.Root, _ => { });
    }

    private MyPlayer Player => _game.Player;

    public void Dispose()
    {
        _mod.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public void OpensAPopupThatStaysUntilItIsClosed()
    {
        OpenPopup();
        Assert.True(_game.IsPaused);
        Assert.True(Player.HoldBack);

        Player.HeldKey = "";
        Player.Mouse = Nowhere;
        RunFrames(30);
        Assert.True(_game.ShowsWindow);

        Click(InputKey.LeftButton);
        Assert.False(_game.ShowsWindow);
        Assert.False(_game.IsPaused);
        Assert.False(Player.HoldBack);
    }

    [Theory]
    [InlineData(InputKey.RightButton)]
    [InlineData(InputKey.Escape)]
    public void ClosesWhileThePopupKeyIsStillHeld(InputKey key)
    {
        OpenPopup();

        Click(key);
        RunFrames(30);

        Assert.False(_game.ShowsWindow);
    }

    [Fact]
    public void DoesNothingWithoutTheKey()
    {
        WaitForWords();
        Player.HeldKey = "";
        Player.Mouse = _game.CenterOf("魚");

        RunFrames(30);

        Assert.False(_game.ShowsWindow);
        Assert.False(_game.IsPaused);
        Assert.False(Player.HoldBack);
    }

    [Fact]
    public void DoesNotOpenAPopupWhileSelecting()
    {
        WaitForWords();
        Player.HeldKey = PopupKey;
        Player.Mouse = _game.CenterOf("魚");
        Player.Down.Add(InputKey.LeftButton);
        RunFrames(5);
        Player.Mouse = _game.CenterOf("べ");
        RunFrames(30);

        Assert.False(_game.ShowsWindow);
        Assert.True(_game.IsPaused);

        // Whole words are marked, so the end of 食べる too
        Assert.Contains(_game.Boxes, box => box.Right > _game.CenterOf("る").X);

        Player.Down.Clear();
        Player.Mouse = Nowhere;
        RunFrames(2);
        Assert.Empty(_game.Boxes);
        Assert.False(_game.ShowsWindow);
    }

    [Fact]
    public void KeepsAClickFromTheGameUntilTheButtonIsLetGo()
    {
        OpenPopup();
        Player.HeldKey = "";
        Player.Mouse = Nowhere;

        Player.Down.Add(InputKey.LeftButton);
        RunFrames(3);
        Assert.False(_game.ShowsWindow);
        Assert.True(Player.HoldBack);

        Player.Down.Clear();
        RunFrames(1);
        Assert.False(Player.HoldBack);
    }

    [Fact]
    public void OpensAndClosesTheSettings()
    {
        Click(InputKey.Settings);
        Assert.True(_game.ShowsWindow);
        Assert.True(_game.IsPaused);

        Click(InputKey.Settings);
        Assert.False(_game.ShowsWindow);
        Assert.False(_game.IsPaused);
    }

    [Fact]
    public void LeavesTheGameAloneAfterwards()
    {
        OpenPopup();

        _mod.Dispose();

        Assert.False(_game.ShowsWindow);
        Assert.False(_game.IsPaused);
        Assert.False(Player.HoldBack);
        Assert.Equal(ModSettings.NoService, _mod.Settings.Service);
    }

    /// <summary>Waits until the dictionaries have been read.</summary>
    private void WaitForWords()
    {
        OpenPopup();
        Click(InputKey.Escape);
        Player.HeldKey = "";
        RunFrames(1);
    }

    /// <summary>Holds the key over a word until its pop-up is there.</summary>
    private void OpenPopup()
    {
        Player.HeldKey = PopupKey;
        Player.Mouse = _game.CenterOf("魚");
        for (int i = 0; i < 1000 && !_game.ShowsWindow; i++)
        {
            RunFrames(1);
            Thread.Sleep(10);
        }
        Assert.True(_game.ShowsWindow);
    }

    private void Click(InputKey key)
    {
        Player.Down.Add(key);
        RunFrames(1);
        Player.Down.Remove(key);
        RunFrames(1);
    }

    private void RunFrames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _game.StartFrame();
            _mod.Update(FrameTime);
            _mod.ColorWords();
        }
    }
}

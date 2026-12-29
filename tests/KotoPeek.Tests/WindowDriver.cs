using KotoPeek.UI;
using SkiaSharp;

namespace KotoPeek.Tests;

/// <summary>Uses a window like a player would, by clicking where its buttons are.</summary>
internal sealed class WindowDriver
{
    private const int MaxHeight = 3000;
    private const int Step = 6;

    private readonly Window _window;

    public WindowDriver(Window window) => _window = window;

    /// <summary>Waits until something is there.</summary>
    public async Task WaitForAsync(string button)
    {
        for (int i = 0; i < 250 && Find(button) == null; i++) await Task.Delay(20);
        Assert.True(Has(button), $"There is no button \"{button}\"");
    }

    public bool Has(string button) => Find(button) != null;

    public void Click(string button)
    {
        SKPoint? place = Find(button);
        Assert.True(place != null, $"There is no button \"{button}\"");
        _window.Click(place!.Value.X, place.Value.Y);
        Refresh();
    }

    public SKBitmap Render()
    {
        _window.Update();
        return _window.Render(1, MaxHeight);
    }

    private SKPoint? Find(string button)
    {
        int height = Refresh();
        for (int y = 0; y < height; y += Step)
            for (int x = 0; x < Window.Width; x += Step)
                if (_window.NameAt(x, y) == button) return new SKPoint(x, y);
        return null;
    }

    private int Refresh()
    {
        using SKBitmap picture = Render();
        return picture.Height;
    }
}

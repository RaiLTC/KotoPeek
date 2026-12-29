using System.Collections.Concurrent;
using KotoPeek.Settings;
using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>A window in the style of the game: a frame, a heading, and a body that can be scrolled. Draws itself as a picture.</summary>
public abstract class Window
{
    /// <summary>All sizes are for this width. <see cref="Render"/> makes everything larger or smaller together.</summary>
    public const float Width = 460;

    protected const float SidePadding = 14;
    private const float OutsideWidth = 2, LineWidth = 2, Inside = OutsideWidth + LineWidth;
    private const float HeadRow = 54;
    private const float TopPadding = 12, BottomPadding = 14;
    private const float ListRow = 33, LongestList = 6 * ListRow;

    // Pixel art of 16 x 16
    private static readonly SKPath Moon = SKPath.ParseSvgPathData(
        "M9 1H6v1H4v1H3v2H2v5h1v2h1v1h2v1h5v-1h2v-1h1v-2h-1v1H9V9H8V8H7V3h1V2h1z");
    private static readonly SKPath Sun = SKPath.ParseSvgPathData(
        "M5 5h6v6H5zM7 1h2v2H7zM7 13h2v2H7zM1 7h2v2H1zM13 7h2v2h-2zM3 3h1v1H3zM12 3h1v1h-1zM3 12h1v1H3zM12 12h1v1h-1z");

    /// <summary>A list that opens under a button. Only one is open at a time.</summary>
    private sealed record List(
        string Name,
        SKRect Anchor,
        bool InHead,
        bool AlignRight,
        IReadOnlyList<(string Label, bool Picked, Action OnClick)> Items);

    protected readonly Fonts Fonts;
    protected readonly ModSettings Settings;

    // Answers from the internet arrive on other threads. They are handled in Update, so nothing changes during drawing.
    protected readonly ConcurrentQueue<Action> Arrived = new();

    private string? _hovered;
    private Page? _head, _body;
    private float _scale = 1, _height, _visible, _scroll, _listScroll;
    private string? _openList;
    private List? _list;
    private SKRect _listBounds;
    private (SKRect Anchor, string Text)? _tip;

    protected Window(ModSettings settings, Fonts fonts) => (Settings, Fonts) = (settings, fonts);

    protected Theme Theme => Themes.Get(Settings.Theme, Settings.Dark);

    /// <summary>Whether <see cref="Render"/> has to be called again.</summary>
    public bool Changed { get; protected set; } = true;

    protected virtual bool HasHead => true;

    /// <summary>The height of what is below the first row of the head.</summary>
    protected virtual float SecondHeadRow => 0;

    private float HeadHeight => HasHead ? HeadRow + SecondHeadRow : 0;
    private float BodyTop => Inside + HeadHeight + TopPadding;

    /// <summary>Handles what has arrived in the background. Call it once per frame.</summary>
    public virtual void Update()
    {
        while (Arrived.TryDequeue(out Action? handle))
        {
            handle();
            Changed = true;
        }
    }

    protected const float IconSize = 17;

    /// <summary>Where the button for the light and dark look is. It is the last one, unless the window has others after it.</summary>
    protected virtual float LookButtonLeft(Page page) => page.Width - 32;

    /// <param name="height">The height of the first row.</param>
    protected abstract void LayOutHead(Page page, float height);

    /// <summary>Fills the body from top to bottom.</summary>
    protected abstract void LayOut(Page page);

    /// <summary>The window as a picture, at most this high. Longer ones can be scrolled.</summary>
    public SKBitmap Render(float scale, int maxHeight)
    {
        Changed = false;
        _scale = scale;
        _list = null;
        _tip = null;
        float width = Width - 2 * (Inside + SidePadding);
        _head = new Page(Fonts, width, Theme) { Hovered = _hovered };
        _body = new Page(Fonts, width, Theme) { Hovered = _hovered };
        if (HasHead)
        {
            DrawLookButton(_head);
            LayOutHead(_head, HeadRow);
        }
        LayOut(_body);
        if (_list == null) _openList = null;

        float around = BodyTop + BottomPadding + Inside;
        float listBottom = 0;
        if (_list is { InHead: true } list)
            listBottom = Inside + list.Anchor.Bottom + 3 + Math.Min(LongestList, list.Items.Count * ListRow) + 4 + Inside + 6;
        _height = Math.Min(Math.Max(_body.Y + around, listBottom), maxHeight / scale);
        _visible = Math.Max(0, _height - around);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _body.Y - _visible));

        int pixelWidth = (int)MathF.Ceiling(Width * scale), pixelHeight = (int)MathF.Ceiling(_height * scale);
        var picture = new SKBitmap(new SKImageInfo(pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(picture);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(scale);
        DrawFrame(canvas);

        canvas.Save();
        canvas.Translate(Inside + SidePadding, Inside);
        _head.Draw(canvas);
        canvas.Restore();

        canvas.Save();
        canvas.ClipRect(new SKRect(Inside, Inside + HeadHeight, Width - Inside, _height - Inside));
        if (_body.Y > _visible + 1) DrawScrollBar(canvas);
        canvas.Translate(Inside + SidePadding, BodyTop - _scroll);
        _body.Draw(canvas);
        canvas.Restore();
        if (_list != null) DrawList(canvas, _list);
        else if (_tip is { } tip) DrawTip(canvas, tip.Anchor, tip.Text);
        return picture;
    }

    /// <summary>Positions are in pixels of the picture.</summary>
    public void Hover(float x, float y)
    {
        string? name = AreaAt(x, y)?.Name;
        if (name == _hovered) return;
        _hovered = name;
        Changed = true;
    }

    public virtual void Click(float x, float y)
    {
        ClickArea? area = AreaAt(x, y);
        string? open = _openList;
        if (area?.Name.StartsWith("list ", StringComparison.Ordinal) != true) _openList = null;
        if (open != _openList) Changed = true;
        if (area == null) return;
        if (open != null && area.Name == open) return; // its own button closes it
        area.OnClick();
        Changed = true;
    }

    public void Scroll(float x, float y, float pixels)
    {
        if (_list != null && _listBounds.Contains(x / _scale, y / _scale)) _listScroll += pixels / _scale;
        else _scroll += pixels / _scale;
        Changed = true;
    }

    /// <summary>A typed digit, or \b for backspace and \r for enter.</summary>
    public virtual void Type(char key) { }

    /// <summary>The name of the button at a place.</summary>
    internal string? NameAt(float x, float y) => AreaAt(x, y)?.Name;

    private ClickArea? AreaAt(float x, float y)
    {
        (x, y) = (x / _scale, y / _scale);
        if (_list != null && _listBounds.Contains(x, y))
        {
            int row = (int)((y - _listBounds.Top - 2 + _listScroll) / ListRow);
            if (row < 0 || row >= _list.Items.Count) return null;
            return new ClickArea($"list {row}", _listBounds, () =>
            {
                _openList = null;
                _list.Items[row].OnClick();
            });
        }
        float left = x - Inside - SidePadding;
        if (y < Inside + HeadHeight) return _head?.Buttons.LastOrDefault(b => b.Bounds.Contains(left, y - Inside));
        if (y > _height - Inside) return null;
        return _body?.Buttons.LastOrDefault(b => b.Bounds.Contains(left, y - BodyTop + _scroll));
    }

    protected bool IsListOpen(string name) => _openList == name;

    protected void OpenList(string name) => (_openList, _listScroll) = (name, 0);

    /// <summary>Call it while laying out, after the button that the list belongs to. It is only drawn when it is open.</summary>
    protected void ShowList(string name, SKRect anchor, bool inHead, bool alignRight, IReadOnlyList<(string, bool, Action)> items)
    {
        if (_openList == name && items.Count > 0) _list = new List(name, anchor, inHead, alignRight, items);
    }

    /// <summary>A note that is only there while the mouse is on a button in the body. Call it while laying out.</summary>
    protected void ShowTip(string button, SKRect anchor, string text)
    {
        if (_hovered == button) _tip = (anchor, text);
    }

    private void DrawTip(SKCanvas canvas, SKRect anchor, string text)
    {
        const float width = 300, padding = 10;
        var page = new Page(Fonts, width - 2 * padding, Theme);
        page.Text(text, 13.5f, Theme.Text);
        float height = page.Y + 2 * padding - 4;
        float left = Math.Clamp(Inside + SidePadding + anchor.Left - 20, Inside + 6, Width - Inside - 6 - width);
        float top = Math.Max(Inside + 4, Math.Min(BodyTop - _scroll + anchor.Bottom + 6, _height - Inside - 6 - height));
        using var paint = new SKPaint { Color = Theme.Line };
        var bounds = SKRect.Create(left, top, width, height);
        canvas.DrawRect(bounds, paint);
        paint.Color = Theme.Box;
        canvas.DrawRect(SKRect.Inflate(bounds, -2, -2), paint);
        canvas.Save();
        canvas.Translate(left + padding, top + padding - 2);
        page.Draw(canvas);
        canvas.Restore();
    }

    private void DrawList(SKCanvas canvas, List list)
    {
        Theme theme = Theme;
        const float size = 14;
        float width = Math.Clamp(list.Items.Max(i => Fonts.Measure(i.Label, size)) + 46, 190, 260);
        float height = Math.Min(LongestList, list.Items.Count * ListRow) + 4;
        float left = Inside + SidePadding + (list.AlignRight ? list.Anchor.Right - width : list.Anchor.Left);
        float top = (list.InHead ? Inside : BodyTop - _scroll) + list.Anchor.Bottom + 3;
        float lowest = _height - Inside - 4 - height;
        if (top > lowest) top = Math.Max(Inside + 4, list.InHead ? lowest : top - height - 6 - list.Anchor.Height); // above its button
        _listBounds = SKRect.Create(left, top, width, height);
        float longest = Math.Max(0, list.Items.Count * ListRow - (height - 4));
        _listScroll = Math.Clamp(_listScroll, 0, longest);

        using var paint = new SKPaint { Color = theme.Line };
        canvas.DrawRect(_listBounds, paint);
        SKRect inner = SKRect.Inflate(_listBounds, -2, -2);
        paint.Color = theme.Box;
        canvas.DrawRect(inner, paint);
        canvas.Save();
        canvas.ClipRect(inner);
        for (int i = 0; i < list.Items.Count; i++)
        {
            float y = inner.Top + i * ListRow - _listScroll;
            bool hovered = _hovered == $"list {i}";
            if (list.Items[i].Picked || hovered)
            {
                paint.Color = list.Items[i].Picked ? theme.Button : theme.Rule;
                canvas.DrawRect(inner.Left, y, inner.Width, ListRow, paint);
            }
            SKColor color = list.Items[i].Picked ? theme.ButtonText : theme.Text;
            Fonts.Draw(canvas, list.Items[i].Label, inner.Left + 11, y + (ListRow - size * 1.5f) / 2, size, color);
        }
        if (longest > 0)
        {
            float bar = inner.Height * inner.Height / (list.Items.Count * ListRow);
            paint.Color = theme.Line;
            canvas.DrawRect(inner.Right - 6, inner.Top + (inner.Height - bar) * _listScroll / longest, 6, bar, paint);
        }
        canvas.Restore();
    }

    private void DrawFrame(SKCanvas canvas)
    {
        SeeThrough.StartLayer(canvas, Settings.SeeThrough);
        Theme.Skin.DrawWindow(canvas, Theme, new SKSize(Width, _height), HasHead ? Inside + HeadHeight : 0);
        canvas.Restore();
    }

    private void DrawScrollBar(SKCanvas canvas)
    {
        using var paint = new SKPaint { Color = Theme.Line };
        float top = Inside + HeadHeight + 4, space = _height - Inside - 4 - top;
        float size = space * _visible / _body!.Y;
        canvas.DrawRect(Width - Inside - 7, top + (space - size) * _scroll / (_body.Y - _visible), 4, size, paint);
    }

    private void DrawLookButton(Page page)
    {
        var bounds = SKRect.Create(LookButtonLeft(page), (HeadRow - 32) / 2, 32, 32);
        SKColor color = Theme.Muted;
        page.Button("look", bounds, new ButtonLook(color, color), () =>
        {
            Settings.Dark = !Settings.Dark;
            Settings.Save();
        });
        SKPath icon = Settings.Dark ? Sun : Moon;
        DrawIcon(page, icon, bounds.Left + 7.5f, bounds.Top + 7.5f, color);
    }

    /// <summary>Draws an icon that is 16 wide and high, a bit larger.</summary>
    protected static void DrawIcon(Page page, SKPath icon, float left, float top, SKColor color)
    {
        page.Add(canvas =>
        {
            using var paint = new SKPaint { Color = color, IsAntialias = true };
            canvas.Save();
            canvas.Translate(left, top);
            canvas.Scale(IconSize / 16);
            canvas.DrawPath(icon, paint);
            canvas.Restore();
        });
    }

    protected ButtonLook Plain => new(Theme.Muted, Theme.Muted);

    protected ButtonLook Pressed => new(Theme.ButtonText, Theme.Button, Theme.Button, Theme.ButtonLow, IsAccent: true);

    protected void Run(Func<Task> work, Action<string> onError) => Task.Run(async () =>
    {
        try
        {
            await work().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            Arrived.Enqueue(() => onError(error.Message));
        }
    });
}

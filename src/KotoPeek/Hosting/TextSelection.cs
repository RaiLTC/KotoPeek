using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>Whole words that the player selects with the mouse, inside one text on the screen.</summary>
internal sealed class TextSelection
{
    private const float SmallestMove = 8;
    private static readonly SKColor Marker = new(60, 130, 255, 115);

    private readonly IGameScreen _screen;
    private readonly Func<string, int, (int First, int Last)> _wordAt;
    private IGameText? _text;
    private SKPoint _start;
    private int _from, _to;
    private bool _hasMoved;

    /// <param name="wordAt">Gives the first and last character of the word at a place in a text.</param>
    public TextSelection(IGameScreen screen, Func<string, int, (int First, int Last)> wordAt) => (_screen, _wordAt) = (screen, wordAt);

    /// <summary>Whether something is selected.</summary>
    public bool IsVisible => _text != null && _hasMoved;

    /// <summary>The whole text that the selection is in.</summary>
    public string Text => _text?.Text ?? "";

    /// <summary>What is selected, or "" when the mouse was only clicked.</summary>
    public string Selected => IsVisible ? Text[Range.First..(Range.Last + 1)] : "";

    private (int First, int Last) Range =>
        (_wordAt(Text, Math.Min(_from, _to)).First, _wordAt(Text, Math.Max(_from, _to)).Last);

    public void Start(TextPlace place, SKPoint mouse)
    {
        _text = place.Text;
        _from = _to = place.Index;
        _start = mouse;
        _hasMoved = false;
    }

    public void Clear() => (_text, _hasMoved) = (null, false);

    /// <summary>Extends the selection to the character nearest to the mouse.</summary>
    public void MoveTo(SKPoint mouse)
    {
        if (_text == null) return;
        if (SKPoint.Distance(mouse, _start) > SmallestMove) _hasMoved = true;
        // The game can make the text anew while the mouse moves
        if (!_text.IsCurrent) _text = _screen.Texts.FirstOrDefault(text => text.Text == Text);
        if (_text == null) return;

        // The line first: past its end, the last character of that line is meant
        List<CharacterPlace> nearest = _text.GetCharacters()
            .OrderBy(character => DistanceToLine(mouse, character.Bounds))
            .ThenBy(character => Math.Abs(character.Bounds.MidX - mouse.X))
            .ToList();
        if (nearest.Count > 0) _to = nearest[0].Index;
    }

    public void Draw(IGameCanvas canvas)
    {
        if (!IsVisible) return;
        var (first, last) = Range;
        foreach (SKRect line in _text!.LinesOf(index => index >= first && index <= last)) canvas.FillBox(line, Marker);
    }

    private static float DistanceToLine(SKPoint mouse, SKRect line) => Math.Max(0, Math.Max(line.Top - mouse.Y, mouse.Y - line.Bottom));
}

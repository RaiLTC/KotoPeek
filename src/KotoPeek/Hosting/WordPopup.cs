using KotoPeek.Lookup;
using KotoPeek.Services;
using KotoPeek.Settings;
using KotoPeek.UI;
using KotoPeek.Voice;
using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>Finds the word under the mouse and shows its pop-up.</summary>
internal sealed class WordPopup
{
    private const int Edge = 12, Gap = 14, SmallestHeight = 260;
    private const float FuriganaHeight = 0.3f; // of the height of the text
    private const float RestingDistance = 6;
    private const float RestBeforeOpening = 0.05f, RestBeforeSwitching = 0.15f, LongestWait = 10; // seconds
    private const byte HighlightOpacity = 13;

    private readonly GameAdapter _game;
    private readonly ModSettings _settings;
    private readonly Dictionaries _dictionaries;
    private readonly Fonts _fonts;
    private readonly ISpeaker _speaker;
    private readonly Func<Word, Task<bool[]?>> _guessPitch;
    private readonly Action<string> _log;
    private IWordService _service;
    private ParsedTexts _texts;

    private WindowView? _view;
    private WordPlace? _shown;
    private TextPlace? _waitingFor;
    private float _waited;

    // The pop-up opens when the mouse rests. That counts from before the key is pressed, so it is usually there at once.
    // With a moving mouse, the key can also be the start of selecting text. Then it waits, at most until the key is let go.
    private bool _isUndecided;
    private bool _wasHeld;
    private SKPoint _restingAt;
    private float _rested;

    /// <param name="guessPitch">Used for words without a pitch accent.</param>
    public WordPopup(
        GameAdapter game,
        ModSettings settings,
        IWordService service,
        Dictionaries dictionaries,
        Fonts fonts,
        ISpeaker speaker,
        Func<Word, Task<bool[]?>> guessPitch,
        Action<string> log)
    {
        _game = game;
        _settings = settings;
        _service = service;
        _dictionaries = dictionaries;
        _fonts = fonts;
        _speaker = speaker;
        _guessPitch = guessPitch;
        _log = log;
        _texts = new ParsedTexts(service, log);
    }

    /// <summary>A pop-up opens for a word in this text.</summary>
    public event Action<IGameText>? Opening;

    public bool IsOpen => _view != null;

    /// <summary>The button for the settings was clicked.</summary>
    public bool WantsSettings { get; private set; }

    public bool IsWaiting => _waitingFor != null;

    /// <summary>Whether words can have a color.</summary>
    public bool KnowsStates => _service.KnowsStates;

    public bool Contains(SKPoint point) => _view?.Contains(point) == true;

    public void Click(SKPoint point) => _view?.Click(point);

    public void Scroll(SKPoint point, float pixels) => _view?.Scroll(point, pixels);

    /// <summary>Changes to another website or API key.</summary>
    public void Use(IWordService service)
    {
        Close();
        _service = service;
        _texts = new ParsedTexts(service, _log);
    }

    public void Close()
    {
        _view?.Dispose();
        _view = null;
        _shown = null;
        _waitingFor = null;
        WantsSettings = false;
        _isUndecided = false;
        _rested = 0;
    }

    /// <summary>Whether this text was already split into words.</summary>
    public bool Knows(string text) => _texts.Get(text) != null;

    /// <summary>The first and last character of the word at a place in a text. Only that character until the text was split.</summary>
    public (int First, int Last) WordAt(string text, int index)
    {
        if (_texts.Request(text, urgent: true) is not { } words || words[index] is not { } word) return (index, index);
        return (Array.IndexOf(words, word), Array.LastIndexOf(words, word));
    }

    /// <summary>The color of each character in a text, see <see cref="IGameScreen.ColorWords"/>.</summary>
    public Func<int, SKColor?>? ColorsOf(string text)
    {
        if (_texts.Request(text, urgent: false) is not { } words) return null;
        return index => index < words.Length && words[index] is { } word ? ColorOf(word.Card) : null;
    }

    /// <param name="isHeld">Whether the pop-up key is held.</param>
    /// <param name="isPointing">Whether the player can see the pointer, so the word under it is marked without the key too.</param>
    /// <param name="seconds">The time since the last frame.</param>
    public void Update(SKPoint mouse, bool isHeld, bool isPointing, float seconds)
    {
        if (isHeld && !_wasHeld) _isUndecided = true;
        bool wasLetGo = !isHeld && _wasHeld;
        _wasHeld = isHeld;

        if (SKPoint.Distance(mouse, _restingAt) > RestingDistance) (_restingAt, _rested) = (mouse, 0);
        else _rested += seconds;

        bool hasRested = _rested >= (IsOpen ? RestBeforeSwitching : RestBeforeOpening);
        if ((wasLetGo && _isUndecided) || (isHeld && hasRested))
        {
            _isUndecided = false;
            if (!Contains(mouse)) LookAt(mouse);
        }
        if ((isHeld || isPointing) && !Contains(mouse)) HighlightWordAt(mouse, isHeld);
        OpenWhenReady(seconds);
        Show(mouse);
    }

    private void LookAt(SKPoint mouse)
    {
        if (_game.Screen.Find(mouse) is not { } found) return;
        if (_waitingFor?.Text.Text != found.Text.Text || _waitingFor.Index != found.Index) _waited = 0;
        _waitingFor = found;
    }

    /// <summary>Shows which word the pop-up will be for.</summary>
    private void HighlightWordAt(SKPoint mouse, bool isHeld)
    {
        if (_game.Screen.Find(mouse) is not { } place) return;
        // Moving the mouse alone sends nothing to a website that doesn't get the text for its colors anyway
        bool mayAsk = isHeld || KnowsStates || _settings.Service == ModSettings.NoService;
        string text = place.Text.Text;
        Token?[]? words = mayAsk ? _texts.Request(text, urgent: isHeld) : _texts.Get(text);
        if (words?[place.Index] is not { } word) return;
        if (_shown?.Word == word) return; // the pop-up's own word has a line instead

        // In the color of the text, it can be seen on light and dark backgrounds
        SKColor color = InkOf(place.Text, word).WithAlpha(HighlightOpacity);
        foreach (SKRect line in LinesOf(place.Text, word)) _game.Canvas.FillBox(SKRect.Inflate(line, 3, 2), color);
    }

    private void OpenWhenReady(float seconds)
    {
        if (_waitingFor is not { } wanted) return;
        if (_texts.Request(wanted.Text.Text, urgent: true) is not { } words)
        {
            _waited += seconds;
            if (_waited > LongestWait) _waitingFor = null;
            return;
        }
        _waitingFor = null;
        if (words[wanted.Index] is not { } word) return;
        if (_shown?.Word == word && _shown.Text.Text == wanted.Text.Text) return;

        List<SKRect> lines = LinesOf(wanted.Text, word);
        if (lines.Count == 0) lines.Add(wanted.Bounds);
        _view?.Dispose();
        _shown = new WordPlace(wanted.Text, word, lines);
        Opening?.Invoke(wanted.Text);
        var popup = new Popup(word.Card, _service, _dictionaries, _settings, _fonts, _speaker, _guessPitch, () => WantsSettings = true);
        _view = new WindowView(popup, _game.Canvas);
    }

    private void Show(SKPoint mouse)
    {
        if (_view == null || _shown == null) return;
        // The text can move. If it is gone or says something else now, the pop-up stays where it is.
        List<SKRect> lines = _shown.Text.IsCurrent ? LinesOf(_shown.Text, _shown.Word) : new List<SKRect>();
        if (lines.Count > 0)
        {
            _shown = _shown with { Lines = lines };
            Underline(_shown);
        }

        // Above or below the word, on the side with more room, and never over it
        SKSizeI screen = _game.Screen.Size;
        SKRect first = _shown.Lines[0], last = _shown.Lines[^1];
        float aboveEnd = first.Top - first.Height * FuriganaHeight - Gap, belowStart = last.Bottom + Gap;
        float above = aboveEnd - Edge, below = screen.Height - belowStart - Edge;
        int maxHeight = (int)Math.Max(SmallestHeight, Math.Max(above, below));
        _view.Draw(mouse, _settings.ScaleFor(screen), maxHeight, size => new SKPoint(
            Math.Max(Edge, Math.Min(first.Left, screen.Width - size.Width - Edge)),
            above >= below ? aboveEnd - size.Height : belowStart));
    }

    private void Underline(WordPlace place)
    {
        SKColor color = InkOf(place.Text, place.Word);
        float thickness = Math.Max(2, MathF.Round(place.Lines[0].Height / 12));
        foreach (SKRect line in place.Lines)
            _game.Canvas.FillBox(SKRect.Create(line.Left, line.Bottom, line.Width, thickness), color);
    }

    private SKColor InkOf(IGameText text, Token word) => ColorOf(word.Card) ?? text.Color;

    /// <summary>Null when a word keeps the game's own color.</summary>
    private SKColor? ColorOf(Card card) =>
        card.StateFor(_settings) is { } state ? Themes.WordColorsOf(_settings).Of(state) : null;

    /// <summary>Where a word is on screen. More than one when it continues on the next line.</summary>
    private List<SKRect> LinesOf(IGameText text, Token word) =>
        _texts.Get(text.Text) is { } words ? text.LinesOf(index => words[index] == word) : new List<SKRect>();

    private sealed record WordPlace(IGameText Text, Token Word, List<SKRect> Lines);
}

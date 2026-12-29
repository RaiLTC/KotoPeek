using KotoPeek.Services;
using KotoPeek.Settings;
using KotoPeek.UI;
using KotoPeek.Voice;
using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>Runs KotoPeek in a game: decides what the mouse and keys do, frame by frame.</summary>
public sealed class KotoPeekMod : IDisposable
{
    private const float LongestWaitForWords = 2; // seconds
    private const float WheelStep = 60;
    private const float CheckVoicevoxEvery = 3; // seconds

    private readonly GameAdapter _game;
    private readonly InputTracker _input;
    private readonly WordLibrary _library;
    private readonly Fonts _fonts = new();
    private readonly Voicevox _voicevox = new();
    private readonly VoicePlayer _voice;
    private readonly WordPopup _popup;
    private readonly TextSelection _selection;
    private readonly VoiceSwitch _voiceSwitch;
    private readonly ProblemNote _problem;
    private SettingsView? _settingsView;

    private bool _isSelecting;
    private float _waitedForWords;
    private float _sinceVoicevoxCheck = CheckVoicevoxEvery;
    private Task _voicevoxCheck = Task.CompletedTask;
    private bool _ignoresHeldKey; // after a click on something else, the pop-up key has to be pressed again
    private bool _isPaused;

    /// <param name="folder">Where the settings and dictionaries are. It is made when it isn't there.</param>
    /// <param name="log">Writes a line into the game's log. Can be called on any thread.</param>
    public KotoPeekMod(GameAdapter game, string folder, Action<string> log)
    {
        _game = game;
        string dictionaries = Path.Combine(folder, "dictionaries");
        Directory.CreateDirectory(dictionaries);
        Settings = ModSettings.Load(Path.Combine(folder, "config.json"), game, log);
        CharacterVoices = new CharacterVoices(Settings, _voicevox, game.CharacterVoices, Path.Combine(folder, "voices.json"));

        _input = new InputTracker(game.Input);
        _library = new WordLibrary(dictionaries, Settings, log);
        _voice = new VoicePlayer(_voicevox, Settings, CharacterVoices, game.Sound);
        IWordService service = _library.CreateService(Settings);
        string? MissingSetup() => _library.MissingSetup(Settings);
        _popup = new WordPopup(game, Settings, service, _library.Dictionaries, _fonts, _voice, GuessPitchAsync, MissingSetup, log);
        _popup.Opening += text => _voice.Speaker = text.Speaker;
        _selection = new TextSelection(game.Screen, _popup.WordAt);
        _voiceSwitch = new VoiceSwitch(Settings, game);
        _problem = new ProblemNote(game, Settings, _fonts);

        Settings.OnSave = ApplySettings;
        game.Start(this);
        game.ApplySettings(Settings);
    }

    public ModSettings Settings { get; }

    /// <summary>Tell it when a game is started, loaded or saved, so characters keep their voices.</summary>
    public CharacterVoices CharacterVoices { get; }

    /// <summary>Call it once per frame.</summary>
    /// <param name="seconds">The time since the last frame, also while the game is paused.</param>
    public void Update(float seconds)
    {
        _input.Update();
        _voice.Update();
        _library.Update();
        if (_library.TakeNewWords() && Settings.Service == ModSettings.NoService) _popup.SplitAgain();
        CheckVoicevox(seconds);
        SKPoint mouse = _game.Input.Mouse;
        bool isHeld = _input.IsPopupKeyDown(Settings);
        if (!isHeld) _ignoresHeldKey = false;

        if (_input.JustPressed(InputKey.Settings)) ToggleSettings();
        if (_settingsView != null) UpdateSettings(_settingsView, mouse);
        else UpdatePopup(mouse, isHeld, seconds);

        bool isLooking = _popup.IsOpen || _popup.IsWaiting || _isSelecting || _settingsView != null;
        HoldBackInput(isLooking || _voiceSwitch.Contains(mouse) || (isHeld && _game.Screen.Texts.Count > 0));
        Pause(isLooking);
        _problem.Update(mouse, seconds);
    }

    /// <summary>Call it once per frame, after the game has drawn its texts.</summary>
    public void ColorWords()
    {
        if (_popup.KnowsStates && _settingsView == null) _game.Screen.ColorWords(_popup.ColorsOf);
    }

    public void ToggleSettings()
    {
        if (_settingsView == null) OpenSettings();
        else _settingsView.Close();
    }

    public void Dispose()
    {
        _popup.Close();
        _voice.Stop();
        Pause(false);
        _settingsView?.Dispose();
        _problem.Dispose();
        _voiceSwitch.Dispose();
        _game.Screen.ResetColors();
        _game.Input.HoldBack = false;
        _game.Dispose();
    }

    private void OpenSettings()
    {
        _popup.Close();
        _selection.Clear();
        _isSelecting = false;
        _voiceSwitch.Hide();
        _voice.Speaker = "";
        var actions = new SettingsActions(
            _game.ReadClipboard,
            Connect,
            () => _game.OpenFolder(_library.Folder),
            () => _settingsView?.Close(),
            _game.HasFurigana,
            _game.SupportLink is { } link ? () => _game.OpenLink(link) : null);
        _settingsView = new SettingsView(new SettingsWindow(Settings, _fonts, _library.Updates, _voicevox, _voice, actions), _game);
    }

    private IWordService Connect()
    {
        IWordService service = _library.CreateService(Settings);
        _game.Screen.ResetColors();
        _popup.Use(service);
        return service;
    }

    private void ApplySettings()
    {
        _game.Screen.ResetColors(); // they may be others now
        _game.ApplySettings(Settings);
    }

    private void UpdateSettings(SettingsView view, SKPoint mouse)
    {
        view.Update(mouse, _input, WheelPixels(), Settings.ScaleFor(_game.Screen.Size));
        if (!view.IsClosed) return;
        view.Dispose();
        _settingsView = null;
    }

    private void UpdatePopup(SKPoint mouse, bool isHeld, float seconds)
    {
        HandleClick(mouse, isHeld);
        if (_popup.WantsSettings)
        {
            OpenSettings();
            return;
        }
        if (_popup.IsOpen && _game.Input.Wheel != 0) _popup.Scroll(mouse, WheelPixels());
        if (_isSelecting) UpdateSelection(mouse, seconds);

        if (_game.Input.IsFocused || _popup.IsOpen)
        {
            bool isFree = !_isSelecting && !_voiceSwitch.Contains(mouse);
            bool isPointing = isFree && _game.Input.IsFocused && _game.Input.IsPointerVisible;
            _popup.Update(mouse, isHeld && !_ignoresHeldKey && isFree, isPointing, seconds);
        }
        UpdateVoiceSwitch(mouse, isHeld);
    }

    private void HandleClick(SKPoint mouse, bool isHeld)
    {
        bool isClicked = _input.JustPressed(InputKey.LeftButton);
        if (isClicked && _popup.Contains(mouse))
        {
            _popup.Click(mouse);
        }
        else if (isClicked && _voiceSwitch.Contains(mouse))
        {
            _voiceSwitch.Click();
        }
        else if (isClicked && isHeld && _game.Screen.Find(mouse) is { } place)
        {
            _voice.Stop();
            _popup.Close();
            _voice.Speaker = place.Text.Speaker;
            _selection.Start(place, mouse);
            _isSelecting = true;
        }
        else if (_popup.IsOpen && (isClicked || _input.JustPressed(InputKey.RightButton) || _input.JustPressed(InputKey.Escape)))
        {
            // This click or key only closes the pop-up, what is under it stays as it is
            _popup.Close();
            _ignoresHeldKey = true;
        }
    }

    private void UpdateSelection(SKPoint mouse, float seconds)
    {
        if (_input.IsDown(InputKey.LeftButton))
        {
            _selection.MoveTo(mouse);
            _selection.Draw(_game.Canvas);
            _waitedForWords = 0;
            return;
        }
        // After a quick drag, the text may still have to be split into words
        _waitedForWords += seconds;
        if (_selection.IsVisible && !_popup.Knows(_selection.Text) && _waitedForWords < LongestWaitForWords) return;

        string selected = _selection.Selected;
        _selection.Clear();
        _isSelecting = false;
        _ignoresHeldKey = true;
        if (selected != "") _voice.Speak(selected, _problem.Show);
    }

    /// <summary>Without VOICEVOX, there are no buttons for it.</summary>
    private void CheckVoicevox(float seconds)
    {
        _sinceVoicevoxCheck += seconds;
        if (_sinceVoicevoxCheck < CheckVoicevoxEvery || !_voicevoxCheck.IsCompleted) return;
        _sinceVoicevoxCheck = 0;
        _voicevoxCheck = Task.Run(_voicevox.CheckAsync);
    }

    /// <summary>The button is there during dialogues, and otherwise while the pop-up key is held.</summary>
    private void UpdateVoiceSwitch(SKPoint mouse, bool isHeld)
    {
        IReadOnlyList<IGameText> texts = _game.Screen.Texts;
        SKRect? dialogue = texts.Select(text => text.DialogueBox).LastOrDefault(box => box != null);
        if (_voicevox.IsOpen && (dialogue != null || (isHeld && texts.Count > 0))) _voiceSwitch.Draw(mouse, dialogue);
        else _voiceSwitch.Hide();
    }

    /// <summary>What is still pressed when a window closes is also kept from the game, until it is let go.</summary>
    private void HoldBackInput(bool isWanted)
    {
        IGameInput input = _game.Input;
        bool isPressing = _input.IsDown(InputKey.LeftButton) || _input.IsDown(InputKey.RightButton) || _input.IsDown(InputKey.Escape);
        bool holdBack = isWanted || (input.HoldBack && isPressing);
        if (input.HoldBack != holdBack) input.HoldBack = holdBack;
    }

    private void Pause(bool isPaused)
    {
        if (isPaused == _isPaused) return;
        _isPaused = isPaused;
        _game.SetPaused(isPaused);
    }

    private float WheelPixels() => -_game.Input.Wheel * WheelStep * _game.Screen.Size.Height / 1080f;

    private Task<bool[]?> GuessPitchAsync(Word word) =>
        _voicevox.PitchAsync(word, Settings.VoiceIsMale ? Settings.MaleVoice : Settings.FemaleVoice);
}

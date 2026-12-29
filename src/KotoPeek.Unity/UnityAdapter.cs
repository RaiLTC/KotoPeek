using KotoPeek.Hosting;
using UnityEngine;

namespace KotoPeek.Unity;

/// <summary>Connects KotoPeek with a Unity game that uses TextMesh Pro and the Input System. Derive from it for each game.</summary>
public abstract class UnityAdapter : GameAdapter
{
    private readonly UnityInput _input = new();
    private readonly UnityCanvas _canvas;
    private readonly UnitySound _sound;
    private float _speedBefore;

    /// <param name="parent">The object that everything is drawn on. It has to stay when the game loads another scene.</param>
    protected UnityAdapter(GameObject parent)
    {
        _canvas = new UnityCanvas(parent);
        _sound = new UnitySound(parent);
        Screen = new TmpScreen(SpeakerOf, DialogueBoxOf);
    }

    public override IGameScreen Screen { get; }
    public override IGameCanvas Canvas => _canvas;
    public override IGameInput Input => _input;
    public override IGameSound Sound => _sound;

    /// <summary>Called before each frame of KotoPeek.</summary>
    public virtual void StartFrame() => _canvas.StartFrame();

    /// <summary>Called after the game's own Update, where it may have hidden the pointer.</summary>
    public virtual void EndFrame() => _input.UpdatePointer();

    public override void SetPaused(bool isPaused)
    {
        if (isPaused) (_speedBefore, Time.timeScale) = (Time.timeScale, 0);
        else if (Time.timeScale == 0) Time.timeScale = _speedBefore;
    }

    public override string ReadClipboard() => GUIUtility.systemCopyBuffer ?? "";

    public override void OpenLink(string link) => Application.OpenURL(link);

    public override void Dispose()
    {
        _input.Dispose();
        _sound.Dispose();
    }

    /// <summary>The character who says a text, or "" for texts that nobody says.</summary>
    protected virtual string SpeakerOf(TMPro.TMP_Text text) => "";

    /// <summary>The box around a text when it is a dialogue, or null.</summary>
    protected virtual RectTransform? DialogueBoxOf(TMPro.TMP_Text text) => null;
}

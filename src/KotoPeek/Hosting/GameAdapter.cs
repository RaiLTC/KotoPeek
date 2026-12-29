using System.Diagnostics;
using KotoPeek.Settings;
using KotoPeek.UI;

namespace KotoPeek.Hosting;

/// <summary>
/// Everything KotoPeek has to know about a game. To support another game, derive from this class,
/// create a <see cref="KotoPeekMod"/> with it, and call <see cref="KotoPeekMod.Update"/> once per frame.
/// </summary>
public abstract class GameAdapter : IDisposable
{
    public abstract IGameScreen Screen { get; }
    public abstract IGameCanvas Canvas { get; }
    public abstract IGameInput Input { get; }
    public abstract IGameSound Sound { get; }

    /// <summary>The theme until the player picks one. Add the game's own with <see cref="Themes.Add"/> first.</summary>
    public virtual string DefaultTheme => Themes.NormalName;

    /// <summary>Whether the game has furigana that can be hidden. The settings then have a switch for it.</summary>
    public virtual bool HasFurigana => false;

    /// <summary>Whether each of the game's characters has a male voice (true) or a female one (false), if that is known.</summary>
    public virtual IReadOnlyDictionary<string, bool> CharacterVoices => new Dictionary<string, bool>();

    /// <summary>KotoPeek is ready. This is the place to listen to the game, such as when it loads a save.</summary>
    public virtual void Start(KotoPeekMod mod) { }

    /// <summary>Stops the game while a window is open, and lets it go on after that.</summary>
    public virtual void SetPaused(bool isPaused) { }

    /// <summary>The settings were loaded or changed.</summary>
    public virtual void ApplySettings(ModSettings settings) { }

    public abstract string ReadClipboard();

    public virtual void OpenFolder(string folder) => Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });

    /// <summary>The page where players can support the maker of this mod. The settings then have a button for it at the bottom.</summary>
    public virtual string? SupportLink => null;

    /// <summary>Opens a page in the player's browser.</summary>
    public virtual void OpenLink(string link) => Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });

    /// <summary>Undoes everything that was changed in the game.</summary>
    public virtual void Dispose() { }
}

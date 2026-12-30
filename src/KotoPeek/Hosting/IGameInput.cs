using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>Mouse and keys. <see cref="WindowsInput"/> already does most of it for games on Windows.</summary>
public interface IGameInput
{
    /// <summary>The name of the pop-up key until the player picks another one.</summary>
    public string DefaultPopupKey { get; }

    /// <summary>In pixels from the top left of the screen.</summary>
    public SKPoint Mouse { get; }

    /// <summary>How many steps the wheel was turned since the last frame. Up is positive.</summary>
    public float Wheel { get; }

    /// <summary>Whether the game is the window in front.</summary>
    public bool IsFocused { get; }

    /// <summary>Whether the player can see the pointer. If not, no words are marked under it.</summary>
    public bool IsPointerVisible { get; }

    /// <summary>While true, mouse and keys are kept from the game, so nothing under a window reacts.</summary>
    public bool HoldBack { get; set; }

    /// <summary>Called at the start of each frame.</summary>
    public void Update();

    public bool IsDown(InputKey key);

    /// <summary>Whether a key with this name exists. The settings file can be from another keyboard.</summary>
    public bool KnowsKey(string name);

    public bool IsDown(string keyName);

    /// <summary>
    /// The name of a key that is held now, or null. This is how the player picks a pop-up key, so it can be any key
    /// except those in <see cref="InputKey"/>.
    /// </summary>
    public string? FindPressedKey();

    /// <summary>Digits, the letters a to f, \b for backspace and \r for enter that were just pressed, for the number and color fields in the settings.</summary>
    public IEnumerable<char> GetTyped();
}

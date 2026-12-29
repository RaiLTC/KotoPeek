using KotoPeek.Services;

namespace KotoPeek.UI;

/// <summary>What the settings need from the game around them.</summary>
/// <param name="ReadClipboard">Gets the copied text.</param>
/// <param name="Connect">Starts using the service and key that are set now.</param>
/// <param name="OpenFolder">Shows the folder where the player can put dictionaries.</param>
/// <param name="HasFurigana">Whether the game has furigana that can be hidden.</param>
/// <param name="OpenSupport">Shows the page where players can support the maker of the mod. Null when there is none.</param>
public sealed record SettingsActions(
    Func<string> ReadClipboard,
    Func<IWordService> Connect,
    Action OpenFolder,
    Action Close,
    bool HasFurigana = false,
    Action? OpenSupport = null);

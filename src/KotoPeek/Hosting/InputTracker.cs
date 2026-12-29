using KotoPeek.Settings;

namespace KotoPeek.Hosting;

/// <summary>Tells when a key was just pressed, by remembering the frame before.</summary>
internal sealed class InputTracker
{
    private static readonly InputKey[] Keys = Enum.GetValues(typeof(InputKey)).Cast<InputKey>().ToArray();

    private readonly IGameInput _input;
    private readonly HashSet<InputKey> _down = new();
    private readonly HashSet<InputKey> _pressed = new();

    public InputTracker(IGameInput input) => _input = input;

    public void Update()
    {
        _input.Update();
        _pressed.Clear();
        foreach (InputKey key in Keys)
        {
            if (!_input.IsDown(key)) _down.Remove(key);
            else if (_down.Add(key)) _pressed.Add(key);
        }
    }

    public bool IsDown(InputKey key) => _down.Contains(key);

    public bool JustPressed(InputKey key) => _pressed.Contains(key);

    public bool IsPopupKeyDown(ModSettings settings) => _input.IsFocused && _input.IsDown(settings.PopupKey);
}

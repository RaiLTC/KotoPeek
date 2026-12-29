using System.Runtime.InteropServices;
using System.Text;
using SkiaSharp;

namespace KotoPeek.Hosting;

/// <summary>
/// Mouse and keys, read from Windows. That way they still work while <see cref="HoldBack"/> keeps them from the game.
/// A game only has to add the wheel, and how to hold back.
/// </summary>
public abstract class WindowsInput : IGameInput
{
    private const int Backspace = 0x08, Enter = 0x0D;
    private const int Digit = 0x30, NumpadDigit = 0x60;

    private static readonly Dictionary<InputKey, int> Codes = new()
    {
        [InputKey.LeftButton] = 0x01,
        [InputKey.RightButton] = 0x02,
        [InputKey.Escape] = 0x1B,
        [InputKey.Settings] = 0x77
    };

    private static readonly Dictionary<int, char> TypedCodes = CreateTypedCodes();

    private static readonly Dictionary<string, int> KeyCodes = KeyNames.CreateCodes();

    private readonly string? _windowClass;
    private readonly HashSet<int> _typedDown = new();
    private readonly List<char> _typed = new();
    private IntPtr _window;

    /// <param name="windowClass">
    /// What Windows calls the kind of window that the game has, such as "UnityWndClass".
    /// Only needed when the game opens other windows too.
    /// </param>
    protected WindowsInput(string? windowClass = null) => _windowClass = windowClass;

    public virtual string DefaultPopupKey => "Left Alt";

    public SKPoint Mouse { get; private set; }

    public abstract float Wheel { get; }

    public virtual bool IsFocused => IsGameWindow(GetForegroundWindow());

    public virtual bool IsPointerVisible => true;

    public abstract bool HoldBack { get; set; }

    /// <summary>The size that the game draws in. It can be another one than its window has.</summary>
    protected abstract SKSizeI ScreenSize { get; }

    public virtual void Update()
    {
        if (IsFocused && !IsGameWindow(_window))
        {
            IntPtr front = GetForegroundWindow();
            _window = IsGameWindow(front) ? front : IntPtr.Zero;
        }
        UpdateMouse();
        UpdateTyped();
    }

    public bool IsDown(InputKey key) => IsCodeDown(Codes[key]);

    public bool KnowsKey(string name) => KeyCodes.ContainsKey(name);

    public bool IsDown(string keyName) => KeyCodes.TryGetValue(keyName, out int code) && IsCodeDown(code);

    public string? FindPressedKey() => KeyCodes.FirstOrDefault(key => IsCodeDown(key.Value)).Key;

    public IEnumerable<char> GetTyped() => _typed;

    private static Dictionary<int, char> CreateTypedCodes()
    {
        var codes = new Dictionary<int, char> { [Backspace] = '\b', [Enter] = '\r' };
        for (int i = 0; i < 10; i++) codes[Digit + i] = codes[NumpadDigit + i] = (char)('0' + i);
        return codes;
    }

    private void UpdateMouse()
    {
        if (!GetCursorPos(out Point point) || !ScreenToClient(_window, ref point) || !GetClientRect(_window, out Box box)) return;
        if (box.Right <= 0 || box.Bottom <= 0) return;
        SKSizeI screen = ScreenSize;
        Mouse = new SKPoint(point.X * (float)screen.Width / box.Right, point.Y * (float)screen.Height / box.Bottom);
    }

    private void UpdateTyped()
    {
        _typed.Clear();
        foreach (var (code, character) in TypedCodes)
        {
            if (!IsCodeDown(code)) _typedDown.Remove(code);
            else if (_typedDown.Add(code)) _typed.Add(character);
        }
    }

    private bool IsCodeDown(int code) => IsFocused && (GetAsyncKeyState(code) & 0x8000) != 0;

    // The first window can be a splash screen or belong to another program
    private bool IsGameWindow(IntPtr window)
    {
        if (window == IntPtr.Zero || !IsWindow(window)) return false;
        GetWindowThreadProcessId(window, out uint process);
        if (process != GetCurrentProcessId()) return false;
        if (_windowClass == null) return true;
        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString() == _windowClass;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int size);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentProcessId();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr window, ref Point point);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr window, out Box box);

    private struct Point
    {
        public int X, Y;
    }

    private struct Box
    {
        public int Left, Top, Right, Bottom;
    }
}

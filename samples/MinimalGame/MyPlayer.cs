using KotoPeek.Hosting;
using SkiaSharp;

namespace MinimalGame;

/// <summary>A pretend player. A real game derives from <see cref="WindowsInput"/> instead.</summary>
public sealed class MyPlayer : IGameInput
{
    public SKPoint Mouse { get; set; }
    public string HeldKey { get; set; } = "";
    public HashSet<InputKey> Down { get; } = new();
    public string Typed { get; set; } = "";
    public float Wheel { get; set; }

    public string DefaultPopupKey => "Left Alt";
    public bool IsFocused => true;
    public bool IsPointerVisible => true;
    public bool HoldBack { get; set; }

    public void Update() { }
    public bool IsDown(InputKey key) => Down.Contains(key);
    public bool KnowsKey(string name) => name is "Left Alt" or "V";
    public bool IsDown(string keyName) => HeldKey == keyName;
    public string? FindPressedKey() => HeldKey == "" ? null : HeldKey;
    public IEnumerable<char> GetTyped() => Typed;
}

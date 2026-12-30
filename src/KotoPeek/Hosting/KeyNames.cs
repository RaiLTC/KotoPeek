using System.Runtime.InteropServices;

namespace KotoPeek.Hosting;

/// <summary>The names of all keys that can be the pop-up key, with their codes in Windows.</summary>
internal static class KeyNames
{
    private const int CodeToCharacter = 2;
    private const int Backspace = 0x08, Enter = 0x0D, NumpadZero = 0x60;

    /// <summary>Keys whose character depends on the keyboard, such as ; or ö.</summary>
    private static readonly int[] CharacterKeys = { 0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0, 0xDB, 0xDC, 0xDD, 0xDE, 0xDF, 0xE2 };

    public static Dictionary<string, int> CreateCodes()
    {
        var codes = new Dictionary<string, int>
        {
            ["Left Alt"] = 0xA4,
            ["Right Alt"] = 0xA5, // before Left Ctrl, because Alt Gr presses both
            ["Left Ctrl"] = 0xA2,
            ["Right Ctrl"] = 0xA3,
            ["Left Shift"] = 0xA0,
            ["Right Shift"] = 0xA1,
            ["Middle Mouse"] = 0x04,
            ["Mouse 4"] = 0x05,
            ["Mouse 5"] = 0x06,
            ["Space"] = 0x20,
            ["Tab"] = 0x09,
            ["Enter"] = Enter,
            ["Backspace"] = Backspace,
            ["Caps Lock"] = 0x14,
            ["Insert"] = 0x2D,
            ["Delete"] = 0x2E,
            ["Home"] = 0x24,
            ["End"] = 0x23,
            ["Page Up"] = 0x21,
            ["Page Down"] = 0x22,
            ["Left"] = 0x25,
            ["Up"] = 0x26,
            ["Right"] = 0x27,
            ["Down"] = 0x28,
            ["Numpad *"] = 0x6A,
            ["Numpad +"] = 0x6B,
            ["Numpad -"] = 0x6D,
            ["Numpad ."] = 0x6E,
            ["Numpad /"] = 0x6F
        };
        for (char letter = 'A'; letter <= 'Z'; letter++) codes[letter.ToString()] = letter;
        for (int digit = 0; digit <= 9; digit++)
        {
            codes[digit.ToString()] = '0' + digit;
            codes[$"Numpad {digit}"] = NumpadZero + digit;
        }
        for (int number = 1; number <= 12; number++)
            if (number != 8) codes[$"F{number}"] = 0x6F + number; // F8 opens the settings
        foreach (int code in CharacterKeys)
        {
            var character = (char)(MapVirtualKey(code, CodeToCharacter) & 0xFFFF);
            if (character > ' ') codes.TryAdd(char.ToUpperInvariant(character).ToString(), code);
        }
        return codes;
    }

    /// <summary>What can be typed into the fields of the settings, see <see cref="IGameInput.GetTyped"/>.</summary>
    public static Dictionary<int, char> CreateTypedCodes()
    {
        var codes = new Dictionary<int, char> { [Backspace] = '\b', [Enter] = '\r' };
        for (int digit = 0; digit <= 9; digit++) codes['0' + digit] = codes[NumpadZero + digit] = (char)('0' + digit);
        for (char letter = 'A'; letter <= 'F'; letter++) codes[letter] = char.ToLowerInvariant(letter);
        return codes;
    }

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(int code, int kind);
}

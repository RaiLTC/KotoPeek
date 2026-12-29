using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KotoPeek.Unity;

/// <summary>Starts KotoPeek with BepInEx. Derive from it for each game, and add the BepInPlugin attribute.</summary>
public abstract class UnityPlugin : BaseUnityPlugin
{
    private UnityRunner? _runner;

    protected abstract UnityAdapter CreateAdapter(GameObject parent, Action<string> log);

    private void Awake()
    {
        string folder = Path.GetDirectoryName(Info.Location)!;
        ManualLogSource log = Logger;
        LoadDrawingLibrary(folder);
        // The game may remove objects made this early, so it is made with the first scene
        SceneManager.sceneLoaded += (_, _) =>
        {
            if (_runner) return;
            _runner = UnityRunner.Create(folder, parent => CreateAdapter(parent, Write), Write);
        };

        void Write(string message) => log.LogInfo(message);
    }

    /// <summary>The drawing library is not where the game looks for such files, so it has to be loaded first.</summary>
    public static void LoadDrawingLibrary(string folder)
    {
        string path = Path.Combine(folder, "libSkiaSharp.dll");
        if (LoadLibrary(path) == IntPtr.Zero)
            throw new DllNotFoundException($"Can't load {path}, error {Marshal.GetLastWin32Error()}");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibrary(string path);
}

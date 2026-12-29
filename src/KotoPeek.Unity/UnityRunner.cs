using KotoPeek.Hosting;
using UnityEngine;

namespace KotoPeek.Unity;

/// <summary>Calls KotoPeek in every frame of the game.</summary>
public sealed class UnityRunner : MonoBehaviour
{
    private UnityAdapter? _game;
    private KotoPeekMod? _mod;

    /// <param name="folder">Where the settings and dictionaries are.</param>
    /// <param name="createAdapter">Makes the adapter of the game. It gets the object that everything is drawn on.</param>
    public static UnityRunner Create(string folder, Func<GameObject, UnityAdapter> createAdapter, Action<string> log)
    {
        var parent = new GameObject("KotoPeek") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(parent);
        var runner = parent.AddComponent<UnityRunner>();
        runner._game = createAdapter(parent);
        runner._mod = new KotoPeekMod(runner._game, folder, log);
        return runner;
    }

    private void Update()
    {
        _game?.StartFrame();
        _mod?.Update(Time.unscaledDeltaTime);
    }

    private void LateUpdate()
    {
        _mod?.ColorWords();
        _game?.EndFrame();
    }

    private void OnDestroy() => _mod?.Dispose();
}

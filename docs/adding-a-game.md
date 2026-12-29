# Add your own game

A game needs one class that answers a few questions: which texts are on screen, where their characters are, and how to draw, listen to keys and play a sound. KotoPeek does the rest.

- [Which way?](#which-way)
- [Unity with BepInEx](#unity-with-bepinex)
- [Any other game](#any-other-game)
- [Extras](#extras)
- [When something doesn't work](#when-something-doesnt-work)

## Which way?

| Your game | Do this |
| --- | --- |
| Unity 2021.2 or newer, 64-bit, `Mono` | [Unity with BepInEx](#unity-with-bepinex), about 20 lines |
| Unity, `IL2CPP` (it has a `GameAssembly.dll`) | Not ready-made. BepInEx 6 loads .NET 6 plugins there, so `src/KotoPeek` should work, but nobody has tried it and `src/KotoPeek.Unity` needs changes. |
| Older Unity | Not possible for now, because it can't load .NET Standard 2.1 |
| Another engine with .NET mods, such as SMAPI | [Any other game](#any-other-game) |

For the ready-made Unity way, the game also has to show its text with TextMesh Pro and read keys with Unity's Input System. Look for `Unity.TextMeshPro.dll` and `Unity.InputSystem.dll` in `<Game>_Data/Managed`. If one is missing, replace that part (`TmpScreen` or `UnityInput`) with your own class.

## Unity with BepInEx

[KotoPeek - Dave the Diver](https://github.com/RaiLTC/KotoPeek-DaveTheDiver) is a complete example.

**1.** Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) in the game and start the game once.

**2.** Make a repository with KotoPeek inside:

```
git init KotoPeek-MyGame
cd KotoPeek-MyGame
git submodule add https://github.com/RaiLTC/KotoPeek
```

**3.** Add `src/KotoPeek.MyGame.csproj`, with the folder of your game:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <GameFolder>C:\Program Files (x86)\Steam\steamapps\common\My Game</GameFolder>
    <GameAssemblies>$(GameFolder)\MyGame_Data\Managed</GameAssemblies>
  </PropertyGroup>

  <Import Project="..\KotoPeek\src\KotoPeek.Unity\KotoPeek.Unity.props" />
</Project>
```

**4.** Add `src/Plugin.cs`. This is already enough to look up words:

```csharp
using BepInEx;
using KotoPeek.Unity;
using UnityEngine;

namespace KotoPeek.MyGame;

[BepInPlugin("yourname.kotopeek.mygame", "KotoPeek for My Game", "1.0.0")]
public sealed class Plugin : UnityPlugin
{
    protected override UnityAdapter CreateAdapter(GameObject parent, Action<string> log) => new MyGameAdapter(parent);
}

internal sealed class MyGameAdapter : UnityAdapter
{
    public MyGameAdapter(GameObject parent) : base(parent) { }
}
```

**5.** Run `dotnet build src -c Release`, and copy everything in `src/bin/Release/netstandard2.1` to `BepInEx/plugins/KotoPeek` in the game.

**6.** Start the game. Press F8 for the settings, and hold Left Alt over a word.

After that, tell it more about the game by overriding these in your adapter:

| Override | What you get |
| --- | --- |
| `DialogueBoxOf(text)` | The ♂ / ♀ button stays above the box during dialogues |
| `SpeakerOf(text)` | Each character can keep a voice of their own |
| `SetPaused(isPaused)` | By default, the time in the game stops while a window is open. Change it if your game needs something else. |

## Any other game

[`samples/MinimalGame`](../samples/MinimalGame) has all of this in about 200 lines.

**1.** Reference `src/KotoPeek/KotoPeek.csproj` and `lib/SkiaSharp.dll`, and see that `lib/libSkiaSharp.dll` can be found when your mod is loaded.

**2.** Derive from `GameAdapter` and give it four things:

| Interface | What it has to do |
| --- | --- |
| `IGameScreen` | List the Japanese texts that can be seen, and color words in them |
| `IGameText` | One text: what it says, and the box around each character |
| `IGameCanvas`, `IGamePicture` | Show a picture over the game, and fill a box |
| `IGameInput` | Mouse, wheel and keys, and which key the player pressed when they pick a new pop-up key. On Windows, derive from `WindowsInput`, which does most of it. |
| `IGameSound` | Play a sound |

All places are in **pixels from the top left of the screen**, also when the game counts from the bottom.

**3.** Start it, and call it each frame:

```csharp
var mod = new KotoPeekMod(new MyGameAdapter(), folder, log);

// Each frame, with the real time since the last one, also while the game is paused:
mod.Update(seconds);

// Each frame, after the game has drawn its texts:
mod.ColorWords();

// At the end:
mod.Dispose();
```

`folder` is where the settings and the `dictionaries` folder are.

Finding the text is the real work. Two ways that work well:

- **Ask the engine** for its text objects, as `src/KotoPeek.Unity/TmpScreen.cs` does.
- **Listen to the function that draws text**, and remember what was drawn where. This suits games without text objects, such as those made with MonoGame.

## Extras

- **A theme that looks like the game:** `Themes.Add(new ThemeChoice(...))` before the mod starts, and `DefaultTheme` to make it the first one. A `Theme` is a list of colors. For special frames, derive from `Skin`; `IGameImages` and `StretchedImage` help to draw them with images from the running game. Don't put images of the game into your repository.
- **Male or female voices:** return the characters in `CharacterVoices` (`true` for male). Characters that aren't in it use the voice that is picked in the settings.
- **Voices that stay with a save:** in `Start`, keep `mod.CharacterVoices`, and call `StartNewGame`, `LoadFrom(slot)` and `SaveTo(slot)` when the game does that. KotoPeek never changes the save itself.
- **Furigana of the game:** if you can hide it, return `true` in `HasFurigana` and follow `settings.Furigana` in `ApplySettings`. `IGameText.Text` must not contain furigana.
- **A way to support you:** return the address of your page in `SupportLink`, and the settings get a "Buy me a coffee" button at the bottom.
- **Another website for words:** add a class with `IWordService`, like `Jiten.cs`.

## When something doesn't work

| What you see | Look here |
| --- | --- |
| Nothing at all, not even with F8 | `BepInEx/LogOutput.log`. `libSkiaSharp.dll` has to be next to your plugin. |
| F8 works, but words don't react | `IGameScreen.Texts` is empty, or `IsPointerVisible` is false |
| The wrong word is marked | The boxes of `GetCharacters` don't match the screen, or their index doesn't match `Text` |
| Words are split in odd ways | Without a website, words come from your dictionaries, so install one that has words |
| The game reacts to clicks in the window | `HoldBack` has to keep mouse and keys from the game |

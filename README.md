# KotoPeek

Look up Japanese words inside games. Hold a key over a word and a window shows its reading, pitch accent, frequency, meaning and the explanations of your own dictionaries. Words can have the color of how well you know them on Jiten or JPDB, and [VOICEVOX](https://voicevox.hiroshiba.jp) can read lines aloud, as long as it is installed and open.

This repository is the part that is the same for every game. **To play, get the version for your game:**

| Game | Get it |
| --- | --- |
| Dave the Diver | [KotoPeek - Dave the Diver](https://github.com/RaiLTC/KotoPeek-DaveTheDiver) |

**To add a game, see [Add your own game](docs/adding-a-game.md).** You only write what is special about that game: where its text is, how to draw on it, and its keys. The windows, dictionaries, websites, voices and settings are already here.

## What is in here

| Folder | What it does |
| --- | --- |
| `src/KotoPeek` | KotoPeek itself. It knows nothing about any game or engine. |
| `src/KotoPeek/Hosting` | Where a game connects: `GameAdapter`, the `IGame…` interfaces, and `KotoPeekMod`, which runs everything |
| `src/KotoPeek/Lookup` | Dictionaries in Yomitan's format: reading them, finding words, updating them |
| `src/KotoPeek/Services` | Jiten and JPDB, and splitting text into words without a website |
| `src/KotoPeek/Voice` | VOICEVOX, sound files, and a voice for each character |
| `src/KotoPeek/UI` | The windows, themes and fonts |
| `src/KotoPeek/Settings` | The settings file |
| `src/KotoPeek.Unity` | Ready-made connection for Unity games with BepInEx 5 |
| `samples/MinimalGame` | The smallest "game" with KotoPeek. It needs no game to run. |
| `tests/KotoPeek.Tests` | Tests. They use made-up answers and contact no website. |

## Build

You need the [.NET SDK](https://dotnet.microsoft.com/download) 9.0.200 or newer, on Windows.

```
dotnet build
dotnet test
dotnet run --project samples/MinimalGame
```

The sample saves a picture of its screen and tells you where. Put a [Yomitan](https://yomitan.wiki/dictionaries/) dictionary into the `dictionaries` folder next to it to see it in the window.

The code follows the [.NET conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions), which `.editorconfig` checks while building. `dotnet format` fixes most of what it finds.

## Licence

[Apache 2.0](LICENSE): use it, change it and share it, also in your own mods. Keep the [notice](NOTICE), and credit RaiLTC where people can see it, preferably on a credits page. Link to where you got it: this page or the mod's page. For example:

> Built on [KotoPeek](https://github.com/RaiLTC/KotoPeek) by RaiLTC

KotoPeek contains Noto Sans JP, SkiaSharp, Concentus and System.Text.Json, see [their licences](THIRD-PARTY-LICENSES.md).

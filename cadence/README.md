# Cadence

Cadence 1.0.0 is a Windows x64 practice tool for local A Dance of Fire and Ice charts. It previews a key sequence and synchronizes keyboard input with the foreground game window. Use it for private practice and editor testing. Do not submit automated runs as personal scores.

- [Cadence-Windows.zip](./Cadence-Windows.zip) includes the unsigned self-contained app, a Korean guide, notices, and a silent 72-note test level. [Download the ZIP directly](https://media.githubusercontent.com/media/kimhapool/Kixha-s-RQH/main/cadence/Cadence-Windows.zip).
- [source/](./source/) contains the C# projects, [build instructions](./source/BUILD.md) and chart tests.
- [한국어 사용법](./source/사용법.txt) explains setup, controls and removal.

## Play a local chart

1. Extract the ZIP and run Cadence.exe. Drop an .adofai file into the app. Click the density graph to choose a preview point. Click a key to rebind it.
2. For automatic detection, close the game and use **Link 설치**. If absent, the app downloads the pinned [BepInEx 5 release](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) from GitHub and checks its SHA-256. It adds the loader and CadenceLink.dll to the game directory. Removing Link leaves BepInEx installed.
3. Open the same chart in ADOFAI, arm the app with F6, return to the game, and start the level. Press F8 to stop. Without Link, choose **첫 타 Space** and strike the first playable tile with Space. In that mode, stop manually if a run fails.
4. The two configurable presets approximate the [Jipper](https://adofaiwiki.com/w/Jipper) and [Snow](https://adofaiwiki.com/w/%EC%8A%A4%EB%85%B8%EC%96%B4) inward styles. Snow also uses staircases for fast passages based on an [earlier description](https://adofaiwiki.com/w/%EC%8A%A4%EB%85%B8%EC%96%B4?uuid=734ab7a4-48b3-400b-8d79-17e760cac50c). Hand preference and transitions are estimates.

![Cadence chart view](./source/Cadence.png)

## Verification

The chart parser and both key plans ran against 136 local files. Two synthetic charts reached Won in the installed Windows build's editor on a test copy, including timing changes and a 2,200 BPM passage. The live tests used the playback engine and plugin. The standalone package was separately tested for chart loading and preview. Game updates, mods, unusual events and keyboard limits may affect results.

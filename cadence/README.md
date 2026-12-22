# Cadence

Cadence 1.1.0 is a Windows x64 practice tool for local A Dance of Fire and Ice charts. It previews a key sequence and synchronizes keyboard input with the foreground game window. Use it for private practice and editor testing. Do not submit automated runs as personal scores.

- [Cadence-Windows.zip](./Cadence-Windows.zip) includes the unsigned self-contained app, the UMM mod ZIP, a Korean guide, notices, and a silent 72-note test level. [Download the ZIP directly](https://media.githubusercontent.com/media/kimhapool/Kixha-s-RQH/main/cadence/Cadence-Windows.zip).
- [source/](./source/) contains the C# projects, [build instructions](./source/BUILD.md) and chart tests.
- [한국어 사용법](./source/사용법.txt) explains setup, controls and removal.

## Play a local chart

1. Extract the ZIP and run Cadence.exe. Drop an .adofai file into the app. Click the density graph to select a preview point. Click a key to bind it, click the same slot again to cancel, or right-click to select from a list.
2. For automatic detection use Unity Mod Manager (UMM) for ADOFAI. With the game closed, select **UMM에 추가** in Cadence or drop [CadenceLink-UMM.zip](https://media.githubusercontent.com/media/kimhapool/Kixha-s-RQH/main/cadence/CadenceLink-UMM.zip) into the UMM Mods tab. Choose one method. The plugin goes into Mods/CadenceLink. Cadence does not install or reconfigure loaders.
3. Check that Cadence Link is enabled in UMM. Open the same chart in ADOFAI, arm the app with F6, return to the game, and start the level. F8 stops playback by default. If assigned to a slot, the stop button shows an available replacement. Without Link, choose **첫 타 Space** and strike the first playable tile with Space. In that mode, stop manually if a run fails.
4. The app distinguishes left/right Alt, Ctrl and Shift, main/keypad Enter, and navigation/keypad keys. Tab, backslash and Esc can be bound. Windows, IMEs, game shortcuts and keyboard firmware may consume certain inputs or perform their usual actions.
5. The two configurable presets approximate the [Jipper](https://adofaiwiki.com/w/Jipper) and [Snow](https://adofaiwiki.com/w/%EC%8A%A4%EB%85%B8%EC%96%B4) inward styles. Snow also uses staircases for fast passages based on an [earlier description](https://adofaiwiki.com/w/%EC%8A%A4%EB%85%B8%EC%96%B4?uuid=734ab7a4-48b3-400b-8d79-17e760cac50c). Hand preference and transitions are estimates.

![Cadence chart view](./source/Cadence.png)

## Verification

The chart parser and both key plans ran against 136 local files. Checks covered 146 selectable keys, persisted settings, scan codes, extended-key flags, key releases, and stop-key collisions. In a separate game copy, UMM 0.34.0 loaded Cadence Link and reported the timing of the included 72-note chart. Game updates, mods, unusual events and keyboard limits may affect results.

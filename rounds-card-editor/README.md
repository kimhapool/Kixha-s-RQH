# ROUNDS Card Editor

Windows mod for **Old ROUNDS** on Steam, tested on build 6707853 with BepInEx 5. Version 0.3.0 adds separate Forever and Wait blocks to the Korean card editor. Create event scripts, stack traits, replace card art, adjust numeric values on existing cards and export the entire weighted selection as one `.cardpack`.

- [RoundsCardEditor-Windows.zip](./RoundsCardEditor-Windows.zip) contains the plugin, installer, illustrated Korean guide and sample packs.
- [source/](./source/) contains the matching C# source, build instructions, tests and examples.
- Use your own Steam installation. The ZIP does not contain ROUNDS or its assemblies.

## Install and try a card

1. Close the game. In the Steam properties for ROUNDS, select **old-rounds-for-mods** under Betas and let Steam finish updating.
2. Extract the ZIP and run `Install.cmd`. The installer downloads and verifies BepInExPack_ROUNDS 5.4.1901 if needed. For an existing BepInEx 5 profile, copy `BepInEx/plugins/Kixha.CardEditor.dll` to that profile’s plugins folder. Keep just one copy.
3. On the main menu, select **Card Editor** or press **F8**. Choose **Import** and open [Pulse.cardpack](./source/examples/Pulse.cardpack). Import applies the pack immediately. Export any changes you want to keep first.
4. Select **새 카드 추가 → 실행 테스트 → 획득**. The sample heals 3 HP every half second while health is at or below 60%. Use **제어** to drag either block into a script. Click the number in the Wait block to change its duration.

![Pulse in the in-game editor](./source/docs/pulse.png)

## Checks and limits

Tests in Old ROUNDS covered input isolation, card registration, numeric changes, block snapping, saving a delay, preview pause and resume, and the player timer with an isolated test character. The two older packs, [Circuit](./source/examples/Circuit.cardpack) and [Orbit](./source/examples/Orbit.cardpack), are also included. Use the same game and mod versions and import the same pack on each PC. The mod does not send files to other players. Full matches and multiplayer across separate PCs remain unverified.

See the [Korean guide](./source/README.md) for controls, limits, building and removal.

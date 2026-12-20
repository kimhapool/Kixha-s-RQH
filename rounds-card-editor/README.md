# ROUNDS Card Editor

Windows mod for **Old ROUNDS** on Steam, tested on build 6707853 with BepInEx 5. Version 0.3.1 adds signed multipliers, multiple actions and traits in one Forever loop, and block editing for stock cards. Apply edits to the original slot or keep a separate copy. Export the scripts, images, linked effects and draw weights together as a single `.cardpack`.

- [RoundsCardEditor-Windows.zip](./RoundsCardEditor-Windows.zip) contains the plugin, installer, illustrated Korean guide and sample packs.
- [source/](./source/) contains the matching C# source, build instructions, tests and examples.
- Use your own Steam installation. The ZIP does not contain ROUNDS or its assemblies.

## Install and try a card

1. Close the game. In the Steam properties for ROUNDS, select **old-rounds-for-mods** under Betas and let Steam finish updating.
2. Extract the ZIP and run `Install.cmd`. The installer downloads and verifies BepInExPack_ROUNDS 5.4.1901 if needed. For an existing BepInEx 5 profile, copy `BepInEx/plugins/Kixha.CardEditor.dll` to that profile’s plugins folder. Keep just one copy.
3. On the main menu, select **Card Editor** or press **F8**. Choose **Import** and open [Reverse.cardpack](./source/examples/Reverse.cardpack). Import applies the pack immediately. Export any changes you want to keep first.
4. Open **새 카드 추가** to see a modified BARRAGE clone that shoots backwards and continuously grants a shield, resets the block cooldown and grants jumps. A Wait block is optional.
5. To edit a stock card, choose **기존 카드 수정 → 코드 수정**. Use **원본에 적용** to apply your edits to its original slot or **새 카드로 복제** to make a separate copy. Special effects reference the installed game's components.

![BARRAGE in the block editor](./source/docs/stockcode.png)

## Checks and limits

Tests in Old ROUNDS covered input isolation, card registration, numeric changes, block snapping, saving a delay, preview pause and resume, and the player timer with an isolated test character. The tests also covered all 67 stock templates, real projectile velocity at −2× speed and a no-wait shield loop. Additional examples [Pulse](./source/examples/Pulse.cardpack), [Circuit](./source/examples/Circuit.cardpack) and [Orbit](./source/examples/Orbit.cardpack) are also included. Use the same game and mod versions and import the same pack on each PC. The mod does not send files to other players. Full matches and multiplayer across separate PCs remain unverified.

See the [Korean guide](./source/README.md) for controls, limits, building and removal.

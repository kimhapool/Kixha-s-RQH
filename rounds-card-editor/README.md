# ROUNDS Card Editor

Windows mod for **Old ROUNDS** on Steam, tested on build 6707853 with BepInEx 5. Version 0.4.0 adds editable stock effect graphs, per-projectile events, absolute value assignment and custom variables. Apply edits to the original slot or keep a separate copy. Save scripts, variable defaults and scopes, images and draw weights together as a single `.cardpack`.

- [RoundsCardEditor-Windows.zip](./RoundsCardEditor-Windows.zip) contains the plugin, installer, illustrated Korean guide and sample packs.
- [source/](./source/) contains the matching C# source, build instructions, tests and examples.
- Use your own Steam installation. The ZIP does not contain ROUNDS or its assemblies.

## Install and try a card

1. Close the game. In the Steam properties for ROUNDS, select **old-rounds-for-mods** under Betas and let Steam finish updating.
2. Extract the ZIP and run `Install.cmd`. The installer downloads and verifies BepInExPack_ROUNDS 5.4.1901 if needed. For an existing BepInEx 5 profile, copy `BepInEx/plugins/Kixha.CardEditor.dll` to that profile’s plugins folder. Keep just one copy.
3. On the main menu, select **Card Editor** or press **F8**. Choose **Import** and open [Bloom.cardpack](./source/examples/Bloom.cardpack). Import applies the pack immediately. Export any changes you want to keep first.
4. Open **새 카드 추가 → 실행 테스트 → 새 탄환**. Each shot starts at size 1, grows with distance and stops at 3.25. The counter is shared across shots. Choose **변수 → 변수 만들기 · 관리** to edit initial values and scopes.
5. To edit a stock card, choose **기존 카드 수정 → 코드 수정**. Use **원본에 적용** to apply your edits to its original slot or **새 카드로 복제** to make a separate copy. Open GROW to change its distance condition or growth formula. In TACTICAL RELOAD you can reorder the block trigger, insert a delay or replace the reload action. Engine operations such as collision and targeting still use installed components.

![Editable growth formula](./source/docs/editGrow.png)

## Checks and limits

Tests in Old ROUNDS covered input isolation, card registration, numeric changes, block snapping, saving a delay, preview pause and resume, and the player timer with an isolated test character. The tests also covered all 67 stock templates, real projectile velocity at −2× speed and a no-wait shield loop. The in-game checks also covered sequential GROW shots, a variable-driven explosion and a delayed replacement event. Additional examples [Reverse](./source/examples/Reverse.cardpack), [Pulse](./source/examples/Pulse.cardpack), [Circuit](./source/examples/Circuit.cardpack) and [Orbit](./source/examples/Orbit.cardpack) are also included. Use the same game and mod versions and import the same pack on each PC. The mod does not send files to other players. Full matches and multiplayer across separate PCs remain unverified.

See the [Korean guide](./source/README.md) for controls, limits, building and removal.

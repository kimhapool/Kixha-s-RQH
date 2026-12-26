# ROUNDS Card Editor

Windows mod for **Old ROUNDS** on Steam, tested on build 6707853 with BepInEx 5. Version 0.6.1 restores missing custom cards before draws and on Photon receipt. All 67 stock cards can be linked to their original in-game effects. Combine them in a single pick, import just their effects or stats, or expand supported formulas into editable blocks. The editor includes adjustable targeting, line-of-sight checks, hit selection and bounce formulas. Custom cards use the same deck and draw rules as stock cards. The new file format removes the separate draw ratio and reads earlier packs.

- [RoundsCardEditor-Windows.zip](./RoundsCardEditor-Windows.zip) contains the plugin, installer, illustrated Korean guide and sample packs.
- [source/](./source/) contains the matching C# source, build instructions, tests and examples.
- Use your own Steam installation. The ZIP does not contain ROUNDS or its assemblies.

## Install and try a card

1. Close the game. In the Steam properties for ROUNDS, select **old-rounds-for-mods** under Betas and let Steam finish updating.
2. Extract the ZIP and run `Install.cmd`. The installer downloads and verifies BepInExPack_ROUNDS 5.4.1901 if needed. For an existing BepInEx 5 profile, copy `BepInEx/plugins/Kixha.CardEditor.dll` to that profile’s plugins folder. Keep just one copy.
3. On the main menu, select **Card Editor** or press **F8**. Choose **Import** and open [Bloom.cardpack](./source/examples/Bloom.cardpack). Import applies the pack immediately. Export any changes you want to keep first.
4. Open **새 카드 추가 → 실행 테스트 → 새 탄환**. Each shot starts at size 1, grows with distance and stops at 3.25. The counter is shared across shots. Choose **변수 → 변수 만들기 · 관리** to edit initial values and scopes.
5. To edit a stock card, choose **기존 카드 수정 → 코드 수정**. Use **원본에 적용** to apply your edits to its original slot or **새 카드로 복제** to make a separate copy. Open GROW to change its distance condition or growth formula. In TACTICAL RELOAD you can reorder the block trigger, insert a delay or replace the reload action. Open HOMING to inspect target selection and visibility, RADAR SHOT for block-triggered aiming, or BOUNCY for collision filtering and reflection.
6. Import [Prism.cardpack](./source/examples/Prism.cardpack) and select **새 카드 추가 → 실행 테스트 → 새 탄환**. Move the target by clicking the grid and toggle the wall. Add editable scripts from **탐색** and **충돌**. The preview is a simplified test scene.
7. Import [Nova.cardpack](./source/examples/Nova.cardpack). Open **새 카드 추가 → 기본 카드** and search for GROW. Click or drag cards onto the workspace. Nova combines GROW, the effect from HOMING and the stats from FASTBALL. Its size formula caps each shot at twice its initial size. Click a card block to switch modes or choose **블록으로 풀기** to edit its formulas. Engine-specific effects can stay linked to the original. Use 0.6.1 on all PCs.
8. For an unmodified original, select **기존 카드 수정 → 원본 연결**. This creates a new card with one **원본 전체** block. Choosing **새 카드로 복제** copies your edited code instead.

## Multiplayer

Import the same pack on each PC. On the editor home screen, check the active custom count and select **추첨 확인** for a local registry check and 1,000 native draws. This test restores the game's random state. During play, the mod compares the 12-character pack code and custom count using Photon player properties. A mismatch or missing reply shows a warning. The game retains its rarity and duplicate rules, so a particular match can still have no custom offers. Check the real count on the home screen or the `Offers` lines in `BepInEx/LogOutput.log`.

![Checking deck and Photon registration](./source/docs/trial.png)

![Combining three stock cards in Nova](./source/docs/nova.png)

![Projectile path and editable reflection math](./source/docs/lab.png)

![Homing target selection](./source/docs/editHoming.png)

![Editable growth formula](./source/docs/editGrow.png)

## Checks and limits

Tests in Old ROUNDS covered input isolation, card registration, numeric changes, block snapping, saving a delay, preview pause and resume, and the player timer with an isolated test character. The tests also covered all 67 stock templates, real projectile velocity at −2× speed and a no-wait shield loop. The in-game checks also covered sequential GROW shots, a variable-driven explosion and a delayed replacement event. Additional examples [Reverse](./source/examples/Reverse.cardpack), [Pulse](./source/examples/Pulse.cardpack), [Circuit](./source/examples/Circuit.cardpack) and [Orbit](./source/examples/Orbit.cardpack) are also included. Use the same game and mod versions and import the same pack on each PC. The mod does not send files to other players. In-game checks covered 1,000 native draws, line of sight with and without a wall, contact selection and cancellation, reflected velocity and the radar preview. Physics queries, final damage and network transport use the installed game. A local Photon room test covered missing entries, duplicate removal and replay of a card creation event from a separate launch. Full matches and multiplayer across separate PCs remain unverified.

See the [Korean guide](./source/README.md) for controls, limits, building and removal.

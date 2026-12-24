# Cadence

Cadence 1.2.8 is a Windows x64 practice tool for local A Dance of Fire and Ice charts. It previews a key sequence and synchronizes keyboard input with the foreground game window. Use it for private practice and editor testing. Do not submit automated runs as personal scores.

- [Cadence-Windows.zip](./Cadence-Windows.zip) includes the unsigned self-contained app, the UMM mod ZIP, a Korean guide, notices, and silent 72-note and 148-note test levels. [Download the ZIP directly](https://media.githubusercontent.com/media/kimhapool/Kixha-s-RQH/main/cadence/Cadence-Windows.zip).
- [source/](./source/) contains the C# projects, [build instructions](./source/BUILD.md) and chart tests.
- [한국어 사용법](./source/사용법.txt) explains setup, controls and removal.

## Play a local chart

1. Extract the ZIP and run Cadence.exe. Drop an .adofai file into the app. Click the density graph to select a preview point. Click a key to bind it, click the same slot again to cancel, or right-click to select from a list.
2. For automatic detection use Unity Mod Manager (UMM) for ADOFAI. With the game closed, select **UMM에 추가** in Cadence or drop [CadenceLink-UMM.zip](https://media.githubusercontent.com/media/kimhapool/Kixha-s-RQH/main/cadence/CadenceLink-UMM.zip) into the UMM Mods tab. Choose one method. The plugin goes into Mods/CadenceLink. Cadence does not install or reconfigure loaders.
3. Check that Cadence Link is enabled in UMM. Open the same chart in ADOFAI, arm the app with F6, return to the game, and start the level. F8 stops playback by default. If assigned to a slot, the stop button shows an available replacement. Without Link, choose **첫 타 Space** and strike the first playable tile with Space. In that mode, stop manually if a run fails.
4. The app distinguishes left/right Alt, Ctrl and Shift, main/keypad Enter, and navigation/keypad keys. Tab, backslash and Esc can be bound. Windows, IMEs, game shortcuts and keyboard firmware may consume certain inputs or perform their usual actions.
5. The two configurable presets approximate the [Jipper](https://adofaiwiki.com/w/Jipper) and [Snow](https://adofaiwiki.com/w/%EC%8A%A4%EB%85%B8%EC%96%B4) inward styles. Snow also uses staircases in the grouped mode based on an [earlier description](https://adofaiwiki.com/w/%EC%8A%A4%EB%85%B8%EC%96%B4?uuid=734ab7a4-48b3-400b-8d79-17e760cac50c). Hand preference and transitions are estimates.

## Fingering in 1.2.8

For the 3,585-note version of **HELLO BPM 2021**, select **지퍼 → 양손 동타 → 16 keys**. The app checks the chart path, timing span and playable notes. This arrangement uses estimated key counts from 24 sections of [Jipper’s 1.2× video](https://www.youtube.com/watch?v=Cerqvur1e6o). The exact order within each section and the timing of chords are inferred. Extra key presses are omitted. Changing speed preserves the sequence and follows the chart clock.

On other charts the Jipper planner looks ahead to the end of a sprint, evaluates complete hand movements and spreads repeated notes around transitions. It checks 16-note passages at 2,000 effective BPM and above for fingers carrying too many notes. Holds and explicit chords take priority.

In two- and four-key passages, the planner prefers to spread taps across nearby fingers when a key approaches 500 BPM. This preference never delays a tap or stops playback. Eight or more keys have no such limit. In a 16-key run the fingers work inward in vertical pairs. Number the rows 1–8 and 9–16. The first group pairs 1+9 with 8+16, followed by 2+10 with 7+15, 3+11 with 6+14 and 4+12 with 5+13. At a 16-key limit, 12-note runs use the full top row and either the outer or inner four bottom keys. The planner compares both choices against the preceding and following presses to minimize rapid finger reuse. It can repeat either choice. Ordinary taps in two-key passages are capped at 150 ms. Holds retain their chart duration.

Short inward runs use the central keys when available. A six-note run uses 2+7, 3+6, 4+5 and a four-note run uses 3+6, 4+5. An active hold can change the assignment. Outside sustained sprints, with six or more keys available, repeating staircases and switchbacks use the same inward order. Two consecutive short-short-long figures form a six-note sweep. Five-note figures use three fingers on the leading hand and two on the other, then change the lead. The planner checks these phrases before assigning individual chords. At isolated sharp turns, the planner compares the connector interval with nearby beats and brings closely spaced taps together.

The planner measures elapsed time over multiple playable intervals at the selected playback speed before classifying turns. At the 16-key limit it uses these targets for sustained runs. Short endings and transitions can use a different number of keys.

| Effective BPM | Fingering |
| --- | --- |
| 2,000 to below 2,450 | Top eight or 2, 3, 4, 12 and 7, 6, 5, 13 |
| 2,450 to below 2,700 | Nine keys, including an outside extension of the inner eight |
| 2,700 to below 3,100 | Top eight plus 12 and 13 |
| 3,100 to below 3,750 | Top eight plus four lower keys chosen from context |
| 3,750 to 4,300 | Softer vertical pairs with up to 7 ms of timing adjustment per note |
| Above 4,300 | Tighter 16-key vertical sweeps |

In **양손 동타**, the Jipper preset overlaps 1, 2 and 3, finishes on 4 and passes the movement to 8, 7, 6 and 5. Either hand can lead. Repeating short connectors can use adjacent pairs in the order 1+2, 8+7, 3+4, 6+5. The Snow preset keeps mirrored pairs. **양손 교대** keeps the original note times. **한 손씩** also groups shorter figures by hand. The gestures are estimates based on the key overlay in [Jipper’s Hello (BPM) 2021 video](https://www.youtube.com/watch?v=Cerqvur1e6o). Isolated accents use adjacent keys on the next hand, such as 5, 4, 5+6.

**길이** scales ordinary presses from ×1 to ×5. The default ×2 targets 76 ms across tempos. Each step corresponds to 38 ms. Retriggers, modifier combinations and the end of playback can shorten a press. The preview shows the actual down state. Settings → **보조 키 배열 사용** switches between two independent layouts. Cadence Link 1.1.0 is unchanged.

![Cadence chart view](./source/Cadence.png)

## Verification

For 1.2.8, offline plans for a 3,585-note local chart at 1× and 1.2× retained the note count and chronological order with at most 12 ms of displacement. Across 129 local charts at two playback speeds, 21,243 overlapping 16-note windows averaged at least 2,000 BPM. At the 16-key limit, 402 such windows used fewer than eight distinct keys in 1.2.7, versus zero in 1.2.8. These measurements describe the generated plans. There was no live game run for this update.

For 1.2.0, the chart parser and both key plans ran against 136 local files. Checks covered 146 selectable keys, persisted settings, scan codes, extended-key flags, key releases, and stop-key collisions. In a separate game copy, UMM 0.34.0 loaded Cadence Link and reported the timing of the included 72-note chart. The 148-note Inside Eight test and a local 3,585-note chart both reached the win state with the standard layout and a 10-key cap on the latter. These checks do not measure judgment accuracy. Tab support is unchanged. Key handling can vary with the game configuration. Game updates, mods, unusual events and keyboard limits may affect results.

# Tumblo

Shake your phone or tap the dice to roll. Tumblo is an offline, native Android app with Korean controls, two themes and portrait and landscape layouts. It needs no account or network permissions.

- [Download Tumblo 1.1.0](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/tumblo/Tumblo-1.1.0.apk) · [Signed APK](./Tumblo-1.1.0.apk) · Android 8.0 or newer with OpenGL ES 3.0
- [Kotlin source](./source/) · [한국어 사용법](./사용법.md) · [Previous APK 1.0.2](./Tumblo-1.0.2.apk) · [1.0.1](./Tumblo-1.0.1.apk) · [1.0.0](./Tumblo-1.0.0.apk)

| Pick the face count | Mid-roll | Nine D20s |
|:--:|:--:|:--:|
| ![Presets](./screens/v110-06-white-picker.jpg) | ![Shared tray](./screens/v110-01-white-air.jpg) | ![Results](./screens/v110-02-white-twenty.jpg) |

![Landscape](./screens/v110-04-white-landscape.jpg)

## Version 1.1.0

The selector to the left of the quantity lets you choose 2, 4, 6, 8, 10, 12, 20 or 100 sides or enter a whole number of at least 2. Changing the number of sides applies to every die and resets the previous results. The choice persists across launches.

The D2 is a coin and the D3 a triangular prism with three numbered sides. D4 through D100 have individual polygonal faces. Above 100, an indexed drum represents the numbered sectors. The model can evaluate a support point without allocating a vertex for every sector. Its displayed mesh is simplified. Results and totals use arbitrary precision, subject to device resources. Open **결과 상세** to read long numbers in full. Large dice use ten histogram intervals.

## Version 1.0.2

Tap the gear next to the theme icon to open **설정**. The settings panel keeps the theme and shake switches in sync with the main screen. The **크레딧** section reads “Powered By Kixha's R.Q.H”. The panel scrolls when space is limited.

| Light settings | Dark settings |
|:--:|:--:|
| ![Light settings and credits](./screens/v102-02-white-settings.jpg) | ![Dark settings and credits](./screens/v102-04-dark-settings.jpg) |

## Version 1.0.1

The phone icon toggles shake detection on devices with an accelerometer. It starts enabled. The detector listens while the app has focus, looks for a reversal of direction and waits for movement to subside before accepting another gesture. A shake cannot interrupt an open dialog, a roll or a pending sum. The app keeps the theme, count and shake preference on the device.

The new light theme uses porcelain white dice, recessed blue pips, amber sixes and a blue roll button. A hollow center indicates a die waiting for its first roll. After rolling multiple dice, tap the six count to see totals and percentages for every face.

Tap the count to enter a positive integer. For more than nine dice, swipe across the grid or use the arrows. Tap the range to jump to any die. The sum covers every page. Counts above 2,048 use a background calculation. A progress bar and cancel action are available while it runs. Changing the count clears the result.

## How it works

A fresh seed starts each batch. Indexed pseudorandom streams keep individual results consistent with the totals. Only the visible page is rendered. Computing the total takes time proportional to the count. The input accepts positive signed 64-bit values, but extreme counts may take impractically long. Totals use arbitrary precision.

A Kotlin rigid-body solver advances the visible page at 120 simulation steps per second. Gravity, angular velocity, contact impulses, friction and rebounds affect every body in the tray. Pair contacts use a center-axis support approximation. After 950 ms, the app reads the upper face and eases the dice into a grid over 290 ms. The D6 keeps fixed pips. Other polyhedra receive a random numbering offset at launch so differences in face size do not favor particular numbers. The drum uses a random initial sector and the angle at landing. Offscreen pages are sampled from their own deterministic streams and included in the same sum. This is a casual roller, with no claim of certified randomness.

## Build

Use JDK 17 and Android SDK 37. Set `ANDROID_HOME` or add the SDK path to a local `local.properties`. From [source](./source/), run `gradlew.bat testDebugUnitTest lintDebug lintRelease assembleDebug` on Windows or `./gradlew testDebugUnitTest lintDebug lintRelease assembleDebug` on macOS or Linux. For a signed build, set `TUMBLO_STORE` to your keystore path and `TUMBLO_PASS` to its password, use the alias `tumblo`, and run `assembleRelease`. Private signing material is excluded.

## Verification

The signed APK ran on an Android 16 emulator. Checks included large text, rotation, die selection, both themes, simulated shaking and a 101-digit face count. All 14 JVM tests passed including mesh construction, contacts, reproducibility, page totals, large integers and a sampling regression check. Both debug and release Android Lint found no issues.

Physical device checks remain open for shake sensitivity, sustained frame pacing, vibration feel and spoken Korean TalkBack output.

APK SHA-256 `d11bed424f70cbc831dc8c2ceee9337375fc696c53e025125ddaaee2a94b3e00`

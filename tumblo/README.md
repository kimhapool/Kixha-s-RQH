# Tumblo

Shake your phone or tap the dice to roll. Tumblo is an offline, native Android app with Korean controls, two themes and portrait and landscape layouts. It needs no account or network permissions.

- [Download Tumblo 1.0.1](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/tumblo/Tumblo-1.0.1.apk) · [Signed APK](./Tumblo-1.0.1.apk) · Android 8.0 or newer with OpenGL ES 3.0
- [Kotlin source](./source/) · [한국어 사용법](./사용법.md) · [Previous APK 1.0.0](./Tumblo-1.0.0.apk)

| Shake to roll | All nine results | All six faces |
|:--:|:--:|:--:|
| ![In motion](./screens/v101-22-white-shake-motion.jpg) | ![White](./screens/v101-23-white-shake-result.jpg) | ![Distribution](./screens/v101-24-white-breakdown.jpg) |

![Dark landscape](./screens/v101-13-dark-landscape.jpg)

## Version 1.0.1

The phone icon toggles shake detection on devices with an accelerometer. It starts enabled. The detector listens while the app has focus, looks for a reversal of direction and waits for movement to subside before accepting another gesture. A shake cannot interrupt an open dialog, a roll or a pending sum. The app keeps the theme, count and shake preference on the device.

The new light theme uses porcelain white dice, recessed blue pips, amber sixes and a blue roll button. A hollow center indicates a die waiting for its first roll. After rolling multiple dice, tap the six count to see totals and percentages for every face.

Tap the count to enter a positive integer. For more than nine dice, swipe across the grid or use the arrows. Tap the range to jump to any die. The sum covers every page. Counts above 2,048 use a background calculation. A progress bar and cancel action are available while it runs. Changing the count clears the result.

## How it works

A fresh seed starts each batch. Indexed pseudorandom streams keep individual results consistent with the totals. Only the visible page is rendered. Computing the total takes time proportional to the count. The input accepts positive signed 64-bit values, but extreme counts may take impractically long. Totals use arbitrary precision.

An OpenGL ES 3.0 shader draws rounded dice with recessed pips and contact shadows. Each roll chooses a compatible motion from 72 rigid-body trajectories precomputed with Rapier. The app samples the position and orientation in real time. Each die rolls independently in its own cell without collisions between cells.

## Build

Use JDK 17 and Android SDK 37. Set `ANDROID_HOME` or add the SDK path to a local `local.properties`. From [source](./source/), run `gradlew.bat testDebugUnitTest lintDebug lintRelease assembleDebug` on Windows or `./gradlew testDebugUnitTest lintDebug lintRelease assembleDebug` on macOS or Linux. For a signed build, set `TUMBLO_STORE` to your keystore path and `TUMBLO_PASS` to its password, use the alias `tumblo`, and run `assembleRelease`. Private signing material is excluded.

The trajectory data is bundled. To regenerate it, run `npm install` and `npm run simulate` in [source/tools](./source/tools/). This optional offline tool is separate from the Android runtime.

## Verification

The signed package ran on an Android 16 emulator. Checks covered injected accelerometer readings, both themes, rolling from the button and dice, paging, a batch of 1,000,000 dice, cancellation of a billion-die calculation, enlarged text, TalkBack focus and reduced motion. All eight JVM tests passed. Debug and release Android Lint found no issues. Both configurations treat Lint warnings as errors.

Physical device checks remain open for shake sensitivity, sustained frame pacing, vibration feel and spoken Korean TalkBack output.

APK SHA-256 `9650f59ad8f91c18efb70dabf6b8eb72049b2a967ee5c5f517c3dc9184282ca5`

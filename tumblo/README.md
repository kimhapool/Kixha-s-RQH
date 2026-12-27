# Tumblo

Roll one or many six-sided dice on Android. The Korean interface supports portrait and landscape, dark and light themes, and offline operation. No account or network permissions are required.

- [Download Tumblo 1.0.0](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/tumblo/Tumblo-1.0.0.apk) · [Signed APK](./Tumblo-1.0.0.apk) · Android 8.0 or newer, OpenGL ES 3.0
- [Kotlin source](./source/) · [한국어 사용법](./사용법.md)

| One die | Nine dice | Fourteen dice |
|:--:|:--:|:--:|
| ![Single result](./screens/03-dark-result.jpg) | ![Dark](./screens/07-dark-nine.jpg) | ![Light](./screens/14-white-first.jpg) |

![Landscape](./screens/17-white-landscape.jpg)

## Version 1.0.0

Tap the dice or the bottom button to roll. Use minus and plus to adjust the count, or tap the count to enter a positive integer. For more than nine dice, swipe across the dice or use the arrows. Tap the range above the dice to jump to a specific die. The total covers every page. The theme and count are saved locally.

## How it works

A fresh random seed starts each batch. Indexed pseudorandom streams produce the same individual results for both the total and the grid. Only the visible page is rendered. Computing the total takes time proportional to the count. Extremely large counts may take impractically long even though the input supports positive signed 64-bit values. Starting a new roll or changing the count cancels the previous sum.

A native OpenGL ES 3.0 shader draws rounded dice with recessed pips and contact shadows. Each roll chooses a compatible motion from 72 rigid-body trajectories precomputed with Rapier. The app samples the position and orientation in real time. Each die rolls independently in its own cell. There are no collisions between different cells.

## Build

Use JDK 17 and Android SDK 36. Set `ANDROID_HOME` or add the SDK path to a local `local.properties`. From [source](./source/), run `gradlew.bat testDebugUnitTest assembleDebug` on Windows or `./gradlew testDebugUnitTest assembleDebug` on macOS or Linux. For a signed build, set `TUMBLO_STORE` to your keystore path and `TUMBLO_PASS` to its password, use the alias `tumblo`, and run `assembleRelease`. Private signing material is excluded.

The ready-to-use trajectory data is bundled in the source. To regenerate it, run `npm install` and `npm run simulate` in [source/tools](./source/tools/). This optional offline tool is separate from the native Android runtime.

## Verification

The signed package was installed on an Android 16 emulator. Checks covered both themes, rolling from the button and dice, paging, direct entry, a batch of 1,000,000 dice and reduced motion. JVM tests covered 24 starting orientations × 72 trajectories, totals, paging and cancellation. Physical hardware, haptic feel and sustained frame rate on individual phones have not been tested.

APK SHA-256 `549157b285864b2c197c89cc9f2d1d2b7170355044b7cc5a28b2bff68967626f`

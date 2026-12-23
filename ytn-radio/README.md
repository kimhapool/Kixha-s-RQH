# YTN Radio · Red Glass

A Korean single-station Android player for YTN News FM 94.5. This is an independent client, unaffiliated with YTN. It uses the live HLS stream linked by [YTN Radio](https://m.radio.ytn.co.kr/) and the [daily schedule](https://m.radio.ytn.co.kr/timetable.php) in Korea Standard Time. Broadcast audio belongs to its respective rights holders. This repository contains no recordings.

- [YTN-Radio-1.0.1.apk](./YTN-Radio-1.0.1.apk) is the signed package for Android 8.0 or newer. [Download the APK](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/ytn-radio/YTN-Radio-1.0.1.apk).
- [source/](./source/) includes the Gradle project, Android Media3 library service and local player interface.
- [한국어 사용법](./사용법.md) covers playback, the sleep timer and Android Auto eligibility.

## Version 1.0.1

The new [glass Y mark](./YTN-Radio-Logo.png) identifies the launcher, player, notification and media artwork. Install over 1.0.0 to update.

## Playback

Open the app and tap Play. Pause and resume return to the live feed. The service exposes one playable station to compatible media browsers and uses system media controls for background audio. The radio can still play if the schedule is unavailable. Internet access is required. Both station data and stream availability depend on the broadcaster.

## Build

Use JDK 17 and Android SDK 36. From the source directory, run `gradlew.bat assembleDebug` on Windows or `./gradlew assembleDebug` on macOS or Linux. Set ANDROID_HOME to your SDK directory or specify sdk.dir in a local.properties file. The release configuration accepts RED_STORE and RED_PASS for a local signing store with alias redradio. Private signing material is excluded.

## Verification

The release was installed in an Android 16 emulator. The system reported active stereo audio at 22,050 Hz with the screen off. An independent Android MediaBrowser client checked library access and transport controls. A physical vehicle and Google Play distribution have not been verified. The car host chooses the layout.

SHA-256 `728c32ac30c35a5dce989ec14419cf4ee98fdf3e7af30930db2f8bf5c72b986e`

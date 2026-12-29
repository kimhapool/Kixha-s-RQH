# Kixha's Radio App · Red Glass

An independent Android radio player for South Korea. This update extends YTN Radio with a regional frequency dial, station directory, internet playback and an experimental Samsung FM tuner. The original glass Y icon, package and signing identity are retained. The app is unaffiliated with Samsung or the broadcasters. No broadcast recordings are included.

- [Kixha-Radio-2.0.0.apk](./Kixha-Radio-2.0.0.apk) is the signed update for Android 8.0 and newer. [Download the APK](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/ytn-radio/Kixha-Radio-2.0.0.apk).
- [source/](./source/) includes the Gradle project, Android Media3 library service, local player and frequency catalog.
- [한국어 사용법](./사용법.md) covers playback, data sources, the Samsung tuner, limitations and Android Auto.

## Version 2.0.0

Install over 1.0.1. Select a region and tune in 0.1 MHz FM or 9 kHz AM steps. The catalog has 2,375 regional entries for 195 stations across 168 areas. Internet playback depends on broadcaster availability. At the final check, 172 returned audio data, 16 could not be confirmed and seven had no public endpoint configured. Some streams use cleartext HTTP. The [glass Y mark](./YTN-Radio-Logo.png) remains from version 1.0.1.

## Playback

Start at Seoul 94.5 FM for YTN. Select a station from the list to change location and start playback. YTN has a daily program guide. The Android Auto media browser exposes the current station, local services and regional folders. The car host chooses the layout.

Built-in FM requires compatible Samsung hardware and wired antenna earphones. It requests a physical tune and checks the returned frequency via an unofficial, firmware-dependent service interface. It does not fall back to streaming. Galaxy Z Flip7 reception and audio routing have **not been verified**. The [official Samsung SDK](https://developer.samsung.com/galaxy-fm-radio/overview.html) requires partnership. For background see the [community implementation](https://github.com/NordisApps/nordis-fm-radio).

## Build

Use JDK 17 and Android SDK 36. From source/ run `gradlew.bat assembleDebug` on Windows or `./gradlew assembleDebug` on macOS or Linux. Set ANDROID_HOME to your SDK directory. Release signing accepts RED_STORE and RED_PASS with the alias redradio. Private signing material is excluded.

## Verification

The Android 16 emulator accepted the update over 1.0.1. Playback checks included YTN, MBC FM4U, KBS 1 Radio, KBS Cool FM and Busan MBC FM4U. An independent Android MediaBrowser client browsed regions and played, paused and resumed YTN. No physical vehicle or Google Play verification.

SHA-256 `cd7fbfec525cad44efa30d3e6b5618ef7d723a3bc685938753fb984acf2ebbf8`

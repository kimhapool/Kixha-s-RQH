# Kixha's Radio App · Red Glass

An independent Android radio player for South Korea. This update extends YTN Radio with a regional frequency dial, station directory, internet playback and an experimental Samsung FM tuner. The original glass Y icon, package and signing identity are retained. The app is unaffiliated with Samsung or the broadcasters. No broadcast recordings are included.

- [Kixha-Radio-2.1.1.apk](./Kixha-Radio-2.1.1.apk) is the signed update for Android 8.0 and newer. [Download the APK](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/ytn-radio/Kixha-Radio-2.1.1.apk).
- [source/](./source/) includes the Gradle project, Android Media3 library service, local player and frequency catalog.
- [한국어 사용법](./사용법.md) covers playback, data sources, the Samsung tuner, limitations and Android Auto.

## Version 2.1.1

Install over 2.1.0, 2.0.0 or YTN Radio 1.0.x. Use the star to save a frequency in its region. The first four favorites appear below the frequency and in the 4×2 home screen widget. Tap an in-app preset to play it. Hold it for half a second to swap it with another saved station and play the selection. The widget mirrors the new order. In the Favorites tab, use the up arrow to move a station to the front. Station search opens in the current region every time. The grid icon in the header requests widget placement. Tap the station name on the widget to open the app or use the play button and saved stations directly.

Select a region and tune in 0.1 MHz FM or 9 kHz AM steps. The catalog has 2,375 regional entries for 195 stations across 168 areas. Internet playback depends on broadcaster availability. At the 2.0.0 catalog check, 172 returned audio data, 16 could not be confirmed and seven had no public endpoint configured. Some streams use cleartext HTTP. The [glass Y mark](./YTN-Radio-Logo.png) remains from version 1.0.1.

## Playback

Start at Seoul 94.5 FM for YTN. Select a station from the list to change location and start playback. YTN has a daily program guide. The Android Auto media browser exposes the current station, local services and regional folders. The car host chooses the layout.

Built-in FM requires compatible Samsung hardware and wired antenna earphones. It requests a physical tune and checks the returned frequency via an unofficial, firmware-dependent service interface. It does not fall back to streaming. Galaxy Z Flip7 reception and audio routing have **not been verified**. The [official Samsung SDK](https://developer.samsung.com/galaxy-fm-radio/overview.html) requires partnership. For background see the [community implementation](https://github.com/NordisApps/nordis-fm-radio).

## Build

Use JDK 17 and Android SDK 36. From source/ run `gradlew.bat assembleDebug` on Windows or `./gradlew assembleDebug` on macOS or Linux. Set ANDROID_HOME to your SDK directory. Release signing accepts RED_STORE and RED_PASS with the alias redradio. Private signing material is excluded.

## Verification

On Android 16, the signed APK updated 2.1.0 while preserving the existing region and frequency. Widget pinning, playback, pause, switching stations, saved order, duplicate frequencies in different regions and regional search were checked on an emulator. The previous version was also tested with an independent Android MediaBrowser client. Samsung hardware, One UI launcher and a physical vehicle have not been verified.

SHA-256 `0eee9ff83772446e3059f45c3e336428b61795c3875213d8acb881fec57f6f97`

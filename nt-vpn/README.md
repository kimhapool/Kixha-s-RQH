# NT-VPN

Join a Radmin VPN network directly from Android. NT-VPN is an unofficial Korean client using the MIT-licensed [OpenRad Android engine](https://github.com/gringoestrangeiro/openrad/tree/63307e1b09e520f48fedcbedb893d06284281989/clients/android). It works independently of the Windows app. It is not affiliated with Famatech.

- [Download NT-VPN 1.1.0](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/nt-vpn/NT-VPN-1.1.0.apk) · [Signed APK](./NT-VPN-1.1.0.apk) · Android 8.0 or newer
- [Kotlin source](./source/) · [한국어 사용법](./사용법.md) · [OpenRad license](./source/LICENSE) · [Galmuri license](./source/app/src/main/assets/Galmuri-LICENSE.txt)

| Day | Night | Settings |
|:--:|:--:|:--:|
| ![Day](./screens/v110-day.jpg) | ![Night](./screens/v110-night.jpg) | ![Settings](./screens/v110-settings.jpg) |

## Version 1.1.0

A pixel city follows your system theme. Watch the tower send a signal, the receiver light up on connection, and the train cross the river. Measure latency from the member list and check traffic under the city. This version uses the [Galmuri](https://github.com/quiple/galmuri) typeface. Install over [version 1.0.0](./NT-VPN-1.0.0.apk) to keep your device registration.

Connect, copy your VPN address, create or join private networks, search public networks, check peer connectivity and latency, and monitor traffic. The settings screen includes device naming, reconnect behavior, relay-only mode and optional LAN discovery.

## How it works

Grant Android VPN consent, then use **네트워크 참가** with your network name and password. Wait for the other device to come online before using its VPN address in a game or service. The VPN routes IPv4 traffic for 26.0.0.0/8. LAN discovery optionally adds multicast and broadcast routes. Ordinary Internet traffic stays on its original connection. Only join trusted networks. Network members can see your device name and VPN address and may reach listening services. The device identity is encrypted with a Keystore-backed key. Passwords are not saved. Server changes can affect compatibility.

## Build

Use JDK 17 and Android SDK 36. From source, run `./gradlew :app:testDebugUnitTest :app:assembleDebug` or the equivalent gradlew.bat command. Supply your own signing key for releases. Application ID is `com.kixha.ntvpn`.

## Verification

Two Android 16 emulators on one host connected to the live service and exchanged ICMP, TCP and UDP traffic in a temporary private network. The test included rejected passwords, reconnecting with the same addresses, leaving, and deleting the test network. A peer can take several seconds to appear after the VPN interface is up. Physical phones, cross-carrier connections and Windows peer interoperability were not tested. 172 unit tests and 3 Android instrumentation tests passed. The optional local coordinator harness was skipped.

APK SHA-256 `8a2054781b2ca0edda8b45db7820e8fe42427204b0f111112aa0768d3bedaeed`

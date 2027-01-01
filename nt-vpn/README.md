# NT-VPN

Join a Radmin VPN network directly from Android. NT-VPN is an unofficial Korean client using the MIT-licensed [OpenRad Android engine](https://github.com/gringoestrangeiro/openrad/tree/63307e1b09e520f48fedcbedb893d06284281989/clients/android). It works independently of the Windows app. It is not affiliated with Famatech.

- [Download NT-VPN 1.0.0](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/nt-vpn/NT-VPN-1.0.0.apk) · [Signed APK](./NT-VPN-1.0.0.apk) · Android 8.0 or newer
- [Kotlin source](./source/) · [한국어 사용법](./사용법.md) · [OpenRad license](./source/LICENSE)

| Connection | Settings | VPN permission denied |
|:--:|:--:|:--:|
| ![Home](./screens/01-home.jpg) | ![Settings](./screens/03-settings.jpg) | ![Permission](./screens/33-denied.jpg) |

## Version 1.0.0

Connect, copy your VPN address, create or join private networks, search public networks, check peer connectivity and latency, and monitor traffic. The settings screen includes device naming, reconnect behavior, relay-only mode and optional LAN discovery.

## How it works

Grant Android VPN consent, then use **참가하기** with your network name and password. Wait for the other device to come online before using its VPN address in a game or service. The VPN routes IPv4 traffic for 26.0.0.0/8. LAN discovery optionally adds multicast and broadcast routes. Ordinary Internet traffic stays on its original connection. Only join trusted networks. Network members can see your device name and VPN address and may reach listening services. The device identity is encrypted with a Keystore-backed key. Passwords are not saved. Server changes can affect compatibility.

## Build

Use JDK 17 and Android SDK 36. From source, run `./gradlew :app:testDebugUnitTest :app:assembleDebug` or the equivalent gradlew.bat command. Supply your own signing key for releases. Application ID is `com.kixha.ntvpn`.

## Verification

Two Android 16 emulators on one host connected to the live service and exchanged ICMP, TCP and UDP traffic in a temporary private network. The test included rejected passwords, reconnecting with the same addresses, leaving, and deleting the test network. A peer can take several seconds to appear after the VPN interface is up. Physical phones, cross-carrier connections and Windows peer interoperability were not tested. 172 unit tests and 3 Android instrumentation tests passed. The optional local coordinator harness was skipped.

APK SHA-256 `bda8b08e2767fae628a97ade60811829f62d6da0c81155193db3d366cc9fcc86`

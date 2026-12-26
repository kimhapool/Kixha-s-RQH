# Sidewire

Sidewire 1.4.1 is a two-way file transfer app for Windows 10 and 11 x64. It supports direct WebRTC connections and Radmin VPN. Neither mode requires router port forwarding or a paid Sidewire service.

- [Download Sidewire for Windows](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/e383e9d22bba2e56672309ca7073ff4e14818d50/sidewire/Sidewire.msi) · MSI installer for the current user
- [Windows ZIP](./Sidewire-Windows.zip) · installer, standalone HTML, Korean guide and licenses
- [Source](./source/) · [build and test instructions](./source/BUILD.md)
- [한국어 사용법](./source/사용법.txt) · 설치, 전송, 이어받기와 문제 해결

## Pulse in 1.4.0

The Windows host, Radmin transport, disk writes, tray integration and updater now run in Rust. WebView2 displays the interface and provides the WebRTC data channel. The live chart shows measured send and receive rates over 15, 60 or 120 seconds. It respects reduced-motion preferences.

![Sidewire Pulse](./source/docs/home.png)

Quit a running portable copy from its tray menu before installing. Start Sidewire from the Start menu. Closing or minimizing its window leaves it running in the tray. Click a notification or the tray icon to reopen it. Windows startup is enabled on the first run and can be turned off in Settings. Existing settings are retained.

The installed app checks GitHub at startup and every four hours. Settings includes **자동 업데이트** and **업데이트 확인**. Installation waits until connections, transfers and open dialogs are finished. The app verifies the signed version and SHA-256 digest of the MSI before installation and restarts in the previous window or tray mode. The MSI has no Windows publisher certificate.

![Startup, receiving, updates and credits](./source/docs/settings.png)

## Send and receive

1. Open Sidewire on both devices. For **일반 P2P**, one person creates an invitation. Exchange the invitation and response codes privately. For **Radmin VPN**, join the same VPN, select the Radmin tab on both PCs, then connect to an available member.
2. Compare the eight verification characters on a trusted voice call. Disconnect if they differ. Select or drop a file. In Radmin mode the Windows file picker lets Rust read the source directly.
3. On Windows, **바로 저장** writes directly to Downloads → Sidewire without opening a browser. **저장 위치 선택** lets you pick another destination. Files are verified before the final name appears. Duplicate names receive a number. Use an NTFS location that supports Windows zone information.
4. To resume a transfer, leave both processes running. Reconnect to the same person and choose **다시 전송 요청** followed by **이어서 받기**. Exiting or reloading loses the transfer state.

**수락 없이 받기** is off by default. Enabling it also accepts Radmin connections without confirmation, including requests from other reachable members regardless of the network filter. Use it only on trusted networks. An existing connection remains open until disconnected.

The standalone HTML supports WebRTC. Its in-memory download option is limited to 128 MiB. Use a browser with a file-system picker for larger transfers. Direct connections may fail when peer-to-peer traffic is blocked. Sidewire has no TURN relay.

## Radmin availability

![Radmin with example members](./source/docs/radmin.png)

In Radmin mode the Windows app reads names, groups and addresses exposed by the local Radmin client's accessibility tree. Only recent responses appear. Use **IP 확인** if a peer does not appear. The network selector filters the display only.

| Status | Meaning |
| --- | --- |
| 전송 가능 | Sidewire responded and is available. |
| 사용 중 | Sidewire is handling another connection. |
| 전송 불가 | A member responded on the VPN without a Sidewire response. |

## Verification

Two local Windows app instances exchanged 256 MiB and 64 MiB files and checked their SHA-256 digests. The final test measured 22.9 and 23.8 MB/s over WebRTC and 64.1 and 29.4 MB/s over the Radmin TLS transport on loopback. The 256 MiB TLS test included a pause, disconnect and resume. Other runs were slower, especially during connection startup. These local results do not guarantee a minimum rate between separate PCs. Real VPN throughput depends on both internet connections, disks and the VPN path.

## Credits

Powered By Kixha's R.Q.H
기여 : kophelthyst, jini0407
